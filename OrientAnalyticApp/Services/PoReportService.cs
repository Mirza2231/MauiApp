using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Xml.Linq;
using OrientAnalyticApp.Models;

namespace OrientAnalyticApp.Services;

public sealed class PoReportResult
{
    public string PurchId { get; init; } = string.Empty;
    public bool FoundRdlcFile { get; init; }
    public List<string> RdlcFields { get; init; } = new();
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
        var response = await _httpClient.GetFromJsonAsync<PoReportResponse>(url, ct);

        if (response is null || !response.Success)
            throw new InvalidOperationException($"Failed to load PO report data for {cleanPo}.");

        var rows = response.Data ?? new List<PoReportRow>();
        var prRows = response.PrData ?? new List<PrReportRow>();

        var (foundRdlc, rdlcFields, logoDataUri) = await TryReadPoRdlcAsync(ct);

        string? linkedPrHtmlSection = null;
        if (prRows.Count > 0)
        {
            var (foundPrRdlc, prLogoUri) = await PrReportService.TryReadPrRdlcPublicAsync(ct);
            string prId = prRows.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.PurchReqId))?.PurchReqId
                          ?? rows.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.PurchReqId))?.PurchReqId
                          ?? cleanPo;

            linkedPrHtmlSection = PrReportService.BuildPrReportBodyHtml(
                prId,
                prRows,
                foundPrRdlc,
                prLogoUri ?? logoDataUri);
        }

        string html = BuildPoReportHtml(cleanPo, rows, foundRdlc, rdlcFields, logoDataUri, linkedPrHtmlSection);

        return new PoReportResult
        {
            PurchId = cleanPo,
            FoundRdlcFile = foundRdlc,
            RdlcFields = rdlcFields,
            Rows = rows,
            HtmlPreview = html
        };
    }

    private static async Task<(bool Found, List<string> Fields, string? LogoDataUri)> TryReadPoRdlcAsync(CancellationToken ct)
    {
        string[] candidatePaths = { "Reports/Po.rdlc", "Reports/PO.rdlc" };
        var fields = new List<string>();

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
                    foreach (var field in doc.Descendants(ns + "Field"))
                    {
                        string? name = field.Attribute("Name")?.Value;
                        if (!string.IsNullOrWhiteSpace(name))
                            fields.Add(name);
                    }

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

                return (true, fields, logoDataUri);
            }
            catch
            {
                // Try next casing
            }
        }

        return (false, fields, null);
    }

    private static string BuildPoReportHtml(
        string purchId,
        List<PoReportRow> rows,
        bool foundRdlc,
        List<string> rdlcFields,
        string? logoDataUri,
        string? linkedPrHtmlSection)
    {
        var poRows = rows
            .Where(r => string.Equals(r.Section?.Trim(), "PURCHORDER", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var paymentRows = rows
            .Where(r => string.Equals(r.Section?.Trim(), "PAYMENTTERMS", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var approvalRow = rows
            .FirstOrDefault(r => string.Equals(r.Section?.Trim(), "WFLOWAPPROVAL", StringComparison.OrdinalIgnoreCase))
            ?? rows.FirstOrDefault(r => HasApprover(r));

        var headerRow = poRows.FirstOrDefault() ?? rows.FirstOrDefault() ?? new PoReportRow();

        string Enc(string? v) => WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(v) ? "-" : v.Trim());
        string FmtDate(DateTime? d) =>
            d.HasValue && d.Value.Year > 1900 ? d.Value.ToString("dd/MM/yyyy") : "-";
        string FmtMoney(decimal? val) => (val ?? 0m).ToString("#,0.00;(#,0.00);0.00");

        var lineItemsSb = new StringBuilder();
        int sr = 1;
        decimal sumTax = 0m;
        decimal sumLineAmt = 0m;
        decimal advanceTax = headerRow.AdvanceIncomeTax ?? 0m;

        foreach (var line in poRows)
        {
            decimal qty = line.PurchQty ?? 0m;
            decimal rate = line.PurchasePrice ?? 0m;
            decimal tax = line.LineTax ?? 0m;
            decimal netAmt = line.LineAmount ?? line.NetAmount ?? 0m;

            sumTax += tax;
            sumLineAmt += netAmt;

            lineItemsSb.Append($@"
                <tr>
                    <td style='text-align:center;'>{sr++}</td>
                    <td>{Enc(line.ItemId)}</td>
                    <td>{Enc(line.SearchName)}</td>
                    <td>{Enc(line.ItemName)}</td>
                    <td style='text-align:center;'>{qty:0.00}</td>
                    <td style='text-align:center;'>{Enc(line.Unit)}</td>
                    <td style='text-align:right;'>{FmtMoney(rate)}</td>
                    <td style='text-align:right;'>-</td>
                    <td style='text-align:right;'>{FmtMoney(tax)}</td>
                    <td style='text-align:right;'>{FmtMoney(netAmt)}</td>
                </tr>");
        }

        if (poRows.Count == 0)
        {
            lineItemsSb.Append("<tr><td colspan='10' style='text-align:center;'>No PO line items returned.</td></tr>");
        }

        decimal totalWithGst = sumTax + sumLineAmt + advanceTax;

        var payTermsSb = new StringBuilder();
        int pSr = 1;
        foreach (var pt in paymentRows)
        {
            payTermsSb.Append($@"
                <tr>
                    <td style='text-align:center;'>{pSr++}</td>
                    <td>{Enc(pt.VendorName)}</td>
                    <td>{Enc(pt.LineStatus)}</td>
                    <td style='text-align:center;'>{(pt.PurchQty ?? 0m):0}</td>
                    <td style='text-align:right;'>{FmtMoney(pt.NetAmount)}</td>
                    <td style='text-align:right;'>{FmtDate(pt.DueDate)}</td>
                </tr>");
        }

        if (paymentRows.Count == 0)
        {
            payTermsSb.Append("<tr><td colspan='6' style='text-align:center;'>No payment terms rows returned.</td></tr>");
        }

        string approvalsHtml = BuildApprovalsTable(approvalRow, Enc, FmtDate);
        string schemaInfo = foundRdlc
            ? $"RDLC Bound: Reports/Po.rdlc ({rdlcFields.Count} fields)"
            : "RDLC Schema: Reports/Po.rdlc (fallback layout)";
        string logoHtml = string.IsNullOrWhiteSpace(logoDataUri)
            ? string.Empty
            : $"<img src='{logoDataUri}' style='max-height:52px;width:auto;display:block;margin-bottom:6px;' />";

        string linkedPrHtml = string.IsNullOrWhiteSpace(linkedPrHtmlSection)
            ? string.Empty
            : $"<div class='pr-page-break'>{linkedPrHtmlSection}</div>";

        return $@"
<!DOCTYPE html>
<html>
<head>
<meta charset='utf-8' />
<style>
  body {{ font-family: Calibri, Arial, sans-serif; padding: 14px; color: #111827; font-size: 11px; }}
  .hdr-row {{ display: flex; justify-content: space-between; align-items: center; margin-bottom: 6px; }}
  .brand {{ font-size: 18px; font-weight: bold; color: #111827; margin-bottom: 4px; }}
  .local-import {{ font-size: 10px; font-weight: bold; text-align: right; }}
  .submeta {{ font-size: 10px; color: #6B7280; margin-bottom: 8px; }}
  .banner {{ background: #800000; color: #FFFFFF; font-weight: bold; text-align: center; padding: 5px 8px; font-size: 12px; }}
  .org-line {{ text-align: center; padding: 5px 4px; font-size: 10px; }}
  .sec-bar {{ background: #800000; color: #FFFFFF; font-weight: bold; padding: 4px 8px; font-size: 11px; margin-top: 10px; }}
  .sec-bar-center {{ text-align: center; }}
  .center-info {{ text-align: center; padding: 5px 4px; font-size: 11px; }}
  table {{ width: 100%; border-collapse: collapse; }}
  th, td {{ border: 1px solid #9CA3AF; padding: 4px 6px; }}
  th {{ background: #F3F4F6; font-weight: bold; }}
  .lbl {{ font-weight: bold; background: #F9FAFB; width: 16%; }}
  .tot-row td {{ font-weight: bold; background: #F9FAFB; }}
  .footer {{ margin-top: 14px; text-align: center; font-size: 10px; font-weight: bold; border-top: 1px solid #D1D5DB; padding-top: 6px; }}
  .pr-page-break {{ page-break-before: always; break-before: page; margin-top: 24px; font-size: 10px; }}
  .pr-page-break th, .pr-page-break td {{ padding: 3px 4px; }}
  .pr-page-break .footer {{ border-top: 1px dotted #374151; font-size: 9px; }}
</style>
</head>
<body>
  {logoHtml}
  <div class='brand'>Orient Energy Systems (Private) Limited</div>
  <div class='submeta'>{WebUtility.HtmlEncode(schemaInfo)} &bull; PO: {Enc(purchId)}</div>

  <div class='banner'>{Enc(headerRow.PurchaseType)} ({Enc(headerRow.PoType)})</div>
  <div class='center-info'>
    Department : <b>{Enc(headerRow.Department)}</b> &nbsp;&nbsp;
    Location: <b>{Enc(headerRow.Location)}</b> &nbsp;&nbsp;
    Section : <b>{Enc(headerRow.SecName)}</b>
  </div>

  <div class='sec-bar'>Supplier Details</div>
  <table>
    <tr>
      <td class='lbl'>Vendor Name:</td><td>{Enc(headerRow.VendorName)}</td>
      <td class='lbl'>Purchase Order No:</td><td><b>{Enc(headerRow.PurchId ?? purchId)}</b></td>
    </tr>
    <tr>
      <td class='lbl'>Address:</td><td>{Enc(headerRow.PrimaryAddress)}</td>
      <td class='lbl'>Purchase Order Date:</td><td>{FmtDate(headerRow.CreatedDateTime)}</td>
    </tr>
    <tr>
      <td class='lbl'>Telephone:</td><td>{Enc(headerRow.Telephone)}</td>
      <td class='lbl'>Site / Warehouse:</td><td>{Enc(headerRow.Site)} / {Enc(headerRow.Warehouse)}</td>
    </tr>
    <tr>
      <td class='lbl'>Email:</td><td>{Enc(headerRow.Email)}</td>
      <td class='lbl'>Vendor Reference:</td><td>{Enc(headerRow.CustomerReference)}</td>
    </tr>
    <tr>
      <td class='lbl'>Pool:</td><td>{Enc(headerRow.PurchPoolId)}</td>
      <td class='lbl'>Status:</td><td>{Enc(headerRow.Status)}</td>
    </tr>
    <tr>
      <td class='lbl'>Remarks:</td><td colspan='3'>{Enc(headerRow.Remarks)}</td>
    </tr>
  </table>

  <div class='sec-bar sec-bar-center'>Project &amp; SO Information</div>
  <table>
    <tr>
      <td class='lbl'>Project Name:</td><td>{Enc(headerRow.ProjName)}</td>
      <td class='lbl'>Project #:</td><td>{Enc(headerRow.ProjId)}</td>
      <td class='lbl'>Location:</td><td>{Enc(headerRow.Location)}</td>
    </tr>
    <tr>
      <td class='lbl'>SO Name:</td><td>{Enc(headerRow.SalesName)}</td>
      <td class='lbl'>SO #:</td><td>{Enc(headerRow.SlSalesId)}</td>
      <td class='lbl'>Department:</td><td>{Enc(headerRow.Department)}</td>
    </tr>
    <tr>
      <td class='lbl'>PR ID:</td><td>{Enc(headerRow.PurchReqId)}</td>
      <td class='lbl'>Currency:</td><td>{Enc(headerRow.Currency)}</td>
      <td class='lbl'>Section:</td><td>{Enc(headerRow.SecName)}</td>
    </tr>
  </table>

  <div class='sec-bar sec-bar-center'>Payment Terms</div>
  <table>
    <thead>
      <tr>
        <th style='width:6%;'>Sr.#</th>
        <th>Payment Description</th>
        <th>Payment Method</th>
        <th style='width:9%;'>Pay %</th>
        <th style='width:16%;'>Amount</th>
        <th style='width:14%;'>Due Date</th>
      </tr>
    </thead>
    <tbody>{payTermsSb}</tbody>
  </table>

  <div class='sec-bar sec-bar-center'>Line Items</div>
  <table>
    <thead>
      <tr>
        <th style='width:5%;'>S.no</th>
        <th style='width:11%;'>ITEM ID</th>
        <th style='width:10%;'>Search Name</th>
        <th>Item Name</th>
        <th style='width:8%;'>Quantity</th>
        <th style='width:6%;'>Unit</th>
        <th style='width:10%;'>Rate</th>
        <th style='width:8%;'>Discount</th>
        <th style='width:9%;'>Line Tax</th>
        <th style='width:12%;'>Net Amount (excl. Tax)</th>
      </tr>
    </thead>
    <tbody>
      {lineItemsSb}
      <tr class='tot-row'>
        <td colspan='8' style='text-align:right;'>Totals:</td>
        <td style='text-align:right;'>{FmtMoney(sumTax)}</td>
        <td style='text-align:right;'>{FmtMoney(sumLineAmt)}</td>
      </tr>
      <tr class='tot-row'>
        <td colspan='9' style='text-align:right;'>Advance Income Tax:</td>
        <td style='text-align:right;'>{FmtMoney(advanceTax)}</td>
      </tr>
      <tr class='tot-row'>
        <td colspan='9' style='text-align:right;'>Total Amount with GST:</td>
        <td style='text-align:right;'>{FmtMoney(totalWithGst)}</td>
      </tr>
    </tbody>
  </table>

  <div class='sec-bar sec-bar-center'>Electronic Approvals</div>
  {approvalsHtml}

  <div class='footer'>This document is electronically generated and does not require a signature.</div>
  {linkedPrHtml}
</body>
</html>";
    }

    private static bool HasApprover(PoReportRow r) =>
        !string.IsNullOrWhiteSpace(r.L1Name) || !string.IsNullOrWhiteSpace(r.L2Name) ||
        !string.IsNullOrWhiteSpace(r.L3Name) || !string.IsNullOrWhiteSpace(r.L4Name) ||
        !string.IsNullOrWhiteSpace(r.L5Name) || !string.IsNullOrWhiteSpace(r.L6Name);

    private static string BuildApprovalsTable(
        PoReportRow? r,
        Func<string?, string> enc,
        Func<DateTime?, string> fmtDate)
    {
        r ??= new PoReportRow();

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
                    <div style='font-size:10px;color:#4B5563;'>{enc(desig)}</div>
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
                <tr>
                    {CellBlock(r.L4Status, r.L4Name, r.L4Designation, r.L4ActionDateTime, r.L4ApproverComments)}
                    {CellBlock(r.L5Status, r.L5Name, r.L5Designation, r.L5ActionDateTime, r.L5ApproverComments)}
                    {CellBlock(r.L6Status, r.L6Name, r.L6Designation, r.L6ActionDateTime, r.L6ApproverComments)}
                </tr>
            </table>";
    }
}