using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using OrientAnalyticApp.Models;

namespace OrientAnalyticApp.Services;

public sealed class PrReportResult
{
    public string PurchReqId { get; init; } = string.Empty;
    public List<PrReportRow> Rows { get; init; } = new();
    public string HtmlPreview { get; init; } = string.Empty;
}

public interface IPrReportService
{
    Task<PrReportResult> LoadPrReportAsync(string docNo, CancellationToken ct = default);
}

public sealed class PrReportService : IPrReportService
{
    private const string ReportEndpointBase =
        "https://ep.orient-power.com:86/approval/ApprovalWorkFlow/PRReport";

    private readonly HttpClient _httpClient;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public PrReportService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<PrReportResult> LoadPrReportAsync(string docNo, CancellationToken ct = default)
    {
        string cleanDocNo = (docNo ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(cleanDocNo))
            throw new ArgumentException("PR document number is required.", nameof(docNo));

        string url = $"{ReportEndpointBase}?Pono={Uri.EscapeDataString(cleanDocNo)}";
        string rawJson = await _httpClient.GetStringAsync(url, ct);

        PrReportResponse? response = JsonSerializer.Deserialize<PrReportResponse>(rawJson, JsonOptions);

        if (response is null || !response.Success)
            throw new InvalidOperationException($"Failed to load PR report data for {cleanDocNo}.");

        List<PrReportRow> rows = response.Data ?? new List<PrReportRow>();
        string? logoDataUri = await TryLoadLogoDataUriAsync(ct);
        string html = BuildPrReportHtml(cleanDocNo, rows, logoDataUri);

        return new PrReportResult
        {
            PurchReqId = cleanDocNo,
            Rows = rows,
            HtmlPreview = html
        };
    }

