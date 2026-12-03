using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Xml.Linq;
using OrientAnalyticApp.Models;

namespace OrientAnalyticApp.Services;

public sealed class PrReportResult
{
    public string PurchReqId { get; init; } = string.Empty;
    public bool FoundRdlcFile { get; init; }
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

        var options = new System.Text.Json.JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };

        var response = System.Text.Json.JsonSerializer.Deserialize<PrReportResponse>(rawJson, options);

        if (response is null || !response.Success)
            throw new InvalidOperationException($"Failed to load PR report data for {cleanDocNo}.");

        var rows = response.Data ?? new List<PrReportRow>();
        var (foundRdlc, logoDataUri) = await TryReadPrRdlcAsync(ct);
        string html = BuildPrReportHtml(cleanDocNo, rows, foundRdlc, logoDataUri);

        return new PrReportResult
        {
            PurchReqId = cleanDocNo,
            FoundRdlcFile = foundRdlc,
            Rows = rows,
            HtmlPreview = html
        };
    }

    private static async Task<(bool Found, string? LogoDataUri)> TryReadPrRdlcAsync(CancellationToken ct)
    {
        string[] candidatePaths = { "Reports/Pr.rdlc", "Reports/PR.rdlc" };

        foreach (string path in candidatePaths)
        {
            try
            {
                using Stream stream = await FileSystem.OpenAppPackageFileAsync(path);
                using var reader = new StreamReader(stream, Encoding.UTF8);
                string xml = await reader.ReadToEndAsync(ct);

                var doc = XDocument.Parse(xml);
                XNamespace? ns = doc.Root?.Name.Namespace;
                string? logoDataUri = null;

                if (ns is not null)
                {
                    var emb = doc.Descendants(ns + "EmbeddedImage")
                        .FirstOrDefault(e => string.Equals(e.Attribute("Name")?.Value, "OESLogo", StringComparison.OrdinalIgnoreCase));

                    if (emb is not null)
                    {
                        string mimeType = emb.Element(ns + "MIMEType")?.Value?.Trim() ?? "image/jpeg";
                        if (string.IsNullOrWhiteSpace(mimeType))
                            mimeType = "image/jpeg";

                        string cleanBase64 = (emb.Element(ns + "ImageData")?.Value ?? string.Empty)
                            .Replace("\r", "")
                            .Replace("\n", "")
                            .Trim();

                        if (!string.IsNullOrWhiteSpace(cleanBase64))
                            logoDataUri = $"data:{mimeType};base64,{cleanBase64}";
                    }
                }

                return (true, logoDataUri);
            }
            catch
            {
                // Try next casing
            }
        }

        return (false, null);
    }

    internal static string BuildPrReportBodyHtml(
    string docNo,
    List<PrReportRow> rows,
    bool foundRdlc,
    string? logoDataUri)
    {
        var reqRows = rows
            .Where(r => string.Equals(r.Section?.Trim(), "PURCHREQUISITION", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var approvalRow = rows
            .FirstOrDefault(r => string.Equals(r.Section?.Trim(), "WFLOWAPPROVAL", StringComparison.OrdinalIgnoreCase))
            ?? rows.FirstOrDefault(r => HasApprover(r));

        var headerRow = reqRows.FirstOrDefault() ?? rows.FirstOrDefault() ?? new PrReportRow();

        string Enc(string? v) => WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(v) ? "-" : v.Trim());
        string FmtDate(DateTime? d) =>
            d.HasValue && d.Value.Year > 1900 ? d.Value.ToString("dd-MMM-yyyy") : "-";
        string FmtShortDate(DateTime? d) =>
            d.HasValue && d.Value.Year > 1900 ? d.Value.ToString("dd-MMM-yy") : "-";
        string FmtMoney(decimal? val) => (val ?? 0m).ToString("#,0.00;(#,0.00);0.00");
        string FmtQty(decimal? val) => (val ?? 0m).ToString("0.00;(0.00);0.00");

        var itemsSb = new StringBuilder();
        int sr = 1;
        decimal totalAmount = 0m;

        foreach (var line in reqRows)
        {
            decimal netAmt = line.NetAmount ?? 0m;
            totalAmount += netAmt;

            itemsSb.Append($@"
            <tr>
                <td style='text-align:center;'>{sr++}</td>
                <td style='text-align:center;'>{Enc(line.PriorityStatus)}</td>
                <td>{Enc(line.ItemId)}</td>
                <td>{Enc(line.SearchName)}</td>
                <td>{Enc(line.ItemName)}</td>
                <td style='text-align:center;'>{Enc(line.Fasset)}</td>
                <td style='text-align:center;'>{Enc(line.Unit)}</td>
                <td style='text-align:center;'>{FmtQty(line.PurchQty)}</td>
                <td style='text-align:right;'>{FmtMoney(line.PurchasePrice)}</td>
                <td style='text-align:right;'>{FmtShortDate(line.PoReqDate)}</td>
                <td style='text-align:right;'>{FmtShortDate(line.RequiredDate)}</td>
                <td style='text-align:right;'>{FmtQty(line.AvailableQty)}</td>
                <td style='text-align:right;'>{FmtQty(line.LastPurchQty)}</td>
                <td style='text-align:right;'>{FmtMoney(line.LastPurchaseRate)}</td>
                <td style='text-align:right;'>{FmtShortDate(line.LastPurchaseDate)}</td>
                <td style='text-align:right;'>{FmtMoney(netAmt)}</td>
            </tr>");
        }

        if (reqRows.Count == 0)
        {
            itemsSb.Append("<tr><td colspan='16' style='text-align:center;'>No PR line items returned.</td></tr>");
        }

        string logoHtml = string.IsNullOrWhiteSpace(logoDataUri)
            ? string.Empty
            : $"<img src='{logoDataUri}' style='max-height:48px;width:auto;vertical-align:middle;margin-right:8px;' />";

        string approvalsHtml = BuildApprovalsTable(approvalRow, Enc, FmtDate);
        string schemaStatus = foundRdlc ? "Reports/Pr.rdlc" : "Fallback schema";

        return $@"
      <div class='hdr-row'>
        <div>{logoHtml}<span class='brand'>Orient Energy Systems (Private) Limited</span></div>
        <div class='local-import'>{Enc(headerRow.LocalImport)}</div>
      </div>

      <div class='banner'>PURCHASE REQUISITON</div>
      <div class='org-line'>
        Department : <b>{Enc(headerRow.DCode)} - {Enc(headerRow.Department)}</b> &nbsp;&nbsp;&nbsp;&nbsp;
        Section : <b>{Enc(headerRow.SCode)} - {Enc(headerRow.SecName)}</b> &nbsp;&nbsp;&nbsp;&nbsp;
        Location: <b>{Enc(headerRow.LCode)} - {Enc(headerRow.Location)}</b>
      </div>

      <div class='sec-bar'>Project &amp; SO Information</div>
      <table>
        <tr>
          <td class='lbl'>Purchase Req No:</td><td><b>{Enc(headerRow.PurchReqId ?? docNo)}</b></td>
          <td class='lbl'>Purchase Req Date:</td><td>{FmtDate(headerRow.CreatedDateTime)}</td>
          <td class='lbl'>Procurement Nature:</td><td>{Enc(headerRow.ProcureNature)}</td>
        </tr>
        <tr>
          <td class='lbl'>Project ID:</td><td>{Enc(headerRow.ProjId)}</td>
          <td class='lbl'>Project Name:</td><td colspan='3'>{Enc(headerRow.ProjName)}</td>
        </tr>
        <tr>
          <td class='lbl'>SO ID:</td><td>{Enc(headerRow.SalesId)}</td>
          <td class='lbl'>SO Name:</td><td colspan='3'>{Enc(headerRow.SoName)}</td>
        </tr>
        <tr>
          <td class='lbl'>Dept Pool ID:</td><td>{Enc(headerRow.PurchPoolId)}</td>
          <td class='lbl'>Procurement Pool ID:</td><td colspan='3'>{Enc(headerRow.ProcurePoolId)}</td>
        </tr>
        <tr>
          <td class='lbl'>Sales Person:</td><td>{Enc(headerRow.SalesPerson)}</td>
          <td class='lbl'>Service Order ID/Name:</td><td colspan='3'>{Enc(headerRow.ServiceOrderId)} - {Enc(headerRow.SvtDescription)}</td>
        </tr>
        <tr>
          <td class='lbl'>Project Head:</td><td>{Enc(headerRow.SalesHead)}</td>
          <td class='lbl'>Service Object ID/Name:</td><td colspan='3'>{Enc(headerRow.ServiceObjectId)} - {Enc(headerRow.SObDescription)}</td>
        </tr>
      </table>

      <div class='sec-bar sec-bar-center'>Items Detail</div>
      <table>
        <thead>
          <tr>
            <th>Sr.#</th>
            <th>Priority Status</th>
            <th>ITEM ID</th>
            <th>Search Name</th>
            <th>Item Name</th>
            <th>FA</th>
            <th>Unit</th>
            <th>CPQ</th>
            <th>Target Price</th>
            <th>Req PO Date</th>
            <th>Req/Exec Delivery Date</th>
            <th>Available Stock</th>
            <th>LPQ</th>
            <th>LPR</th>
            <th>LPD</th>
            <th>Net Amount ({Enc(headerRow.Currency)})</th>
          </tr>
        </thead>
        <tbody>
          {itemsSb}
          <tr class='tot-row'>
            <td colspan='15' style='text-align:right;'>Total Amount</td>
            <td style='text-align:right;'>{FmtMoney(totalAmount)}</td>
          </tr>
        </tbody>
      </table>

      <div class='sec-bar sec-bar-center'>Electronic Approvals</div>
      {approvalsHtml}

      <div class='footer'>This document is electronically generated and does not require a signature. ({WebUtility.HtmlEncode(schemaStatus)})</div>";
    }

    internal static async Task<(bool Found, string? LogoDataUri)> TryReadPrRdlcPublicAsync(CancellationToken ct) =>
        await TryReadPrRdlcAsync(ct);

    private static string BuildPrReportHtml(
        string docNo,
        List<PrReportRow> rows,
        bool foundRdlc,
        string? logoDataUri)
    {
        string bodyHtml = BuildPrReportBodyHtml(docNo, rows, foundRdlc, logoDataUri);

        return $@"
<!DOCTYPE html>
<html>
<head>
<meta charset='utf-8' />
<style>
  body {{ font-family: Calibri, Arial, sans-serif; padding: 12px; color: #111827; font-size: 10px; }}
  .hdr-row {{ display: flex; justify-content: space-between; align-items: center; margin-bottom: 6px; }}
  .brand {{ font-size: 17px; font-weight: bold; color: #111827; }}
  .local-import {{ font-size: 10px; font-weight: bold; text-align: right; }}
  .banner {{ background: #800000; color: #FFFFFF; font-weight: bold; text-align: center; padding: 5px 8px; font-size: 12px; }}
  .org-line {{ text-align: center; padding: 5px 4px; font-size: 10px; }}
  .sec-bar {{ background: #800000; color: #FFFFFF; font-weight: bold; padding: 4px 8px; font-size: 11px; margin-top: 8px; }}
  .sec-bar-center {{ text-align: center; }}
  table {{ width: 100%; border-collapse: collapse; }}
  th, td {{ border: 1px solid #9CA3AF; padding: 3px 4px; }}
  th {{ background: #F3F4F6; font-weight: bold; }}
  .lbl {{ font-weight: bold; background: #F9FAFB; }}
  .tot-row td {{ font-weight: bold; background: #F9FAFB; }}
  .footer {{ margin-top: 12px; text-align: center; font-size: 9px; font-weight: bold; border-top: 1px dotted #374151; padding-top: 5px; }}
</style>
</head>
<body>
  {bodyHtml}
</body>
</html>";
    }

    private static bool HasApprover(PrReportRow r) =>
        !string.IsNullOrWhiteSpace(r.L1Name) || !string.IsNullOrWhiteSpace(r.L2Name) ||
        !string.IsNullOrWhiteSpace(r.L3Name) || !string.IsNullOrWhiteSpace(r.L4Name) ||
        !string.IsNullOrWhiteSpace(r.L5Name) || !string.IsNullOrWhiteSpace(r.L6Name);

    private static string BuildApprovalsTable(
        PrReportRow? r,
        Func<string?, string> enc,
        Func<DateTime?, string> fmtDate)
    {
        r ??= new PrReportRow();

        string CellBlock(string? status, string? name, string? desig, DateTime? dt, string? comments)
        {
            string dateHtml = (dt.HasValue && dt.Value.Year > 1900)
                ? $"<div style='font-size:9px;text-decoration:underline;'>{fmtDate(dt)}</div>"
                : string.Empty;
            string commentHtml = !string.IsNullOrWhiteSpace(comments)
                ? $"<div style='font-size:9px;color:#DC2626;'>{enc(comments)}</div>"
                : string.Empty;

            return $@"
                <td style='text-align:center;vertical-align:top;'>
                    <div style='font-weight:bold;border-bottom:1px dashed #374151;padding-bottom:2px;'>{enc(status)}</div>
                    <div style='font-weight:bold;margin-top:3px;'>{enc(name)}</div>
                    <div style='font-size:9px;color:#4B5563;'>{enc(desig)}</div>
                    {dateHtml}
                    {commentHtml}
                </td>";
        }

        return $@"
            <table>
                <tr>
                    {CellBlock(r.L1Status, r.L1Name, r.L1Designation, r.L1ActionDateTime, r.L1ApproverComments)}
                    {CellBlock(r.L2Status, r.L2Name, r.L2Designation, r.L2ActionDateTime, r.L2ApproverComments)}
                    {CellBlock(r.L3Status, r.L3Name, r.L3Designation, r.L3ActionDateTime, r.L3ApproverComments)}
                </tr>
            </table>";
    }
}