using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using OrientAnalyticApp.Models;

namespace OrientAnalyticApp.Services;

public sealed class PoReportResult
{
    public string PurchId { get; init; } = string.Empty;
    public List<PoReportRow> Rows { get; init; } = new();
    public string HtmlPreview { get; init; } = string.Empty;
}

public interface IPoReportService
{
    Task<PoReportResult> LoadPoReportAsync(string purchId, CancellationToken ct = default);
}

public sealed class PoReportService : IPoReportService
{
    private const string ReportEndpointBase =
        "https://ep.orient-power.com:86/approval/ApprovalWorkFlow/POReport";

    private readonly HttpClient _httpClient;

    public PoReportService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<PoReportResult> LoadPoReportAsync(string purchId, CancellationToken ct = default)
    {
        string cleanPo = (purchId ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(cleanPo))
            throw new ArgumentException("PO number is required.", nameof(purchId));

        string url = $"{ReportEndpointBase}?Pono={Uri.EscapeDataString(cleanPo)}";
        PoReportResponse? response = await _httpClient.GetFromJsonAsync<PoReportResponse>(url, ct);

        if (response is null || !response.Success)
            throw new InvalidOperationException($"Failed to load PO report data for {cleanPo}.");

        List<PoReportRow> rows = response.Data ?? new List<PoReportRow>();
        List<PrReportRow> prRows = response.PrData ?? new List<PrReportRow>();

        string? logoDataUri = await TryLoadLogoDataUriAsync(ct);

        string? linkedPrHtmlSection = null;
        if (prRows.Count > 0)
        {
            string prId = prRows.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.PurchReqId))?.PurchReqId
                          ?? rows.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.PurchReqId))?.PurchReqId
                          ?? cleanPo;

            linkedPrHtmlSection = PrReportService.BuildPrReportBodyHtml(prId, prRows, logoDataUri);
        }

        string html = BuildPoReportHtml(cleanPo, rows, logoDataUri, linkedPrHtmlSection);

        return new PoReportResult
        {
            PurchId = cleanPo,
            Rows = rows,
            HtmlPreview = html
        };
    }

    private static string BuildPoReportHtml(
        string purchId,
        List<PoReportRow> rows,
        string? logoDataUri,
        string? linkedPrHtmlSection)
    {
        List<PoReportRow> poRows = rows
            .Where(r => string.Equals(r.Section?.Trim(), "PURCHORDER", StringComparison.OrdinalIgnoreCase))
            .ToList();

        List<PoReportRow> paymentRows = rows
            .Where(r => string.Equals(r.Section?.Trim(), "PAYMENTTERMS", StringComparison.OrdinalIgnoreCase))
            .ToList();

        PoReportRow approvalRow = rows
            .FirstOrDefault(r => string.Equals(r.Section?.Trim(), "WFLOWAPPROVAL", StringComparison.OrdinalIgnoreCase))
            ?? rows.FirstOrDefault(HasApprover)
            ?? new PoReportRow();

        PoReportRow headerRow = poRows.FirstOrDefault() ?? rows.FirstOrDefault() ?? new PoReportRow();

        string Enc(string? v) => WebUtility.HtmlEncode((v ?? string.Empty).Trim());
        string FmtSlashDate(DateTime? d) =>
            d.HasValue && d.Value != DateTime.MinValue && d.Value.Year > 1900
                ? d.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
                : string.Empty;
        string FmtDateTime(DateTime? d) =>
            d.HasValue && d.Value != DateTime.MinValue && d.Value.Year > 1900
                ? $"{d.Value.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture)} {d.Value:HH:mm}"
                : string.Empty;
        string FmtMoney(decimal? val) =>
            (val ?? 0m).ToString("#,0.00;(#,0.00);0.00", CultureInfo.InvariantCulture);

        var lineItemsSb = new StringBuilder();
        int sr = 1;
        decimal sumTax = 0m;
        decimal sumLineAmt = 0m;
        decimal advanceTax = headerRow.AdvanceIncomeTax ?? 0m;

        foreach (PoReportRow line in poRows)
        {
            decimal qty = line.PurchQty ?? 0m;
            decimal rate = line.PurchasePrice ?? 0m;
            decimal tax = line.LineTax ?? 0m;
            decimal netAmt = line.LineAmount ?? line.NetAmount ?? 0m;

            sumTax += tax;
            sumLineAmt += netAmt;

            lineItemsSb.AppendLine("<tr>");
            lineItemsSb.AppendLine($"  <td class='c'>{sr++}</td>");
            lineItemsSb.AppendLine($"  <td>{Enc(line.ItemId)}</td>");
            lineItemsSb.AppendLine($"  <td>{Enc(line.SearchName)}</td>");
            lineItemsSb.AppendLine($"  <td>{Enc(line.ItemName)}</td>");
            lineItemsSb.AppendLine($"  <td class='c'>{FmtMoney(qty)}</td>");
            lineItemsSb.AppendLine($"  <td class='c'>{Enc(line.Unit)}</td>");
            lineItemsSb.AppendLine($"  <td class='r'>{FmtMoney(rate)}</td>");
            lineItemsSb.AppendLine("  <td></td>");
            lineItemsSb.AppendLine($"  <td class='r'>{FmtMoney(tax)}</td>");
            lineItemsSb.AppendLine($"  <td class='r'>{FmtMoney(netAmt)}</td>");
            lineItemsSb.AppendLine("</tr>");
        }

        if (poRows.Count == 0)
        {
            lineItemsSb.AppendLine("<tr><td colspan='10' class='c'>No PO line items returned.</td></tr>");
        }

        decimal totalWithGst = sumTax + sumLineAmt + advanceTax;

        var payTermsSb = new StringBuilder();
        int pSr = 1;
        foreach (PoReportRow pt in paymentRows)
        {
            payTermsSb.AppendLine("<tr>");
            payTermsSb.AppendLine($"  <td class='c'>{pSr++}</td>");
            payTermsSb.AppendLine($"  <td>{Enc(pt.VendorName)}</td>");
            payTermsSb.AppendLine($"  <td>{Enc(pt.LineStatus)}</td>");
            payTermsSb.AppendLine($"  <td class='c'>{(pt.PurchQty ?? 0m).ToString("0.##", CultureInfo.InvariantCulture)}</td>");
            payTermsSb.AppendLine($"  <td class='r'>{FmtMoney(pt.NetAmount)}</td>");
            payTermsSb.AppendLine($"  <td class='r'>{FmtSlashDate(pt.DueDate)}</td>");
            payTermsSb.AppendLine("</tr>");
        }

        bool hideL46 = string.IsNullOrWhiteSpace(approvalRow.L4Name);
        bool hideC13 = string.IsNullOrWhiteSpace(approvalRow.L1ApproverComments) &&
                       string.IsNullOrWhiteSpace(approvalRow.L2ApproverComments) &&
                       string.IsNullOrWhiteSpace(approvalRow.L3ApproverComments);
        bool hideC46 = string.IsNullOrWhiteSpace(approvalRow.L4ApproverComments) &&
                       string.IsNullOrWhiteSpace(approvalRow.L5ApproverComments) &&
                       string.IsNullOrWhiteSpace(approvalRow.L6ApproverComments);

        string l46Class = hideL46 ? " class='l46 hidden'" : " class='l46'";
        string c13Class = hideC13 ? " class='c13 hidden'" : " class='c13'";
        string c46Class = hideC46 ? " class='l46 c46 hidden'" : " class='l46 c46'";

        string logoHtml = !string.IsNullOrWhiteSpace(logoDataUri)
            ? $"<img src='{logoDataUri}' alt='OES Logo' style='width:0.5in;height:0.5in;object-fit:contain;flex:none;' />"
            : "<div class='logo-ph'>LOGO</div>";

        string resolvedPoNo = !string.IsNullOrWhiteSpace(headerRow.PurchId)
            ? headerRow.PurchId.Trim()
            : purchId;

        string linkedPrHtml = string.IsNullOrWhiteSpace(linkedPrHtmlSection)
            ? string.Empty
            : $"<div class='pr-page-break'>{linkedPrHtmlSection}</div>";

        return $$"""
        <!DOCTYPE html>
        <html lang="en">
        <head>
        <meta charset="utf-8">
        <title>Purchase Order - {{Enc(resolvedPoNo)}}</title>
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <style>
          @page { size: A4 portrait; margin: 0.25in; }
          *, *::before, *::after { box-sizing: border-box; }
          body { margin:0; background:#e5e5e5; font-family: Arial, Helvetica, sans-serif; font-size:8pt; color:#000; }
          .page { width:8.27in; min-height:11.69in; margin:0.2in auto; background:#fff; padding:0.25in; }
          @media print { body{background:#fff;} .page{margin:0;padding:0;width:auto;min-height:0;} }

          .page-header { display:flex; align-items:center; justify-content:space-between; height:0.54in; }
          .brand { display:flex; align-items:center; }
          .logo-ph { width:0.5in; height:0.5in; border:1px dashed #999; color:#999; font-size:6pt;
                     display:flex; align-items:center; justify-content:center; flex:none; }
          .company { font-family:Calibri, Arial, sans-serif; font-size:16pt; font-weight:bold; margin-left:4px; }
          .local-import { font-size:8pt; font-weight:bold; text-align:right; align-self:flex-end; padding:2pt; }

          .wrap { width:7.63in; margin:0 auto; }
          .bar { background:maroon; color:#fff; font-weight:bold; text-align:center; padding:2pt; }
          .title { height:0.2in; line-height:0.2in; padding:0; font-size:10pt; margin-top:0.06in; }
          .dept-line { text-align:center; margin:0.04in 0 0.06in; font-size:10pt; }
          .dept-line b { margin-right:10px; }

          .box { border:0.75pt solid #000; margin-top:0.04in; }
          .sec { height:0.21in; line-height:0.17in; font-size:9pt; text-align:left; }
          .sec.c { text-align:center; font-size:10pt; }

          table { border-collapse:collapse; width:100%; table-layout:fixed; }
          td, th { padding:2pt; vertical-align:top; overflow-wrap:anywhere; }
          .lg { border:1pt solid #000; }
          .lg td { border:1px solid #d3d3d3; height:0.2in; }
          .lbl { font-weight:bold; }

          .bk { border:0.75pt solid #000; }
          .bk th, .bk td { border:0.75pt solid #000; }
          .bk th { font-weight:bold; text-align:left; height:0.25in; }
          .bk.pt th, .bk.pt td { font-size:8pt; }
          .bk.it th { font-size:7pt; } .bk.it td { font-size:6pt; }
          .bk tbody tr { page-break-inside:avoid; }
          .c { text-align:center; } .r { text-align:right; }
          .bk td.nb { border:none; border-top:0.75pt solid #000; }
          .bk td.ft { border:none; }
          .bk td.val { border:0.75pt solid #000; font-weight:bold; text-align:right; vertical-align:middle; }
          .bk td.fl { border:none; font-weight:bold; text-align:right; vertical-align:middle; }

          .appr { border:0.75pt solid #000; }
          .appr td { text-align:center; padding:2pt; }
          .appr .st { font-size:9pt; font-weight:bold; border-bottom:1pt dashed #000; }
          .appr .nm { font-size:8pt; font-weight:bold; }
          .appr .ds { font-size:7pt; }
          .appr .dt { font-size:6pt; text-decoration:underline; }
          .appr .cm { font-size:6pt; color:red; }

          .pr-page-break { page-break-before:always; break-before:page; margin-top:16px; }
          .pr-page-break .bar.title { text-align:center; font-size:10pt; height:0.21in; line-height:0.17in; margin-top:0.05in; }
          .pr-page-break .bar.sec { text-align:left; font-size:9pt; height:0.21in; line-height:0.17in; margin-top:0.06in; }
          .pr-page-break .bar.sec.c { text-align:center; }
          .pr-page-break .dept-line { text-align:center; font-size:9pt; margin:0.06in 0 0.04in; white-space:pre-wrap; }
          .pr-page-break .dept-line b { margin-right:18px; }
          .pr-page-break .info td { font-size:8pt; height:0.19in; }
          .pr-page-break .it th { font-size:6pt; font-weight:bold; text-align:left; vertical-align:middle; height:0.45in; }
          .pr-page-break .it td { font-size:5pt; height:0.25in; }
          .pr-page-break .it th.c, .pr-page-break .it td.c { text-align:center; }
          .pr-page-break .it td.r { text-align:right; }
          .pr-page-break .it thead { display:table-header-group; }
          .pr-page-break .it tbody tr { page-break-inside:avoid; }
          .pr-page-break .it tfoot td { font-size:7pt; font-weight:bold; height:0.25in; }
          .hidden { display:none; }
        </style>
        </head>
        <body>
        <div class="page">

          <div class="page-header">
            <div class="brand">
              {{logoHtml}}
              <div class="company">Orient Energy Systems (Private) Limited</div>
            </div>
          </div>

          <div class="wrap">
            <div class="bar title"><span>{{Enc(headerRow.PurchaseType)}}</span> (<span>{{Enc(headerRow.PoType)}}</span>)</div>
            <div class="dept-line">
              Department : <b>{{Enc(headerRow.Department)}}</b>
              Location: <b>{{Enc(headerRow.Location)}}</b>
              Section : <b>{{Enc(headerRow.SecName)}}</b>
            </div>

            <div class="box">
              <div class="bar sec">Supplier Details</div>
              <table class="lg">
                <colgroup><col style="width:17.3%"><col style="width:39%"><col style="width:18.9%"><col style="width:24.7%"></colgroup>
                <tr><td class="lbl">Vendor Name:</td><td>{{Enc(headerRow.VendorName)}}</td>
                    <td class="lbl">Purchase Order No:</td><td>{{Enc(resolvedPoNo)}}</td></tr>
                <tr><td class="lbl">Address</td><td>{{Enc(headerRow.PrimaryAddress)}}</td>
                    <td class="lbl">Purchase Order Date:</td><td>{{FmtSlashDate(headerRow.CreatedDateTime)}}</td></tr>
                <tr><td></td><td>TELEPHONE</td>
                    <td class="lbl">Site / Warehouse:</td><td><span>{{Enc(headerRow.Site)}}</span> / <span>{{Enc(headerRow.Warehouse)}}</span></td></tr>
                <tr><td class="lbl" style="border:none">Telephone</td><td style="border:none">{{Enc(headerRow.Telephone)}}</td>
                    <td class="lbl" style="border:none">Vendor Reference:</td><td style="border:none">{{Enc(headerRow.CustomerReference)}}</td></tr>
                <tr><td class="lbl">Email</td><td>{{Enc(headerRow.Email)}}</td>
                    <td class="lbl">Pool:</td><td>{{Enc(headerRow.PurchPoolId)}}</td></tr>
                <tr><td class="lbl">Remarks:</td><td colspan="3">{{Enc(headerRow.Remarks)}}</td></tr>
              </table>

              <div class="bar sec c" style="margin-top:0.08in;height:0.23in;line-height:0.19in">Project &amp; SO Information</div>
              <table class="lg">
                <colgroup><col style="width:15.3%"><col style="width:28.4%"><col style="width:10.9%"><col style="width:10.2%"><col style="width:12.9%"><col style="width:22.3%"></colgroup>
                <tr><td class="lbl">Project Name:</td><td>{{Enc(headerRow.ProjName)}}</td>
                    <td class="lbl">Project # :</td><td>{{Enc(headerRow.ProjId)}}</td>
                    <td class="lbl">Location :</td><td>{{Enc(headerRow.Location)}}</td></tr>
                <tr><td class="lbl">SO Name:</td><td>{{Enc(headerRow.SalesName)}}</td>
                    <td class="lbl">SO # :</td><td>{{Enc(headerRow.SlSalesId)}}</td>
                    <td class="lbl">Department :</td><td>{{Enc(headerRow.Department)}}</td></tr>
                <tr><td class="lbl">Service Order ID:</td><td></td>
                    <td class="lbl">Service Order Date:</td><td></td>
                    <td class="lbl">Section:</td><td>{{Enc(headerRow.SecName)}}</td></tr>
              </table>
            </div>

            <div class="bar sec c" style="margin-top:0.08in;font-size:10pt">Payment Terms</div>
            <table class="bk pt">
              <colgroup><col style="width:7.4%"><col style="width:36.7%"><col style="width:16.2%"><col style="width:9.1%"><col style="width:17.3%"><col style="width:13.4%"></colgroup>
              <thead><tr><th>Sr.#</th><th>Payment Description</th><th>Payment Method</th><th class="c">Pay %</th><th class="c">Amount</th><th class="c">Due Date</th></tr></thead>
              <tbody>{{payTermsSb}}</tbody>
            </table>

            <table class="bk it" style="margin-top:0.1in">
              <colgroup>
                <col style="width:5.1%"><col style="width:10.1%"><col style="width:12.5%"><col style="width:15.9%"><col style="width:9%">
                <col style="width:5.6%"><col style="width:9.2%"><col style="width:9.1%"><col style="width:9.9%"><col style="width:13.7%">
              </colgroup>
              <thead><tr>
                <th>S.no</th><th>ITEM ID</th><th>Search Name</th><th>Item Name</th><th>Quantity</th><th>Unit</th><th>Rate</th>
                <th class="c">Discount</th><th>Line Tax</th><th class="c">Net Amount<br>(exclude Tax)</th>
              </tr></thead>
              <tbody>{{lineItemsSb}}</tbody>
              <tfoot>
                <tr><td colspan="8" class="nb"></td><td class="val">{{FmtMoney(sumTax)}}</td><td class="val">{{FmtMoney(sumLineAmt)}}</td></tr>
                <tr><td colspan="6" class="ft"></td><td colspan="3" class="fl">Advance Income Tax:</td><td class="val">{{FmtMoney(advanceTax)}}</td></tr>
                <tr><td colspan="6" class="ft"></td><td colspan="3" class="fl">Total Amount with GST:</td><td class="val">{{FmtMoney(totalWithGst)}}</td></tr>
              </tfoot>
            </table>

            <div class="bar sec c" style="margin-top:0.1in">Electronic Approvals</div>
            <table class="appr">
              <colgroup><col style="width:37.3%"><col style="width:31.2%"><col style="width:31.5%"></colgroup>
              <tr><td class="st">{{Enc(approvalRow.L1Status)}}</td><td class="st">{{Enc(approvalRow.L2Status)}}</td><td class="st">{{Enc(approvalRow.L3Status)}}</td></tr>
              <tr><td class="nm">{{Enc(approvalRow.L1Name)}}</td><td class="nm">{{Enc(approvalRow.L2Name)}}</td><td class="nm">{{Enc(approvalRow.L3Name)}}</td></tr>
              <tr><td class="ds">{{Enc(approvalRow.L1Designation)}}</td><td class="ds">{{Enc(approvalRow.L2Designation)}}</td><td class="ds">{{Enc(approvalRow.L3Designation)}}</td></tr>
              <tr><td class="dt">{{FmtDateTime(approvalRow.L1ActionDateTime)}}</td><td class="dt">{{FmtDateTime(approvalRow.L2ActionDateTime)}}</td><td class="dt">{{FmtDateTime(approvalRow.L3ActionDateTime)}}</td></tr>
              <tr{{c13Class}}><td class="cm">{{Enc(approvalRow.L1ApproverComments)}}</td><td class="cm">{{Enc(approvalRow.L2ApproverComments)}}</td><td class="cm">{{Enc(approvalRow.L3ApproverComments)}}</td></tr>
              <tr{{l46Class}}><td class="st">{{Enc(approvalRow.L4Status)}}</td><td class="st">{{Enc(approvalRow.L5Status)}}</td><td class="st">{{Enc(approvalRow.L6Status)}}</td></tr>
              <tr{{l46Class}}><td class="nm">{{Enc(approvalRow.L4Name)}}</td><td class="nm">{{Enc(approvalRow.L5Name)}}</td><td class="nm">{{Enc(approvalRow.L6Name)}}</td></tr>
              <tr{{l46Class}}><td class="ds">{{Enc(approvalRow.L4Designation)}}</td><td class="ds">{{Enc(approvalRow.L5Designation)}}</td><td class="ds">{{Enc(approvalRow.L6Designation)}}</td></tr>
              <tr{{l46Class}}><td class="dt">{{FmtDateTime(approvalRow.L4ActionDateTime)}}</td><td class="dt">{{FmtDateTime(approvalRow.L5ActionDateTime)}}</td><td class="dt">{{FmtDateTime(approvalRow.L6ActionDateTime)}}</td></tr>
              <tr{{c46Class}}><td class="cm">{{Enc(approvalRow.L4ApproverComments)}}</td><td class="cm">{{Enc(approvalRow.L5ApproverComments)}}</td><td class="cm">{{Enc(approvalRow.L6ApproverComments)}}</td></tr>
            </table>

          </div>
        </div>
        {{linkedPrHtml}}
        </body>
        </html>
        """;
    }

    private static bool HasApprover(PoReportRow r) =>
        !string.IsNullOrWhiteSpace(r.L1Name) || !string.IsNullOrWhiteSpace(r.L2Name) ||
        !string.IsNullOrWhiteSpace(r.L3Name) || !string.IsNullOrWhiteSpace(r.L4Name) ||
        !string.IsNullOrWhiteSpace(r.L5Name) || !string.IsNullOrWhiteSpace(r.L6Name);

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
}