    internal static string BuildPrReportBodyHtml(
        string docNo,
        List<PrReportRow> rows,
        string? logoDataUri = null)
    {
        List<PrReportRow> reqRows = rows
            .Where(r => string.Equals(r.Section?.Trim(), "PURCHREQUISITION", StringComparison.OrdinalIgnoreCase))
            .ToList();

        PrReportRow approvalRow = rows
            .FirstOrDefault(r => string.Equals(r.Section?.Trim(), "WFLOWAPPROVAL", StringComparison.OrdinalIgnoreCase))
            ?? rows.FirstOrDefault(HasApprover)
            ?? new PrReportRow();

        PrReportRow headerRow = reqRows.FirstOrDefault() ?? rows.FirstOrDefault() ?? new PrReportRow();
        string resolvedPrNo = FirstNonEmpty(headerRow.PurchReqId, docNo);

        var itemsSb = new StringBuilder();
        decimal totalAmount = 0m;

        for (int i = 0; i < reqRows.Count; i++)
        {
            PrReportRow line = reqRows[i];
            decimal netAmt = line.NetAmount ?? 0m;
            totalAmount += netAmt;

            itemsSb.AppendLine("<tr>");
            itemsSb.AppendLine($"  <td class='c'>{i + 1}</td>");
            itemsSb.AppendLine($"  <td class='c'>{Enc(line.PriorityStatus)}</td>");
            itemsSb.AppendLine($"  <td>{Enc(line.ItemId)}</td>");
            itemsSb.AppendLine($"  <td>{Enc(line.SearchName)}</td>");
            itemsSb.AppendLine($"  <td>{Enc(line.ItemName)}</td>");
            itemsSb.AppendLine($"  <td class='c'>{Enc(line.Fasset)}</td>");
            itemsSb.AppendLine($"  <td class='c'>{Enc(line.Unit)}</td>");
            itemsSb.AppendLine($"  <td class='c'>{FmtQty(line.PurchQty)}</td>");
            itemsSb.AppendLine($"  <td class='r'>{FmtMoney(line.PurchasePrice)}</td>");
            itemsSb.AppendLine($"  <td class='r'>{FmtShortDate(line.PoReqDate)}</td>");
            itemsSb.AppendLine($"  <td class='r'>{FmtShortDate(line.RequiredDate)}</td>");
            itemsSb.AppendLine($"  <td class='r'>{FmtQty(line.AvailableQty)}</td>");
            itemsSb.AppendLine($"  <td class='r'>{FmtQty(line.LastPurchQty)}</td>");
            itemsSb.AppendLine($"  <td class='r'>{FmtMoney(line.LastPurchaseRate)}</td>");
            itemsSb.AppendLine($"  <td class='r'>{FmtShortDate(line.LastPurchaseDate)}</td>");
            itemsSb.AppendLine($"  <td class='r'>{FmtMoney(netAmt)}</td>");
            itemsSb.AppendLine("</tr>");
        }

        if (reqRows.Count == 0)
        {
            itemsSb.AppendLine("<tr><td colspan='16' class='c'>No PR line items returned.</td></tr>");
        }

        string logoHtml = !string.IsNullOrWhiteSpace(logoDataUri)
            ? $"<img src='{logoDataUri}' alt='OES Logo' style='width:0.5in;height:0.5in;object-fit:contain;flex:none;' />"
            : "<div class='logo-ph'>LOGO</div>";

        bool hideComments = string.IsNullOrWhiteSpace(approvalRow.L1ApproverComments) &&
                            string.IsNullOrWhiteSpace(approvalRow.L2ApproverComments) &&
                            string.IsNullOrWhiteSpace(approvalRow.L3ApproverComments);
        string cmRowClass = hideComments ? " class='hidden'" : string.Empty;

        return $$"""
        <div class='page'>
          <div class='page-header'>
            <div class='brand'>
              {{logoHtml}}
              <div class='company'>Orient Energy Systems (Private) Limited</div>
            </div>
            <div class='local-import'>{{Enc(headerRow.LocalImport)}}</div>
          </div>

          <div class='wrap'>
            <div class='bar title'>PURCHASE REQUISITION</div>
            <div class='dept-line'>Department : <b><span>{{Enc(headerRow.DCode)}}</span> - <span>{{Enc(headerRow.Department)}}</span></b>Section : <b><span>{{Enc(headerRow.SCode)}}</span> - <span>{{Enc(headerRow.SecName)}}</span></b>Location: <b><span>{{Enc(headerRow.LCode)}}</span> - <span>{{Enc(headerRow.Location)}}</span></b></div>

            <div class='bar sec'>Project &amp; SO Information</div>
            <table class='bk info'>
              <colgroup><col style='width:20.1%'><col style='width:19.7%'><col style='width:23.6%'><col style='width:19.6%'><col style='width:17%'></colgroup>
              <tr>
                <td class='lbl'>Purchase Req No:</td><td>{{Enc(resolvedPrNo)}}</td>
                <td class='lbl'>Purchase Req Date:</td><td>{{FmtDate(headerRow.CreatedDateTime)}}</td>
                <td style='font-size:7pt'><b>Procurement Nature: </b><span>{{Enc(headerRow.ProcureNature)}}</span></td>
              </tr>
              <tr>
                <td class='lbl'>Project ID:</td><td>{{Enc(headerRow.ProjId)}}</td>
                <td class='lbl'>Project Name:</td><td colspan='2'>{{Enc(headerRow.ProjName)}}</td>
              </tr>
              <tr>
                <td class='lbl'>SO ID:</td><td>{{Enc(headerRow.SalesId)}}</td>
                <td class='lbl'>SO Name:</td><td colspan='2'>{{Enc(headerRow.SoName)}}</td>
              </tr>
              <tr>
                <td class='lbl'>Dept Pool ID:</td><td>{{Enc(headerRow.PurchPoolId)}}</td>
                <td class='lbl'>Procurement Pool ID:</td><td colspan='2'>{{Enc(headerRow.ProcurePoolId)}}</td>
              </tr>
              <tr>
                <td class='lbl'>Sales Person:</td><td>{{Enc(headerRow.SalesPerson)}}</td>
                <td class='lbl'>Service Order ID/Name:</td><td colspan='2'><span>{{Enc(headerRow.ServiceOrderId)}}</span> - <span>{{Enc(headerRow.SvtDescription)}}</span></td>
              </tr>
              <tr>
                <td class='lbl'>Project Head:</td><td>{{Enc(headerRow.SalesHead)}}</td>
                <td class='lbl'>Service Object ID/ Name:</td><td colspan='2'><span>{{Enc(headerRow.ServiceObjectId)}}</span> - <span>{{Enc(headerRow.SObDescription)}}</span></td>
              </tr>
            </table>

            <div class='bar sec c'>Items Detail</div>
            <table class='bk it'>
              <colgroup>
                <col style='width:2.7%'><col style='width:5.4%'><col style='width:6.4%'><col style='width:10.1%'><col style='width:13.5%'>
                <col style='width:2.4%'><col style='width:3.3%'><col style='width:5%'><col style='width:6.8%'><col style='width:6.1%'>
                <col style='width:5.9%'><col style='width:5.5%'><col style='width:4.8%'><col style='width:5.7%'><col style='width:6.7%'><col style='width:9.5%'>
              </colgroup>
              <thead><tr>
                <th>Sr.#</th><th class='c'>Priority<br>Status</th><th>ITEM ID</th><th>Search Name</th><th>Item Name</th>
                <th class='c'>FA</th><th class='c'>Unit</th><th class='c'>CPQ</th><th class='c'>Target Price</th>
                <th class='c'>Req PO Date</th><th class='c'>Req/Exec Delivery Date</th><th class='c'>Available<br>Stock</th>
                <th class='c'>LPQ</th><th class='c'>LPR</th><th class='c'>LPD</th>
                <th class='c'>Net Amount<br><span>{{Enc(headerRow.Currency)}}</span></th>
              </tr></thead>
              <tbody>{{itemsSb}}</tbody>
              <tfoot><tr>
                <td></td><td></td>
                <td colspan='12' style='text-align:right'>Total Amount&nbsp;&nbsp;&nbsp;</td>
                <td></td><td class='r' style='text-align:right'>{{FmtMoney(totalAmount)}}</td>
              </tr></tfoot>
            </table>

            <div class='bar sec c'>Electronic Approvals</div>
            <table class='appr'>
              <colgroup><col style='width:37.1%'><col style='width:31.1%'><col style='width:31.8%'></colgroup>
              <tr><td class='st'>{{Enc(approvalRow.L1Status)}}</td><td class='st'>{{Enc(approvalRow.L2Status)}}</td><td class='st'>{{Enc(approvalRow.L3Status)}}</td></tr>
              <tr><td class='nm'>{{Enc(approvalRow.L1Name)}}</td><td class='nm'>{{Enc(approvalRow.L2Name)}}</td><td class='nm'>{{Enc(approvalRow.L3Name)}}</td></tr>
              <tr><td class='ds'>{{Enc(approvalRow.L1Designation)}}</td><td class='ds'>{{Enc(approvalRow.L2Designation)}}</td><td class='ds'>{{Enc(approvalRow.L3Designation)}}</td></tr>
              <tr><td class='dt'>{{FmtDateTime(approvalRow.L1ActionDateTime)}}</td><td class='dt'>{{FmtDateTime(approvalRow.L2ActionDateTime)}}</td><td class='dt'>{{FmtDateTime(approvalRow.L3ActionDateTime)}}</td></tr>
              <tr{{cmRowClass}}><td class='cm'>{{Enc(approvalRow.L1ApproverComments)}}</td><td class='cm'>{{Enc(approvalRow.L2ApproverComments)}}</td><td class='cm'>{{Enc(approvalRow.L3ApproverComments)}}</td></tr>
            </table>
          </div>
        </div>
        """;
    }

