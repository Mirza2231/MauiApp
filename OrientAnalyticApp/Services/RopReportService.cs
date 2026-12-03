using System.Net;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using OrientAnalyticApp.Models;
using OrientAnalyticApp.Services;

namespace OrientAnalyticApp.Services;

public sealed class RopReportResult
{
    public string RopDocNo { get; init; } = string.Empty;
    public string PurchId { get; init; } = string.Empty;
    public string PurchReqId { get; init; } = string.Empty;
    public List<RopReportRow> Rows { get; init; } = new();
    public string HtmlPreview { get; init; } = string.Empty;
}

public sealed class RopReportService : IRopReportService
{
    private const string ReportEndpointBase =
        "https://ep.orient-power.com:86/approval/ApprovalWorkFlow/ROPReport";

    private readonly HttpClient _httpClient;
    private readonly IPoReportService _poReportService;
    private readonly IPrReportService _prReportService;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public RopReportService(
        HttpClient httpClient,
        IPoReportService poReportService,
        IPrReportService prReportService)
    {
        _httpClient = httpClient;
        _poReportService = poReportService;
        _prReportService = prReportService;
    }

    public async Task<RopReportResult> LoadRopReportAsync(string ropDocNo, CancellationToken ct = default)
    {
        string cleanRop = (ropDocNo ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(cleanRop))
            throw new ArgumentException("ROP document number is required.", nameof(ropDocNo));

        string url = $"{ReportEndpointBase}?Pono={Uri.EscapeDataString(cleanRop)}";
        string json = await _httpClient.GetStringAsync(url, ct);

        RopReportApiResponse? payload = JsonSerializer.Deserialize<RopReportApiResponse>(json, JsonOptions);
        List<RopReportRow> rows = payload?.RopData ?? new List<RopReportRow>();

        if (rows.Count == 0)
        {
            return new RopReportResult
            {
                RopDocNo = cleanRop,
                Rows = rows,
                HtmlPreview = BuildEmptyHtml($"No ROP report data found for {cleanRop}.")
            };
        }

        string? logoDataUri = await TryLoadLogoDataUriFromRdlcAsync(ct);

        RopReportRow info = rows.FirstOrDefault(r =>
            string.Equals(r.SECTION?.Trim(), "ROPINFORMATION", StringComparison.OrdinalIgnoreCase))
            ?? rows.First();

        string purchId = (info.PURCHID ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(purchId))
            purchId = (rows.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.PURCHID))?.PURCHID ?? string.Empty).Trim();

        string purchReqId = (info.PurchReqId ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(purchReqId))
            purchReqId = (rows.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.PurchReqId))?.PurchReqId ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(purchReqId) && payload?.PoData is { Count: > 0 })
            purchReqId = (payload.PoData.FirstOrDefault(p => !string.IsNullOrWhiteSpace(p.PurchReqId))?.PurchReqId ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(purchReqId) && payload?.PrData is { Count: > 0 })
            purchReqId = (payload.PrData.FirstOrDefault(p => !string.IsNullOrWhiteSpace(p.PurchReqId))?.PurchReqId ?? string.Empty).Trim();

        // Page 1: ROP Report
        string page1RopHtml = BuildRopPageHtml(rows, info, logoDataUri);

        // Page 2: Linked PO Report
        string page2PoHtml = payload?.PoData is { Count: > 0 }
            ? BuildPoPageFromRows(purchId, payload.PoData, logoDataUri)
            : (!string.IsNullOrWhiteSpace(purchId)
                ? await SafeGetPoBodyHtmlAsync(purchId, ct)
                : "<div class='muted'>Linked PO ID not available.</div>");

        // Page 3: Linked PR Report
        string page3PrHtml = payload?.PrData is { Count: > 0 }
            ? BuildPrPageFromRows(purchReqId, payload.PrData, logoDataUri)
            : (!string.IsNullOrWhiteSpace(purchReqId)
                ? await SafeGetPrBodyHtmlAsync(purchReqId, ct)
                : "<div class='muted'>Linked PR ID not available.</div>");

        string combinedHtml = WrapThreePagesHtml(
            title: $"ROP Report - {info.ropdocno ?? cleanRop}",
            page1Html: page1RopHtml,
            page2Html: page2PoHtml,
            page3Html: page3PrHtml);

        return new RopReportResult
        {
            RopDocNo = info.ropdocno ?? cleanRop,
            PurchId = purchId,
            PurchReqId = purchReqId,
            Rows = rows,
            HtmlPreview = combinedHtml
        };
    }

    private static async Task<string?> TryLoadLogoDataUriFromRdlcAsync(CancellationToken ct)
    {
        string[] candidatePaths =
        {
            "Reports/ropReport.rdlc",
            "Reports/Rop.rdlc",
            "Reports/ROP.rdlc",
            "Resources/Raw/Reports/ropReport.rdlc"
        };

        foreach (string path in candidatePaths)
        {
            try
            {
                using Stream stream = await FileSystem.OpenAppPackageFileAsync(path);
                using var reader = new StreamReader(stream, Encoding.UTF8);
                string xml = await reader.ReadToEndAsync(ct);

                var doc = XDocument.Parse(xml);
                XNamespace? ns = doc.Root?.Name.Namespace;
                if (ns is null)
                    continue;

                var embeddedImages = doc.Descendants(ns + "EmbeddedImage").ToList();
                var logoNode = embeddedImages.FirstOrDefault(e =>
                    string.Equals(e.Attribute("Name")?.Value, "OESLogo", StringComparison.OrdinalIgnoreCase))
                    ?? embeddedImages.FirstOrDefault();

                if (logoNode is null)
                    continue;

                string mimeType = logoNode.Element(ns + "MIMEType")?.Value?.Trim() ?? "image/jpeg";
                if (string.IsNullOrWhiteSpace(mimeType))
                    mimeType = "image/jpeg";

                string base64 = (logoNode.Element(ns + "ImageData")?.Value ?? string.Empty)
                    .Replace("\r", string.Empty)
                    .Replace("\n", string.Empty)
                    .Trim();

                if (!string.IsNullOrWhiteSpace(base64))
                    return $"data:{mimeType};base64,{base64}";
            }
            catch
            {
                // Try next candidate path
            }
        }

        return null;
    }

    private static string BuildCompanyHeaderHtml(string subtitle, string? logoDataUri)
    {
        string logoTag = !string.IsNullOrWhiteSpace(logoDataUri)
            ? $"<img src='{logoDataUri}' alt='OES Logo' class='company-logo' />"
            : string.Empty;

        return $"""
        <div class='company-header'>
          <div class='header-row'>
            {logoTag}
            <div>
              <div class='company-title'>Orient Energy Systems (Private) Limited</div>
              <div class='doc-subtitle'>{subtitle}</div>
            </div>
          </div>
        </div>
        """;
    }

    private async Task<string> SafeGetPoBodyHtmlAsync(string purchId, CancellationToken ct)
    {
        try
        {
            PoReportResult poResult = await _poReportService.LoadPoReportAsync(purchId, ct);
            return ExtractBodyContent(poResult.HtmlPreview);
        }
        catch (Exception ex)
        {
            return $"<div class='error-box'>Could not load linked PO ({Enc(purchId)}): {Enc(ex.Message)}</div>";
        }
    }

    private async Task<string> SafeGetPrBodyHtmlAsync(string purchReqId, CancellationToken ct)
    {
        try
        {
            PrReportResult prResult = await _prReportService.LoadPrReportAsync(purchReqId, ct);
            return ExtractBodyContent(prResult.HtmlPreview);
        }
        catch (Exception ex)
        {
            return $"<div class='error-box'>Could not load linked PR ({Enc(purchReqId)}): {Enc(ex.Message)}</div>";
        }
    }

    private static string ExtractBodyContent(string fullHtml)
    {
        if (string.IsNullOrWhiteSpace(fullHtml))
            return string.Empty;

        int bodyStart = fullHtml.IndexOf("<body", StringComparison.OrdinalIgnoreCase);
        if (bodyStart < 0)
            return fullHtml;

        int bodyOpenEnd = fullHtml.IndexOf('>', bodyStart);
        if (bodyOpenEnd < 0)
            return fullHtml;

        int bodyClose = fullHtml.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
        if (bodyClose <= bodyOpenEnd)
            return fullHtml[(bodyOpenEnd + 1)..];

        return fullHtml[(bodyOpenEnd + 1)..bodyClose];
    }

    private static string BuildPoPageFromRows(string purchId, List<PoReportRow> rows, string? logoDataUri)
    {
        var poLines = rows
            .Where(r => string.Equals(r.Section?.Trim(), "PURCHORDER", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var paymentLines = rows
            .Where(r => string.Equals(r.Section?.Trim(), "PAYMENTTERMS", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var header = poLines.FirstOrDefault() ?? rows.FirstOrDefault() ?? new PoReportRow();
        string resolvedPoNo = !string.IsNullOrWhiteSpace(header.PurchId) ? header.PurchId! : purchId;

        var sb = new StringBuilder();
        sb.AppendLine(BuildCompanyHeaderHtml($"Purchase Order — {Enc(resolvedPoNo)}", logoDataUri));

        sb.AppendLine("<div class='section-banner'>Supplier &amp; Order Details</div>");
        sb.AppendLine("<table class='grid-table info-table'>");
        sb.AppendLine($"  <tr><td class='lbl'>Vendor:</td><td colspan='3'>{Enc(header.VendorName)}</td><td class='lbl'>PO No:</td><td>{Enc(resolvedPoNo)}</td></tr>");
        sb.AppendLine($"  <tr><td class='lbl'>Address:</td><td colspan='3'>{Enc(header.PrimaryAddress)}</td><td class='lbl'>PO Date:</td><td>{FmtNon1900Date(header.CreatedDateTime, "dd-MMM-yyyy")}</td></tr>");
        sb.AppendLine($"  <tr><td class='lbl'>Project:</td><td colspan='3'>{Enc(header.ProjId)} - {Enc(header.ProjName)}</td><td class='lbl'>PR No:</td><td>{Enc(header.PurchReqId)}</td></tr>");
        sb.AppendLine("</table>");

        if (paymentLines.Count > 0)
        {
            sb.AppendLine("<div class='section-banner'>Payment Terms</div>");
            sb.AppendLine("<table class='grid-table data-table'>");
            sb.AppendLine("  <thead><tr><th>Sr.#</th><th>Description</th><th>Method</th><th>Pay %</th><th>Amount</th></tr></thead><tbody>");
            int pIdx = 1;
            foreach (var pt in paymentLines)
            {
                sb.AppendLine("    <tr>");
                sb.AppendLine($"      <td class='center'>{pIdx++}</td>");
                sb.AppendLine($"      <td>{Enc(pt.VendorName)}</td>");
                sb.AppendLine($"      <td class='center'>{Enc(pt.LineStatus)}</td>");
                sb.AppendLine($"      <td class='right'>{FmtNum(pt.PurchQty, "0.##")}</td>");
                sb.AppendLine($"      <td class='right'>{FmtNum(pt.NetAmount, "#,0.00")}</td>");
                sb.AppendLine("    </tr>");
            }
            sb.AppendLine("  </tbody></table>");
        }

        sb.AppendLine("<div class='section-banner'>Line Items</div>");
        sb.AppendLine("<table class='grid-table data-table compact'>");
        sb.AppendLine("  <thead><tr><th>#</th><th>Item ID</th><th>Search Name</th><th>Item Name</th><th>Qty</th><th>Unit</th><th>Rate</th><th>Tax</th><th>Net Amount</th></tr></thead><tbody>");

        decimal totalTax = 0m;
        decimal totalNet = 0m;
        int idx = 1;

        foreach (var line in poLines)
        {
            decimal qty = line.PurchQty ?? 0m;
            decimal price = line.PurchasePrice ?? 0m;
            decimal tax = line.LineTax ?? 0m;
            decimal net = line.LineAmount ?? line.NetAmount ?? 0m;
            totalTax += tax;
            totalNet += net;

            sb.AppendLine("    <tr>");
            sb.AppendLine($"      <td class='center'>{idx++}</td>");
            sb.AppendLine($"      <td>{Enc(line.ItemId)}</td>");
            sb.AppendLine($"      <td>{Enc(line.SearchName)}</td>");
            sb.AppendLine($"      <td>{Enc(line.ItemName)}</td>");
            sb.AppendLine($"      <td class='right'>{FmtNum(qty, "0.00")}</td>");
            sb.AppendLine($"      <td class='center'>{Enc(line.Unit)}</td>");
            sb.AppendLine($"      <td class='right'>{FmtNum(price, "#,0.00")}</td>");
            sb.AppendLine($"      <td class='right'>{FmtNum(tax, "#,0.00")}</td>");
            sb.AppendLine($"      <td class='right'>{FmtNum(net, "#,0.00")}</td>");
            sb.AppendLine("    </tr>");
        }

        if (poLines.Count == 0)
            sb.AppendLine("    <tr><td colspan='9' class='center muted'>No PO line items</td></tr>");

        decimal grandTotal = totalTax + totalNet + (header.AdvanceIncomeTax ?? 0m);
        sb.AppendLine($"    <tr><td colspan='7' class='right'><strong>Totals:</strong></td><td class='right'><strong>{FmtNum(totalTax, "#,0.00")}</strong></td><td class='right'><strong>{FmtNum(totalNet, "#,0.00")}</strong></td></tr>");
        sb.AppendLine($"    <tr><td colspan='8' class='right'><strong>Total Amount with GST:</strong></td><td class='right'><strong>{FmtNum(grandTotal, "#,0.00")}</strong></td></tr>");
        sb.AppendLine("  </tbody></table>");

        return sb.ToString();
    }

    private static string BuildPrPageFromRows(string purchReqId, List<PrReportRow> rows, string? logoDataUri)
    {
        var reqLines = rows
            .Where(r => string.Equals(r.Section?.Trim(), "PURCHREQUISITION", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var header = reqLines.FirstOrDefault() ?? rows.FirstOrDefault() ?? new PrReportRow();
        string resolvedPrNo = !string.IsNullOrWhiteSpace(header.PurchReqId) ? header.PurchReqId! : purchReqId;

        var sb = new StringBuilder();
        sb.AppendLine(BuildCompanyHeaderHtml($"Purchase Requisition — {Enc(resolvedPrNo)}", logoDataUri));

        sb.AppendLine("<div class='section-banner'>Requisition &amp; Project Details</div>");
        sb.AppendLine("<table class='grid-table info-table'>");
        sb.AppendLine($"  <tr><td class='lbl'>PR No:</td><td>{Enc(resolvedPrNo)}</td><td class='lbl'>PR Date:</td><td>{FmtNon1900Date(header.CreatedDateTime, "dd-MMM-yyyy")}</td><td class='lbl'>Nature:</td><td>{Enc(header.ProcureNature)}</td></tr>");
        sb.AppendLine($"  <tr><td class='lbl'>Project:</td><td colspan='3'>{Enc(header.ProjId)} - {Enc(header.ProjName)}</td><td class='lbl'>SO No:</td><td>{Enc(header.SalesId)}</td></tr>");
        sb.AppendLine($"  <tr><td class='lbl'>Department:</td><td colspan='3'>{Enc(header.Department)}</td><td class='lbl'>Section:</td><td>{Enc(header.SecName)}</td></tr>");
        sb.AppendLine("</table>");

        sb.AppendLine("<div class='section-banner'>Items Detail</div>");
        sb.AppendLine("<table class='grid-table data-table compact'>");
        sb.AppendLine("  <thead><tr><th>#</th><th>Item ID</th><th>Search Name</th><th>Item Name</th><th>Qty</th><th>Unit</th><th>Target Price</th><th>Net Amount</th></tr></thead><tbody>");

        decimal totalAmt = 0m;
        int idx = 1;

        foreach (var line in reqLines)
        {
            decimal amt = line.NetAmount ?? 0m;
            totalAmt += amt;

            sb.AppendLine("    <tr>");
            sb.AppendLine($"      <td class='center'>{idx++}</td>");
            sb.AppendLine($"      <td>{Enc(line.ItemId)}</td>");
            sb.AppendLine($"      <td>{Enc(line.SearchName)}</td>");
            sb.AppendLine($"      <td>{Enc(line.ItemName)}</td>");
            sb.AppendLine($"      <td class='right'>{FmtNum(line.PurchQty, "0.00")}</td>");
            sb.AppendLine($"      <td class='center'>{Enc(line.Unit)}</td>");
            sb.AppendLine($"      <td class='right'>{FmtNum(line.PurchasePrice, "#,0.00")}</td>");
            sb.AppendLine($"      <td class='right'>{FmtNum(amt, "#,0.00")}</td>");
            sb.AppendLine("    </tr>");
        }

        if (reqLines.Count == 0)
            sb.AppendLine("    <tr><td colspan='8' class='center muted'>No PR line items</td></tr>");

        sb.AppendLine($"    <tr><td colspan='7' class='right'><strong>Total Amount:</strong></td><td class='right'><strong>{FmtNum(totalAmt, "#,0.00")}</strong></td></tr>");
        sb.AppendLine("  </tbody></table>");

        return sb.ToString();
    }

    private static string BuildRopPageHtml(List<RopReportRow> rows, RopReportRow info, string? logoDataUri)
    {
        var receipts = rows
            .Where(r => string.Equals(r.SECTION?.Trim(), "PRODUCTRECEIPT", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(r => r.deliverydate ?? DateTime.MinValue)
            .ToList();

        var historyInvoices = rows
            .Where(r => string.Equals(r.SECTION?.Trim(), "HISTORYINVOICES", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var pendingInvoices = rows
            .Where(r => string.Equals(r.SECTION?.Trim(), "PENDINGINVOICES", StringComparison.OrdinalIgnoreCase))
            .ToList();

        RopReportRow approval = rows.FirstOrDefault(r =>
            string.Equals(r.SECTION?.Trim(), "WFLOWAPPROVAL", StringComparison.OrdinalIgnoreCase))
            ?? info;

        var sb = new StringBuilder();

        sb.AppendLine(BuildCompanyHeaderHtml($"Release of Payment (ROP) — {Enc(info.ropdocno)}", logoDataUri));

        // 1. ROP Information
        sb.AppendLine("<div class='section-banner'>ROP Information</div>");
        sb.AppendLine("<table class='grid-table info-table'>");
        sb.AppendLine("  <tr>");
        sb.AppendLine($"    <td class='lbl'>ROP Doc No:</td><td>{Enc(info.ropdocno)}</td>");
        sb.AppendLine($"    <td class='lbl'>PO No / Date:</td><td>{Enc(info.PURCHID)} — {FmtNon1900Date(info.POdate, "dd-MMM-yyyy")}</td>");
        sb.AppendLine($"    <td class='lbl'>ROP Date:</td><td>{FmtNon1900Date(info.RopDate, "dd-MMM-yyyy")}</td>");
        sb.AppendLine("  </tr>");
        sb.AppendLine("  <tr>");
        sb.AppendLine($"    <td class='lbl'>Vendor:</td><td colspan='3'>{Enc(info.VendorName)}</td>");
        sb.AppendLine($"    <td class='lbl'>PR No:</td><td>{Enc(info.PurchReqId)}</td>");
        sb.AppendLine("  </tr>");
        sb.AppendLine("  <tr>");
        sb.AppendLine($"    <td class='lbl'>Address:</td><td colspan='3'>{Enc(info.PRIMARY_ADDRESS)}</td>");
        sb.AppendLine($"    <td class='lbl'>Currency:</td><td>{Enc(info.Currency)}</td>");
        sb.AppendLine("  </tr>");
        sb.AppendLine("  <tr>");
        sb.AppendLine($"    <td class='lbl'>SO No/Name:</td><td colspan='3'>{Enc(info.SONo)} - {Enc(info.SOName)}</td>");
        sb.AppendLine($"    <td class='lbl'>Vendor NTN:</td><td>{Enc(info.NTN)}</td>");
        sb.AppendLine("  </tr>");
        sb.AppendLine("  <tr>");
        sb.AppendLine($"    <td class='lbl'>Proj ID/Name:</td><td colspan='3'>{Enc(info.PROJID)} - {Enc(info.ProjName)}</td>");
        sb.AppendLine($"    <td class='lbl'>Pool:</td><td>{Enc(info.PurchPoolId)}</td>");
        sb.AppendLine("  </tr>");
        sb.AppendLine("</table>");

        sb.AppendLine("<table class='grid-table info-table top-gap-sm'>");
        sb.AppendLine("  <tr>");
        sb.AppendLine($"    <td class='lbl'>Department:</td><td>{Enc(info.Department)}</td>");
        sb.AppendLine($"    <td class='lbl'>Location:</td><td>{Enc(info.Location)}</td>");
        sb.AppendLine("  </tr>");
        sb.AppendLine("  <tr>");
        sb.AppendLine($"    <td class='lbl'>Section:</td><td>{Enc(info.SecName)}</td>");
        sb.AppendLine($"    <td class='lbl'>Region:</td><td>{Enc(info.Region)}</td>");
        sb.AppendLine("  </tr>");
        sb.AppendLine("</table>");

        if (!string.IsNullOrWhiteSpace(info.Comments))
            sb.AppendLine($"<div class='comments-box'><strong>Comments:</strong> {Enc(info.Comments)}</div>");

        // 2. Bank Information
        sb.AppendLine("<div class='section-banner'>Bank Information</div>");
        sb.AppendLine("<table class='grid-table info-table'>");
        sb.AppendLine("  <tr><td class='lbl'>Bank Name:</td><td></td><td class='lbl'>Swift Code:</td><td></td></tr>");
        sb.AppendLine("  <tr><td class='lbl'>Acct No:</td><td></td><td class='lbl'>IBAN No:</td><td></td></tr>");
        sb.AppendLine("</table>");

        // 3. Product Receipt
        sb.AppendLine("<div class='section-banner'>Product Receipt</div>");
        sb.AppendLine("<table class='grid-table data-table'>");
        sb.AppendLine("  <thead><tr><th>PackingSlipId</th><th>Date</th><th>Voucher</th><th>Amount</th></tr></thead>");
        sb.AppendLine("  <tbody>");
        if (receipts.Count == 0)
        {
            sb.AppendLine("    <tr><td colspan='4' class='center muted'>No product receipts</td></tr>");
        }
        else
        {
            foreach (var r in receipts)
            {
                sb.AppendLine("    <tr>");
                sb.AppendLine($"      <td class='center'>{Enc(r.PackingSlipId)}</td>");
                sb.AppendLine($"      <td class='center'>{FmtNon1900Date(r.deliverydate, "MM/dd/yyyy")}</td>");
                sb.AppendLine($"      <td class='center'>{Enc(r.Voucher)}</td>");
                sb.AppendLine($"      <td class='right'>{FmtNum(r.GRNAmount, "#,0;(#,0)")}</td>");
                sb.AppendLine("    </tr>");
            }
        }
        sb.AppendLine("  </tbody></table>");

        // 4. Invoice History
        sb.AppendLine("<div class='section-banner'>Invoice History</div>");
        sb.AppendLine("<table class='grid-table data-table compact'>");
        sb.AppendLine("  <thead><tr>");
        sb.AppendLine("    <th>ROP Date</th><th>Invoice Date</th><th>Comm. Invoice</th><th>Sales Tax Inv</th><th>Due Date</th>");
        sb.AppendLine("    <th>Charges</th><th>Amount</th><th>Sales Tax Amount</th><th>Settled Amount</th><th>Balance Amount</th>");
        sb.AppendLine("    <th>Adv</th><th>Appr</th><th>Packing Slip</th>");
        sb.AppendLine("  </tr></thead><tbody>");
        if (historyInvoices.Count == 0)
        {
            sb.AppendLine("    <tr><td colspan='13' class='center muted'>No invoice history</td></tr>");
        }
        else
        {
            foreach (var inv in historyInvoices)
            {
                sb.AppendLine("    <tr>");
                sb.AppendLine($"      <td>{FmtNon1900Date(inv.InvoiceReleaseDate, "MM/dd/yyyy")}</td>");
                sb.AppendLine($"      <td>{FmtNon1900Date(inv.InvoiceDate, "MM/dd/yyyy")}</td>");
                sb.AppendLine($"      <td>{Enc(inv.CommercialInvoiceNumber)}</td>");
                sb.AppendLine($"      <td>{Enc(inv.SalesTaxInvoiceNumber)}</td>");
                sb.AppendLine($"      <td>{FmtNon1900Date(inv.DueDate, "MM/dd/yyyy")}</td>");
                sb.AppendLine($"      <td class='right'>{FmtNum(inv.charges, "#,0.0000;(#,0.0000)")}</td>");
                sb.AppendLine($"      <td class='right'>{FmtNum(inv.amount, "#,0;(#,0)")}</td>");
                sb.AppendLine($"      <td class='right'>{FmtNum(inv.StaxAmount, "#,0;(#,0)")}</td>");
                sb.AppendLine($"      <td class='right'>{FmtNum(inv.SettleAmountCur, "#,0;(#,0)")}</td>");
                sb.AppendLine($"      <td class='right'>{FmtNum(inv.Balance, "#,0;(#,0)")}</td>");
                sb.AppendLine($"      <td>{Enc(inv.Prepayment)}</td>");
                sb.AppendLine($"      <td>{Enc(inv.APPROVED)}</td>");
                sb.AppendLine($"      <td class='center'>{Enc(inv.GrNNo)}</td>");
                sb.AppendLine("    </tr>");
            }
        }
        sb.AppendLine("  </tbody></table>");

        // 5. Pending Invoice
        sb.AppendLine("<div class='section-banner'>Pending Invoice</div>");
        sb.AppendLine("<table class='grid-table data-table compact'>");
        sb.AppendLine("  <thead><tr>");
        sb.AppendLine("    <th>Priority</th><th>Inv Rcvd Vend</th><th>Sub2Fin</th><th>Invoice Date</th><th>Comm. Invoice</th>");
        sb.AppendLine("    <th>Sales Tax Inv</th><th>Due Date</th><th>Charges</th><th>Amount</th><th>Sales Tax Amount</th>");
        sb.AppendLine("    <th>Settled Amount</th><th>Balance Amount</th><th>Adv</th><th>Appr</th><th>Packing Slip</th>");
        sb.AppendLine("  </tr></thead><tbody>");
        if (pendingInvoices.Count == 0)
        {
            sb.AppendLine("    <tr><td colspan='15' class='center muted'>No pending invoices</td></tr>");
        }
        else
        {
            foreach (var p in pendingInvoices)
            {
                sb.AppendLine("    <tr>");
                sb.AppendLine($"      <td class='center'>{Enc(p.ISURGENT)}</td>");
                sb.AppendLine($"      <td class='center'>{FmtNon1900Date(p.InvRecFromVendor, "dd-MMM-yyyy")}</td>");
                sb.AppendLine($"      <td class='center'>{FmtNon1900Date(p.submitTofinance, "dd-MMM-yyyy")}</td>");
                sb.AppendLine($"      <td class='center'>{FmtNon1900Date(p.InvoiceDate, "dd-MMM-yyyy")}</td>");
                sb.AppendLine($"      <td>{Enc(p.CommercialInvoiceNumber)}</td>");
                sb.AppendLine($"      <td>{Enc(p.SalesTaxInvoiceNumber)}</td>");
                sb.AppendLine($"      <td class='center'>{FmtNon1900Date(p.DueDate, "dd-MMM-yyyy")}</td>");
                sb.AppendLine($"      <td class='right'>{FmtNum(p.charges, "#,0.0000;(#,0.0000)")}</td>");
                sb.AppendLine($"      <td class='right'>{FmtNum(p.amount, "#,0;(#,0)")}</td>");
                sb.AppendLine($"      <td class='right'>{FmtNum(p.StaxAmount, "#,0.00;(#,0.00)")}</td>");
                sb.AppendLine($"      <td class='right'>{Enc(p.Comments)}</td>");
                sb.AppendLine($"      <td class='right'>{FmtNum(p.Balance, "#,0;(#,0)")}</td>");
                sb.AppendLine($"      <td class='center'>{Enc(p.Prepayment)}</td>");
                sb.AppendLine($"      <td class='center'>{Enc(p.APPROVED)}</td>");
                sb.AppendLine($"      <td class='center'>{Enc(p.GrNNo)}</td>");
                sb.AppendLine("    </tr>");
            }
        }
        sb.AppendLine("  </tbody></table>");

        // 6. Electronic Approvals (L1-L6)
        sb.AppendLine("<div class='section-banner'>Electronic Approvals</div>");
        sb.AppendLine("<table class='grid-table approval-table'>");
        sb.AppendLine("  <tr>");
        sb.AppendLine(RenderApprovalSlot(approval.L1_STATUS, approval.L1_Name, approval.L1_Designation, approval.L1_ACTIONDATETIME));
        sb.AppendLine(RenderApprovalSlot(approval.L2_STATUS, approval.L2_Name, approval.L2_Designation, approval.L2_ACTIONDATETIME));
        sb.AppendLine(RenderApprovalSlot(approval.L3_STATUS, approval.L3_Name, approval.L3_Designation, approval.L3_ACTIONDATETIME));
        sb.AppendLine("  </tr>");
        if (!string.IsNullOrWhiteSpace(approval.L4_Name) || !string.IsNullOrWhiteSpace(approval.L5_Name) || !string.IsNullOrWhiteSpace(approval.L6_Name))
        {
            sb.AppendLine("  <tr>");
            sb.AppendLine(RenderApprovalSlot(approval.L4_STATUS, approval.L4_Name, approval.L4_Designation, approval.L4_ACTIONDATETIME));
            sb.AppendLine(RenderApprovalSlot(approval.L5_STATUS, approval.L5_Name, approval.L5_Designation, approval.L5_ACTIONDATETIME));
            sb.AppendLine(RenderApprovalSlot(approval.L6_STATUS, approval.L6_Name, approval.L6_Designation, approval.L6_ACTIONDATETIME));
            sb.AppendLine("  </tr>");
        }
        sb.AppendLine("</table>");

        return sb.ToString();
    }

    private static string RenderApprovalSlot(string? status, string? name, string? designation, DateTime? actionDt)
    {
        string dateHtml = (actionDt.HasValue && actionDt.Value.Year != 1900 && actionDt.Value != DateTime.MinValue)
            ? $"<div class='appr-date'>{Enc(actionDt.Value.ToString("dd-MMM-yyyy HH:mm"))}</div>"
            : string.Empty;

        return $"<td class='appr-cell'>" +
               $"<div class='appr-status'>{Enc(status)}</div>" +
               $"<div class='appr-name'>{Enc(name)}</div>" +
               $"<div class='appr-desig'>{Enc(designation)}</div>" +
               $"{dateHtml}</td>";
    }

    private static string WrapThreePagesHtml(string title, string page1Html, string page2Html, string page3Html)
    {
        return $$"""
        <!DOCTYPE html>
        <html lang="en">
        <head>
          <meta charset="utf-8" />
          <meta name="viewport" content="width=device-width, initial-scale=1.0" />
          <title>{{Enc(title)}}</title>
          <style>
            body { font-family: Calibri, Arial, sans-serif; font-size: 11px; color: #111; margin: 10px; background: #fff; }
            .page-break { page-break-before: always; break-before: page; margin-top: 18px; }
            .company-header { border-bottom: 1.5px solid #222; padding-bottom: 4px; margin-bottom: 8px; }
            .header-row { display: flex; align-items: center; gap: 10px; }
            .company-logo { max-height: 44px; max-width: 110px; width: auto; height: auto; object-fit: contain; }
            .company-title { font-size: 18px; font-weight: bold; }
            .doc-subtitle { font-size: 11px; color: #444; }
            .section-banner { background: #800000; color: #fff; font-weight: bold; text-align: center; padding: 3px 6px; margin-top: 8px; font-size: 11px; }
            table.grid-table { width: 100%; border-collapse: collapse; table-layout: fixed; }
            table.grid-table th, table.grid-table td { border: 1px solid #999; padding: 3px 4px; word-wrap: break-word; }
            table.info-table td.lbl { font-weight: bold; width: 13%; background: #fafafa; }
            table.data-table th { background: #f2f2f2; font-weight: bold; text-align: center; font-size: 10px; }
            table.data-table.compact th, table.data-table.compact td { font-size: 9px; padding: 2px; }
            .center { text-align: center; }
            .right { text-align: right; }
            .muted { color: #777; }
            .top-gap-sm { margin-top: 4px; }
            .comments-box { border: 1px solid #bbb; padding: 4px 6px; margin-top: 4px; font-size: 10px; }
            .appr-cell { vertical-align: top; text-align: center; padding: 6px 4px; }
            .appr-status { font-weight: bold; border-bottom: 1px dashed #333; padding-bottom: 2px; margin-bottom: 3px; }
            .appr-name { font-weight: bold; font-size: 10px; }
            .appr-desig { font-size: 9px; color: #333; }
            .appr-date { font-size: 8px; text-decoration: underline; margin-top: 2px; }
            .error-box { border: 1px solid #b00020; background: #fff5f5; color: #b00020; padding: 8px; }
          </style>
        </head>
        <body>
          <section id="page-rop">{{page1Html}}</section>
          <section id="page-po" class="page-break">{{page2Html}}</section>
          <section id="page-pr" class="page-break">{{page3Html}}</section>
        </body>
        </html>
        """;
    }

    private static string BuildEmptyHtml(string message) =>
        WrapThreePagesHtml("ROP Report", $"<div class='center muted'>{Enc(message)}</div>", "", "");

    private static string FmtNon1900Date(DateTime? dt, string format) =>
        dt.HasValue && dt.Value != DateTime.MinValue && dt.Value.Year != 1900 ? dt.Value.ToString(format) : string.Empty;

    private static string FmtNum(decimal? val, string format) =>
        val.HasValue ? val.Value.ToString(format) : string.Empty;

    private static string Enc(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);
}