    private static string BuildPrReportHtml(
        string docNo,
        List<PrReportRow> rows,
        string? logoDataUri = null)
    {
        string bodyHtml = BuildPrReportBodyHtml(docNo, rows, logoDataUri);

        return $$"""
        <!DOCTYPE html>
        <html lang="en">
        <head>
          <meta charset="utf-8" />
          <title>Purchase Requisition - {{Enc(docNo)}}</title>
          <meta name="viewport" content="width=device-width, initial-scale=1" />
          <style>
            @page {
              size: A4 portrait; margin: 0.25in 0.25in 0.4in;
              @bottom-center { content: "Page " counter(page) " of " counter(pages); font: 9pt Arial, sans-serif; }
            }
            *, *::before, *::after { box-sizing: border-box; }
            body { margin: 0; background: #e5e5e5; font-family: Arial, Helvetica, sans-serif; font-size: 8pt; color: #000; }
            .page { width: 8.27in; min-height: 11.69in; margin: 0.2in auto; background: #fff; padding: 0.25in; }
            @media print { body { background: #fff; } .page { margin: 0; padding: 0; width: auto; min-height: 0; } }

            .page-header { display: flex; align-items: center; justify-content: space-between; height: 0.54in; }
            .brand { display: flex; align-items: center; }
            .logo-ph { width: 0.5in; height: 0.5in; border: 1px dashed #999; color: #999; font-size: 6pt;
                       display: flex; align-items: center; justify-content: center; flex: none; }
            .company { font-family: Calibri, Arial, sans-serif; font-size: 16pt; font-weight: bold; margin-left: 4px; }
            .local-import { font-size: 8pt; font-weight: bold; text-align: right; align-self: flex-end; padding: 2pt; }

            .wrap { width: 7.63in; margin: 0 auto; }
            .bar { background: maroon; color: #fff; font-weight: bold; padding: 2pt; }
            .bar.title { text-align: center; font-size: 10pt; height: 0.21in; line-height: 0.17in; margin-top: 0.05in; }
            .bar.sec { font-size: 9pt; height: 0.21in; line-height: 0.17in; margin-top: 0.06in; }
            .bar.sec.c { text-align: center; }
            .dept-line { text-align: center; font-size: 9pt; margin: 0.06in 0 0.04in; white-space: pre-wrap; }
            .dept-line b { margin-right: 18px; }

            table { border-collapse: collapse; width: 100%; table-layout: fixed; }
            td, th { padding: 2pt; vertical-align: top; overflow-wrap: anywhere; }
            .bk { border: 0.75pt solid #000; }
            .bk td, .bk th { border: 0.75pt solid #000; }
            .lbl { font-weight: bold; }
            .info td { font-size: 8pt; height: 0.19in; }

            .it th { font-size: 6pt; font-weight: bold; text-align: left; vertical-align: middle; height: 0.45in; }
            .it td { font-size: 5pt; height: 0.25in; }
            .it th.c, .it td.c { text-align: center; } .it td.r { text-align: right; }
            .it thead { display: table-header-group; }
            .it tbody tr { page-break-inside: avoid; }
            .it tfoot td { font-size: 7pt; font-weight: bold; height: 0.25in; }

            .appr { border: 0.75pt solid #000; }
            .appr td { text-align: center; padding: 2pt; }
            .appr .st { font-size: 9pt; font-weight: bold; border-bottom: 1pt dashed #000; }
            .appr .nm { font-size: 8pt; font-weight: bold; }
            .appr .ds { font-size: 7pt; }
            .appr .dt { font-size: 6pt; text-decoration: underline; }
            .appr .cm { font-size: 6pt; color: red; }

            .hidden { display: none; }
          </style>
        </head>
        <body>
          {{bodyHtml}}
        </body>
        </html>
        """;
    }

    private static async Task<string?> TryLoadLogoDataUriAsync(CancellationToken ct)
    {
        string[] imageFileNames =
        {
            "oes_logo.png",
            "oes_logo.jpg",
            "oes_logo.jpeg",
            "logo.png",
            "logo.jpg",
            "logo.jpeg"
        };

        foreach (string fileName in imageFileNames)
        {
            try
            {
                string diskPath = Path.Combine(AppContext.BaseDirectory, "Resources", "Images", fileName);
                if (File.Exists(diskPath))
                {
                    byte[] bytes = await File.ReadAllBytesAsync(diskPath, ct);
                    string mime = Path.GetExtension(fileName).ToLowerInvariant() is ".jpg" or ".jpeg"
                        ? "image/jpeg"
                        : "image/png";
                    return $"data:{mime};base64,{Convert.ToBase64String(bytes)}";
                }
            }
            catch
            {
                // Try next
            }
        }

#if ANDROID
        foreach (string fileName in imageFileNames)
        {
            string resourceName = Path.GetFileNameWithoutExtension(fileName).ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(resourceName))
                continue;

            try
            {
                var context = Platform.CurrentActivity ?? Android.App.Application.Context;
                int resId = context.Resources?.GetIdentifier(resourceName, "drawable", context.PackageName) ?? 0;
                if (resId == 0)
                    continue;

                using var drawable = AndroidX.Core.Content.ContextCompat.GetDrawable(context, resId);
                if (drawable is null)
                    continue;

                int width = drawable.IntrinsicWidth > 0 ? drawable.IntrinsicWidth : 120;
                int height = drawable.IntrinsicHeight > 0 ? drawable.IntrinsicHeight : 120;

                using var bitmap = Android.Graphics.Bitmap.CreateBitmap(width, height, Android.Graphics.Bitmap.Config.Argb8888!);
                using var canvas = new Android.Graphics.Canvas(bitmap);
                drawable.SetBounds(0, 0, canvas.Width, canvas.Height);
                drawable.Draw(canvas);

                using var ms = new MemoryStream();
                await bitmap.CompressAsync(Android.Graphics.Bitmap.CompressFormat.Png!, 90, ms);
                byte[] bytes = ms.ToArray();
                if (bytes.Length > 0)
                    return $"data:image/png;base64,{Convert.ToBase64String(bytes)}";
            }
            catch
            {
                // Try next
            }
        }
#endif

        return null;
    }

    private static bool HasApprover(PrReportRow r) =>
        !string.IsNullOrWhiteSpace(r.L1Name) || !string.IsNullOrWhiteSpace(r.L2Name) ||
        !string.IsNullOrWhiteSpace(r.L3Name) || !string.IsNullOrWhiteSpace(r.L4Name) ||
        !string.IsNullOrWhiteSpace(r.L5Name) || !string.IsNullOrWhiteSpace(r.L6Name);

    private static string FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim() ?? string.Empty;

    private static string Enc(string? v) =>
        WebUtility.HtmlEncode((v ?? string.Empty).Trim());

    private static string FmtDate(DateTime? d) =>
        d.HasValue && d.Value != DateTime.MinValue && d.Value.Year > 1900
            ? d.Value.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture)
            : string.Empty;

    private static string FmtShortDate(DateTime? d) =>
        d.HasValue && d.Value != DateTime.MinValue && d.Value.Year > 1900
            ? d.Value.ToString("dd-MMM-yy", CultureInfo.InvariantCulture)
            : string.Empty;

    private static string FmtDateTime(DateTime? d) =>
        d.HasValue && d.Value != DateTime.MinValue && d.Value.Year > 1900
            ? $"{d.Value.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture)} {d.Value:HH:mm}"
            : string.Empty;

    private static string FmtMoney(decimal? val) =>
        (val ?? 0m).ToString("#,0.00;(#,0.00);0.00", CultureInfo.InvariantCulture);

    private static string FmtQty(decimal? val) =>
        (val ?? 0m).ToString("0.00;(0.00);0.00", CultureInfo.InvariantCulture);
}