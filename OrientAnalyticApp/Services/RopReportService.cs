using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using OrientAnalyticApp.Models;

namespace OrientAnalyticApp.Services;

public sealed class RopReportResult
{
    public string RopDocNo { get; init; } = string.Empty;
    public string PurchId { get; init; } = string.Empty;
    public string PurchReqId { get; init; } = string.Empty;
    public List<RopDataRow> Rows { get; init; } = new();
    public string HtmlPreview { get; init; } = string.Empty;
}

public sealed class RopReportService : IRopReportService
{
    private const string ReportEndpointBase =
        "https://ep.orient-power.com:86/approval/ApprovalWorkFlow/ROPReport";

    private readonly HttpClient _httpClient;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public RopReportService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<RopReportResult> LoadRopReportAsync(string ropDocNo, CancellationToken ct = default)
    {
        string cleanRop = (ropDocNo ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(cleanRop))
            throw new ArgumentException("ROP document number is required.", nameof(ropDocNo));

        string url = $"{ReportEndpointBase}?Pono={Uri.EscapeDataString(cleanRop)}";
        string json = await _httpClient.GetStringAsync(url, ct);

        RopReportResponse? payload = JsonSerializer.Deserialize<RopReportResponse>(json, JsonOptions);
        List<RopDataRow> ropRows = payload?.RopData ?? new List<RopDataRow>();

        if (ropRows.Count == 0)
        {
            return new RopReportResult
            {
                RopDocNo = cleanRop,
                Rows = ropRows,
                HtmlPreview = BuildEmptyHtml($"No ROP report data found for {cleanRop}.")
            };
        }

        string? logoDataUri = await TryLoadLogoDataUriAsync(ct);

        RopDataRow info = ropRows.FirstOrDefault(r =>
            string.Equals(r.SECTION?.Trim(), "ROPINFORMATION", StringComparison.OrdinalIgnoreCase))
            ?? ropRows.First();

        var grnGroups = (payload?.GrnData ?? new List<List<GrnDataRow>>())
            .Where(g => g is { Count: > 0 })
            .ToList();

        var poGroups = (payload?.PoData ?? new List<List<PoDataRow>>())
            .Where(p => p is { Count: > 0 })
            .ToList();

        var prGroups = (payload?.PrData ?? new List<List<PrDataRow>>())
            .Where(p => p is { Count: > 0 })
            .ToList();

        var allGrnRows = grnGroups.SelectMany(g => g).ToList();
        var allPoRows = poGroups.SelectMany(p => p).ToList();
        var allPrRows = prGroups.SelectMany(p => p).ToList();

        string purchId = FirstNonEmpty(
            info.PURCHID,
            ropRows.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.PURCHID))?.PURCHID,
            allGrnRows.FirstOrDefault(g => !string.IsNullOrWhiteSpace(g.PURCHID))?.PURCHID,
            allPoRows.FirstOrDefault(p => !string.IsNullOrWhiteSpace(p.PURCHID))?.PURCHID);

        string purchReqId = FirstNonEmpty(
            info.PurchReqId,
            ropRows.FirstOrDefault(r => !string.IsNullOrWhiteSpace(r.PurchReqId))?.PurchReqId,
            allGrnRows.FirstOrDefault(g => !string.IsNullOrWhiteSpace(g.purchreqid))?.purchreqid,
            allPoRows.FirstOrDefault(p => !string.IsNullOrWhiteSpace(p.purchReqId))?.purchReqId,
            allPrRows.FirstOrDefault(p => !string.IsNullOrWhiteSpace(p.PURCHREQID))?.PURCHREQID);

        var sectionsHtml = new StringBuilder();
        int pageCounter = 1;

        // 1. ROP Report Page
        string ropHtml = BuildRopPageHtml(ropRows, info, logoDataUri);
        sectionsHtml.AppendLine($"<section id='page-rop'>{ropHtml}</section>");

        // 2. GRN Report Pages (0, 1, 2, 3, or N reports)
        for (int i = 0; i < grnGroups.Count; i++)
        {
            string grnPageHtml = BuildGrnPageHtml(grnGroups[i], purchId, purchReqId, logoDataUri);
            sectionsHtml.AppendLine($"<section id='page-grn-{pageCounter++}' class='page-break'>{grnPageHtml}</section>");
        }

        // Map PO number -> PR number from ROPData / GRNData as fallback
        var poToPrMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in ropRows)
        {
            if (!string.IsNullOrWhiteSpace(r.PURCHID) && !string.IsNullOrWhiteSpace(r.PurchReqId))
                poToPrMap.TryAdd(r.PURCHID.Trim(), r.PurchReqId.Trim());
        }
        foreach (var g in allGrnRows)
        {
            if (!string.IsNullOrWhiteSpace(g.PURCHID) && !string.IsNullOrWhiteSpace(g.purchreqid))
                poToPrMap.TryAdd(g.PURCHID.Trim(), g.purchreqid.Trim());
        }

        var usedPrIndices = new HashSet<int>();

        // 3. Paired PO + PR Pages per item (Item 1: PO then PR, Item 2: PO then PR, ...)
        for (int i = 0; i < poGroups.Count; i++)
        {
            var poGroup = poGroups[i];
            var poHeader = poGroup.FirstOrDefault(x =>
                string.Equals(x.SECTION?.Trim(), "PURCHORDER", StringComparison.OrdinalIgnoreCase))
                ?? poGroup.First();

            string groupPoNo = FirstNonEmpty(poHeader.PURCHID, purchId);
            string groupPrNo = FirstNonEmpty(
                poHeader.purchReqId,
                poGroup.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x.purchReqId))?.purchReqId,
                !string.IsNullOrWhiteSpace(groupPoNo) && poToPrMap.TryGetValue(groupPoNo, out var mappedPr) ? mappedPr : string.Empty,
                purchReqId);

            string poPageHtml = BuildPoPageHtml(groupPoNo, poGroup, logoDataUri);
            sectionsHtml.AppendLine($"<section id='page-po-{pageCounter++}' class='page-break'>{poPageHtml}</section>");

            if (!string.IsNullOrWhiteSpace(groupPrNo))
            {
                for (int pIdx = 0; pIdx < prGroups.Count; pIdx++)
                {
                    if (usedPrIndices.Contains(pIdx))
                        continue;

                    var prGroup = prGroups[pIdx];
                    var prHeader = prGroup.FirstOrDefault(x =>
                        string.Equals(x.SECTION?.Trim(), "PURCHREQUISITION", StringComparison.OrdinalIgnoreCase))
                        ?? prGroup.First();

                    string candidatePrNo = FirstNonEmpty(
                        prHeader.PURCHREQID,
                        prGroup.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x.PURCHREQID))?.PURCHREQID);

                    if (string.Equals(candidatePrNo, groupPrNo, StringComparison.OrdinalIgnoreCase))
                    {
                        usedPrIndices.Add(pIdx);
                        string prPageHtml = BuildPrPageHtml(groupPrNo, prGroup, logoDataUri);
                        sectionsHtml.AppendLine($"<section id='page-pr-{pageCounter++}' class='page-break'>{prPageHtml}</section>");
                    }
                }
            }
        }

        // 4. Any remaining unmatched PR groups
        for (int pIdx = 0; pIdx < prGroups.Count; pIdx++)
        {
            if (usedPrIndices.Contains(pIdx))
                continue;

            var prGroup = prGroups[pIdx];
            var prHeader = prGroup.FirstOrDefault(x =>
                string.Equals(x.SECTION?.Trim(), "PURCHREQUISITION", StringComparison.OrdinalIgnoreCase))
                ?? prGroup.First();

            string fallbackPr = FirstNonEmpty(prHeader.PURCHREQID, purchReqId);
            string prPageHtml = BuildPrPageHtml(fallbackPr, prGroup, logoDataUri);
            sectionsHtml.AppendLine($"<section id='page-pr-{pageCounter++}' class='page-break'>{prPageHtml}</section>");
        }

        string combinedHtml = WrapReportHtml(
            title: $"ROP Consolidated Report - {FirstNonEmpty(info.ropdocno, cleanRop)}",
            bodyContentHtml: sectionsHtml.ToString());

        return new RopReportResult
        {
            RopDocNo = FirstNonEmpty(info.ropdocno, cleanRop),
            PurchId = purchId,
            PurchReqId = purchReqId,
            Rows = ropRows,
            HtmlPreview = combinedHtml
        };
    }

    // =========================================================================
    // PAGE 1: ROP REPORT
    // =========================================================================
    private static string BuildRopPageHtml(List<RopDataRow> rows, RopDataRow info, string? logoDataUri)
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

        RopDataRow approval = rows.FirstOrDefault(r =>
            string.Equals(r.SECTION?.Trim(), "WFLOWAPPROVAL", StringComparison.OrdinalIgnoreCase))
            ?? info;

        string prRowsHtml = string.Concat(receipts.Select(r =>
            $"<tr>" +
            $"<td class='c'>{Enc(r.PackingSlipId)}</td>" +
            $"<td class='c'>{FmtNon1900Date(r.deliverydate, "MM/dd/yyyy")}</td>" +
            $"<td class='c'>{Enc(r.Voucher)}</td>" +
            $"<td class='r'>{FmtSignedNum(r.GRNAmount, "#,0")}</td>" +
            $"</tr>"));

        string histRowsHtml = string.Concat(historyInvoices.Select(inv =>
            $"<tr>" +
            $"<td>{FmtNon1900Date(inv.InvoiceReleaseDate, "MM/dd/yyyy")}</td>" +
            $"<td>{FmtNon1900Date(inv.InvoiceDate, "MM/dd/yyyy")}</td>" +
            $"<td>{Enc(inv.CommercialInvoiceNumber)}</td>" +
            $"<td>{Enc(inv.SalesTaxInvoiceNumber)}</td>" +
            $"<td>{FmtNon1900Date(inv.DueDate, "MM/dd/yyyy")}</td>" +
            $"<td class='r'>{FmtSignedNum(inv.charges, "#,0.0000")}</td>" +
            $"<td class='r'>{FmtSignedNum(inv.amount, "#,0")}</td>" +
            $"<td>{FmtSignedNum(inv.StaxAmount, "#,0")}</td>" +
            $"<td class='r'>{FmtSignedNum(inv.SettleAmountCur, "#,0")}</td>" +
            $"<td class='r'>{FmtSignedNum(inv.Balance, "#,0")}</td>" +
            $"<td>{Enc(inv.Prepayment)}</td>" +
            $"<td>{Enc(inv.APPROVED)}</td>" +
            $"<td class='c'>{Enc(inv.GrNNo)}</td>" +
            $"</tr>"));

        string pendRowsHtml = string.Concat(pendingInvoices.Select(p =>
            $"<tr>" +
            $"<td class='c'>{Enc(p.ISURGENT)}</td>" +
            $"<td class='c'>{FmtNon1900Date(p.InvRecFromVendor, "dd-MMM-yyyy")}</td>" +
            $"<td class='c'>{FmtNon1900Date(p.submitTofinance, "dd-MMM-yyyy")}</td>" +
            $"<td class='c'>{FmtNon1900Date(p.InvoiceDate, "dd-MMM-yyyy")}</td>" +
            $"<td>{Enc(p.CommercialInvoiceNumber)}</td>" +
            $"<td>{Enc(p.SalesTaxInvoiceNumber)}</td>" +
            $"<td class='c'>{FmtNon1900Date(p.DueDate, "dd-MMM-yyyy")}</td>" +
            $"<td class='r'>{FmtSignedNum(p.charges, "#,0.0000")}</td>" +
            $"<td>{FmtSignedNum(p.amount, "#,0")}</td>" +
            $"<td>{FmtSignedNum(p.StaxAmount, "#,0.00")}</td>" +
            $"<td class='r'>{Enc(p.Comments)}</td>" +
            $"<td>{FmtSignedNum(p.Balance, "#,0")}</td>" +
            $"<td class='c'>{Enc(p.Prepayment)}</td>" +
            $"<td class='c'>{Enc(p.APPROVED)}</td>" +
            $"<td class='c'>{Enc(p.GrNNo)}</td>" +
            $"</tr>"));

        string l46Class = string.IsNullOrWhiteSpace(approval.L4_Name) ? " class='l46 hidden'" : " class='l46'";

        return $$"""
        <div class='rop-page'>
          {{BuildHeaderHtml(logoDataUri, rightBadgeHtml: null)}}

          <div class='rop-wrap'>
            <div class='rop-title-row'>
              <div class='rop-bar rop-t'>RELEASE OF PAYMENT</div>
              <div class='rop-bar rop-d'>Direct Delivery: <span>{{Enc(info.DirectDelivery)}}</span></div>
            </div>

            <div class='rop-bar rop-sec-bar'>ROP Information</div>
            <table class='rop-lg'>
              <colgroup>
                <col style='width:14.2%'><col style='width:19.6%'><col style='width:16%'>
                <col style='width:18.5%'><col style='width:12.3%'><col style='width:19.4%'>
              </colgroup>
              <tr>
                <td class='rop-lbl'>PO Number/Date</td>
                <td><span>{{Enc(info.PURCHID)}}</span> / <span>{{FmtNon1900Date(info.POdate, "dd-MMM-yyyy")}}</span></td>
                <td class='rop-lbl'>PO Currency:</td><td>{{Enc(info.Currency)}}</td>
                <td class='rop-lbl'>ROP No:</td><td>{{Enc(info.ropdocno)}}</td>
              </tr>
              <tr>
                <td class='rop-lbl'>Vendor A/C/Name:</td><td colspan='3'>{{Enc(info.VendorName)}}</td>
                <td class='rop-lbl'>ROP Date:</td><td>{{FmtNon1900Date(info.RopDate, "dd-MMM-yyyy")}}</td>
              </tr>
              <tr>
                <td class='rop-lbl'>SO No/Name:</td><td colspan='3'><span>{{Enc(info.SONo)}}</span> - <span>{{Enc(info.SOName)}}</span></td>
                <td class='rop-lbl'>Vendor NTN:</td><td>{{Enc(info.NTN)}}</td>
              </tr>
              <tr>
                <td class='rop-lbl'>Proj ID/Name:</td><td colspan='3'><span>{{Enc(info.PROJID)}}</span> - <span>{{Enc(info.ProjName)}}</span></td>
                <td colspan='2'><b>Pool: </b><span>{{Enc(info.PurchPoolId)}}</span></td>
              </tr>
            </table>

            <table class='rop-bk' style='margin-top:0.05in'>
              <colgroup><col style='width:22.4%'><col style='width:26.6%'><col style='width:25.5%'><col style='width:25.5%'></colgroup>
              <tr><td class='rop-lbl'>Department</td><td>{{Enc(info.Department)}}</td><td>Location</td><td>{{Enc(info.Location)}}</td></tr>
              <tr><td class='rop-lbl'>Section</td><td>{{Enc(info.SecName)}}</td><td class='rop-lbl'>Region</td><td>{{Enc(info.Region)}}</td></tr>
            </table>

            <div class='rop-bar rop-sec-bar'>Bank Information</div>
            <table class='rop-bk' style='margin-top:0.02in'>
              <colgroup><col style='width:22.4%'><col style='width:26.6%'><col style='width:25.5%'><col style='width:25.5%'></colgroup>
              <tr><td class='rop-lbl'>Bank Name:</td><td></td><td class='rop-lbl'>Swift Code:</td><td></td></tr>
              <tr><td class='rop-lbl'>Acct No:</td><td></td><td class='rop-lbl'>IBAN No:</td><td></td></tr>
            </table>

            <div class='rop-bar rop-sec-bar'>Product Receipt</div>
            <table class='rop-bk' style='margin-top:0.02in'>
              <colgroup><col style='width:22.7%'><col style='width:26.5%'><col style='width:25.3%'><col style='width:25.5%'></colgroup>
              <thead><tr><th>PackingSlipId</th><th>Date</th><th>Voucher</th><th>Amount</th></tr></thead>
              <tbody>{{prRowsHtml}}</tbody>
            </table>

            <div class='rop-bar rop-sec-bar'>Invoice History</div>
            <table class='rop-bk rop-sm' style='margin-top:0.02in'>
              <colgroup>
                <col style='width:8.6%'><col style='width:8%'><col style='width:8.2%'><col style='width:7.7%'><col style='width:7.3%'>
                <col style='width:7.2%'><col style='width:7.7%'><col style='width:8%'><col style='width:9.6%'><col style='width:10%'>
                <col style='width:4.3%'><col style='width:5.3%'><col style='width:8.1%'>
              </colgroup>
              <thead><tr>
                <th>ROP Date</th><th>Invoice Date</th><th>Comm. Invoice</th><th>Sales Tax Inv</th><th>Due Date</th>
                <th>Charges</th><th>Amount</th><th>Sales Tax Amount</th><th>Settled Amount</th><th>Balance Amont</th>
                <th>Adv</th><th>Appr</th><th>Packing Slip</th>
              </tr></thead>
              <tbody>{{histRowsHtml}}</tbody>
            </table>

            <div class='rop-bar rop-sec-bar'>Pending Invoice</div>
            <table class='rop-bk rop-sm' style='margin-top:0.02in'>
              <colgroup>
                <col style='width:5.9%'><col style='width:6.2%'><col style='width:7.7%'><col style='width:7.1%'><col style='width:7.3%'>
                <col style='width:6.8%'><col style='width:6.4%'><col style='width:6.3%'><col style='width:6.8%'><col style='width:7.1%'>
                <col style='width:8.7%'><col style='width:9%'><col style='width:3.3%'><col style='width:4.4%'><col style='width:6.8%'>
              </colgroup>
              <thead><tr>
                <th>Priority</th><th>Inv Rcvd Vend</th><th>Sub2Fin</th><th>Invoice Date</th><th>Comm. Invoice</th>
                <th>Sales Tax Inv</th><th>Due Date</th><th>Charges</th><th>Amount</th><th>Sales Tax Amount</th>
                <th>Settled Amount</th><th>Balance Amont</th><th>Adv</th><th>Appr</th><th>Packing Slip</th>
              </tr></thead>
              <tbody>{{pendRowsHtml}}</tbody>
            </table>

            <div class='rop-bar rop-sec-bar' style='font-size:10pt;height:0.21in'>Electronic Approvals</div>
            <table class='rop-appr'>
              <colgroup><col style='width:37.3%'><col style='width:31.3%'><col style='width:31.4%'></colgroup>
              <tr><td class='st'>{{Enc(approval.L1_STATUS)}}</td><td class='st'>{{Enc(approval.L2_STATUS)}}</td><td class='st'>{{Enc(approval.L3_STATUS)}}</td></tr>
              <tr><td class='nm'>{{Enc(approval.L1_Name)}}</td><td class='nm'>{{Enc(approval.L2_Name)}}</td><td class='nm'>{{Enc(approval.L3_Name)}}</td></tr>
              <tr><td class='ds'>{{Enc(approval.L1_Designation)}}</td><td class='ds'>{{Enc(approval.L2_Designation)}}</td><td class='ds'>{{Enc(approval.L3_Designation)}}</td></tr>
              <tr><td class='dt'>{{FmtApprovalDateTime(approval.L1_ACTIONDATETIME)}}</td><td class='dt'>{{FmtApprovalDateTime(approval.L2_ACTIONDATETIME)}}</td><td class='dt'>{{FmtApprovalDateTime(approval.L3_ACTIONDATETIME)}}</td></tr>
              <tr{{l46Class}}><td class='st'>{{Enc(approval.L4_STATUS)}}</td><td class='st'>{{Enc(approval.L5_STATUS)}}</td><td class='st'>{{Enc(approval.L6_STATUS)}}</td></tr>
              <tr{{l46Class}}><td class='nm'>{{Enc(approval.L4_Name)}}</td><td class='nm'>{{Enc(approval.L5_Name)}}</td><td class='nm'>{{Enc(approval.L6_Name)}}</td></tr>
              <tr{{l46Class}}><td class='ds'>{{Enc(approval.L4_Designation)}}</td><td class='ds'>{{Enc(approval.L5_Designation)}}</td><td class='ds'>{{Enc(approval.L6_Designation)}}</td></tr>
              <tr{{l46Class}}><td class='dt'>{{FmtApprovalDateTime(approval.L4_ACTIONDATETIME)}}</td><td class='dt'>{{FmtApprovalDateTime(approval.L5_ACTIONDATETIME)}}</td><td class='dt'>{{FmtApprovalDateTime(approval.L6_ACTIONDATETIME)}}</td></tr>
            </table>
          </div>
        </div>
        """;
    }

    // =========================================================================
    // GRN REPORT PAGE (PER GROUP IN GRNData)
    // =========================================================================
    private static string BuildGrnPageHtml(
        List<GrnDataRow>? grnRows,
        string fallbackPurchId,
        string fallbackPurchReqId,
        string? logoDataUri)
    {
        var rows = (grnRows ?? new List<GrnDataRow>())
            .Where(r => string.IsNullOrWhiteSpace(r.SECTION) ||
                        string.Equals(r.SECTION.Trim(), "GRNTRANSACTION", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (rows.Count == 0 && grnRows is { Count: > 0 })
            rows = grnRows;

        var first = rows.FirstOrDefault() ?? new GrnDataRow();

        string vendorDisplay = !string.IsNullOrWhiteSpace(first.VENDOR_NAME) && !string.IsNullOrWhiteSpace(first.INVOICEACCOUNT)
            ? $"{first.INVOICEACCOUNT.Trim()} - {first.VENDOR_NAME.Trim()}"
            : FirstNonEmpty(first.VENDOR_NAME, first.INVOICEACCOUNT);

        string grnNo = FirstNonEmpty(first.GRNNO, first.OES_GRNVoucher);
        string poNo = FirstNonEmpty(first.PURCHID, fallbackPurchId);
        string prNo = FirstNonEmpty(first.purchreqid, fallbackPurchReqId);

        decimal totalOrd = 0m, totalRcv = 0m, totalRem = 0m;
        var sbRows = new StringBuilder();

        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            totalOrd += r.Packing_Slip_Ordered;
            totalRcv += r.Packing_Slip_Qty;
            totalRem += r.RemQty;

            string desc = FirstNonEmpty(r.description, r.ProductName);

            sbRows.AppendLine("<tr>");
            sbRows.AppendLine($"  <td>{i + 1}</td>");
            sbRows.AppendLine($"  <td>{Enc(r.ITEMID)}</td>");
            sbRows.AppendLine($"  <td>{Enc(r.SearchName)}</td>");
            sbRows.AppendLine($"  <td>{Enc(r.Serialno)}</td>");
            sbRows.AppendLine($"  <td>{Enc(r.Batchno)}</td>");
            sbRows.AppendLine($"  <td>{Enc(desc)}</td>");
            sbRows.AppendLine($"  <td>{Enc(r.unit)}</td>");
            sbRows.AppendLine("  <td></td>");
            sbRows.AppendLine($"  <td class='r'>{Enc(r.BinLocation)}</td>");
            sbRows.AppendLine($"  <td class='r'>{FmtFixed2(r.Packing_Slip_Ordered)}</td>");
            sbRows.AppendLine($"  <td class='r'>{FmtFixed2(r.Packing_Slip_Qty)}</td>");
            sbRows.AppendLine($"  <td class='r'>{FmtSignedNum(r.RemQty, "#,0.00")}</td>");
            sbRows.AppendLine("</tr>");
        }

        if (rows.Count == 0)
            sbRows.AppendLine("<tr><td colspan='12' class='c'>No GRN items found</td></tr>");

        return $$"""
        <div class='grn-page'>
          {{BuildHeaderHtml(logoDataUri, rightBadgeHtml: null)}}

          <div class='grn-title-row'>
            <div class='grn-bar grn-title'>Product Receipt / GRN</div>
            <div class='grn-bar grn-dd'>Direct Delivery: <span>{{Enc(first.DirectDelivery)}}</span></div>
          </div>

          <div class='grn-dept-line'>
            Department : <b>{{Enc(first.Department)}}</b>
            Location: <b>{{Enc(first.Location)}}</b>
            Section : <b>{{Enc(first.SectionName)}}</b>
          </div>

          <div class='grn-section-bar'>GRN Information</div>
          <table class='grn-info'>
            <colgroup>
              <col style='width:13%'><col style='width:32%'><col style='width:15.7%'>
              <col style='width:13.7%'><col style='width:11.7%'><col style='width:13.8%'>
            </colgroup>
            <tr>
              <td class='l'>Vendor Name:</td><td>{{Enc(vendorDisplay)}}</td>
              <td class='l sep'>GRN No:</td><td>{{Enc(grnNo)}}</td>
              <td class='l sep'>GRN Date:</td><td>{{FmtNon1900Date(first.GRNDATE, "dd-MMM-yy")}}</td>
            </tr>
            <tr>
              <td class='l'>Address</td><td>{{Enc(first.PRIMARY_ADDRESS)}}</td>
              <td class='l sep'>GRN Ref No:</td><td>{{Enc(first.OES_GRNVoucher)}}</td>
              <td class='l sep'>Pool:</td><td>{{Enc(first.PURCHPOOLID)}}</td>
            </tr>
            <tr class='top'>
              <td class='l'>Vendor Ref:</td><td>{{Enc(first.VENDORREF)}}</td>
              <td class='l sep'>DC No:</td><td>{{Enc(first.DcNo)}}</td>
              <td class='l sep'>DC Date:</td><td>{{FmtNon1900Date(first.DcDate, "dd-MMM-yyyy")}}</td>
            </tr>
            <tr>
              <td class='l'>Vend Ref Date:</td><td></td>
              <td class='l sep'>PO No:</td><td>{{Enc(poNo)}}</td>
              <td class='l sep'>PO Date:</td><td>{{FmtNon1900Date(first.podate, "dd-MMM-yyyy")}}</td>
            </tr>
            <tr>
              <td class='l'>Site:</td><td>{{Enc(first.Site)}}</td>
              <td class='l sep'>SO No:</td><td>{{Enc(first.salesid)}}</td>
              <td class='l sep'>SO Date:</td><td>{{FmtNon1900Date(first.sodate, "dd-MMM-yyyy")}}</td>
            </tr>
            <tr>
              <td class='l'>Warehouse:</td><td>{{Enc(first.Warehouse)}}</td>
              <td class='l sep'>Proj ID:</td><td>{{Enc(first.PROJID)}}</td>
              <td class='l sep'>ProjType:</td><td>{{Enc(first.projtype)}}</td>
            </tr>
            <tr>
              <td class='l'>Location:</td><td>{{Enc(first.BinLocation)}}</td>
              <td class='l sep' style='border-left:1pt solid #000;border-top:none;border-bottom:none'>Customer Name:</td>
              <td colspan='3' style='border:none'>{{Enc(first.CustomerName)}}</td>
            </tr>
          </table>

          <table class='grn-pr'>
            <tr><td class='l'>P.R. No:</td><td>{{Enc(prNo)}}</td></tr>
            <tr><td class='l'>P.R. Date:</td><td></td></tr>
            <tr><td class='l'>Department:</td><td>{{Enc(first.Department)}}</td></tr>
          </table>

          <table class='grn-items'>
            <colgroup>
              <col style='width:0.29in'><col style='width:0.73in'><col style='width:0.81in'>
              <col style='width:0.67in'><col style='width:0.60in'><col style='width:1.11in'>
              <col style='width:0.44in'><col style='width:0.52in'><col style='width:0.61in'>
              <col style='width:0.60in'><col style='width:0.64in'><col style='width:0.51in'>
            </colgroup>
            <thead>
              <tr>
                <th>Sr#</th><th>ITEM ID</th><th>Search Name</th><th>Serial No</th>
                <th>Batch No</th><th>Description</th><th>Unit</th>
                <th>Item <small>M.G</small></th><th>Bin Loc</th>
                <th class='c'>Ord</th><th class='c'>Rcv</th><th class='c'>Rem</th>
              </tr>
            </thead>
            <tbody>{{sbRows}}</tbody>
            <tfoot>
              <tr>
                <td colspan='9' class='r'>Grand Total ---------&gt;</td>
                <td class='r'>{{FmtFixed2(totalOrd)}}</td>
                <td class='r'>{{FmtFixed2(totalRcv)}}</td>
                <td class='r'>{{FmtSignedNum(totalRem, "#,0.00")}}</td>
              </tr>
            </tfoot>
          </table>
        </div>
        """;
    }

    // =========================================================================
    // PO REPORT PAGE (PER GROUP IN POData)
    // =========================================================================
    private static string BuildPoPageHtml(string purchId, List<PoDataRow>? poRows, string? logoDataUri)
    {
        var rows = poRows ?? new List<PoDataRow>();

        var poLines = rows
            .Where(r => string.Equals(r.SECTION?.Trim(), "PURCHORDER", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var paymentLines = rows
            .Where(r => string.Equals(r.SECTION?.Trim(), "PAYMENTTERMS", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var workflowRow = rows.FirstOrDefault(r =>
            string.Equals(r.SECTION?.Trim(), "WFLOWAPPROVAL", StringComparison.OrdinalIgnoreCase));

        var header = poLines.FirstOrDefault() ?? rows.FirstOrDefault() ?? new PoDataRow();
        var appr = workflowRow ?? header;

        string resolvedPoNo = FirstNonEmpty(header.PURCHID, purchId);
        string purchaseType = FirstNonEmpty(header.PurchaseType, "Purchase Order");
        string poType = FirstNonEmpty(header.POType, "Local");

        var ptSb = new StringBuilder();
        for (int i = 0; i < paymentLines.Count; i++)
        {
            var pt = paymentLines[i];
            ptSb.AppendLine("<tr>");
            ptSb.AppendLine($"  <td class='c'>{i + 1}</td>");
            ptSb.AppendLine($"  <td>{Enc(pt.VendorName)}</td>");
            ptSb.AppendLine($"  <td>{Enc(pt.LineStatus)}</td>");
            ptSb.AppendLine($"  <td class='c'>{FmtNum(pt.PurchQty, "0.##")}</td>");
            ptSb.AppendLine($"  <td class='r'>{FmtSignedNum(pt.NetAmount, "#,0.00")}</td>");
            ptSb.AppendLine($"  <td class='r'>{FmtSlashDate(pt.duedate)}</td>");
            ptSb.AppendLine("</tr>");
        }

        var itSb = new StringBuilder();
        decimal sumTax = 0m, sumNet = 0m;

        for (int i = 0; i < poLines.Count; i++)
        {
            var line = poLines[i];
            decimal tax = line.LineTax;
            decimal net = line.LINEAMOUNT != 0m ? line.LINEAMOUNT : line.NetAmount;
            sumTax += tax;
            sumNet += net;

            itSb.AppendLine("<tr>");
            itSb.AppendLine($"  <td class='c'>{i + 1}</td>");
            itSb.AppendLine($"  <td>{Enc(line.ITEMID)}</td>");
            itSb.AppendLine($"  <td>{Enc(line.SearchName)}</td>");
            itSb.AppendLine($"  <td>{Enc(line.ItemName)}</td>");
            itSb.AppendLine($"  <td class='c'>{FmtSignedNum(line.PurchQty, "#,0.00")}</td>");
            itSb.AppendLine($"  <td class='c'>{Enc(line.Unit)}</td>");
            itSb.AppendLine($"  <td class='r'>{FmtSignedNum(line.PurchasePrice, "#,0.00")}</td>");
            itSb.AppendLine("  <td></td>");
            itSb.AppendLine($"  <td class='r'>{FmtSignedNum(tax, "#,0.00")}</td>");
            itSb.AppendLine($"  <td class='r'>{FmtSignedNum(net, "#,0.00")}</td>");
            itSb.AppendLine("</tr>");
        }

        if (poLines.Count == 0)
            itSb.AppendLine("<tr><td colspan='10' class='c'>No PO line items</td></tr>");

        decimal advTax = header.AdvanceIncomeTax;
        decimal totalWithGst = sumTax + sumNet + advTax;

        bool hideL46 = string.IsNullOrWhiteSpace(appr.L4_Name);
        bool hideC13 = string.IsNullOrWhiteSpace(appr.L1_approvercomments) &&
                       string.IsNullOrWhiteSpace(appr.L2_approvercomments) &&
                       string.IsNullOrWhiteSpace(appr.L3_approvercomments);
        bool hideC46 = string.IsNullOrWhiteSpace(appr.L4_approvercomments) &&
                       string.IsNullOrWhiteSpace(appr.L5_approvercomments) &&
                       string.IsNullOrWhiteSpace(appr.L6_approvercomments);

        string l46Class = hideL46 ? " class='l46 hidden'" : " class='l46'";
        string c13Class = hideC13 ? " class='c13 hidden'" : " class='c13'";
        string c46Class = hideC46 ? " class='l46 c46 hidden'" : " class='l46 c46'";

        return $$"""
        <div class='po-page'>
          {{BuildHeaderHtml(logoDataUri, rightBadgeHtml: null)}}

          <div class='po-wrap'>
            <div class='po-bar po-title'><span>{{Enc(purchaseType)}}</span> (<span>{{Enc(poType)}}</span>)</div>
            <div class='po-dept-line'>
              Department : <b>{{Enc(header.Department)}}</b>
              Location: <b>{{Enc(header.Location)}}</b>
              Section : <b>{{Enc(header.SecName)}}</b>
            </div>

            <div class='po-box'>
              <div class='po-bar po-sec'>Supplier Details</div>
              <table class='po-lg'>
                <colgroup><col style='width:17.3%'><col style='width:39%'><col style='width:18.9%'><col style='width:24.7%'></colgroup>
                <tr>
                  <td class='po-lbl'>Vendor Name:</td><td>{{Enc(header.VendorName)}}</td>
                  <td class='po-lbl'>Purchase Order No:</td><td>{{Enc(resolvedPoNo)}}</td>
                </tr>
                <tr>
                  <td class='po-lbl'>Address</td><td>{{Enc(header.PRIMARY_ADDRESS)}}</td>
                  <td class='po-lbl'>Purchase Order Date:</td><td>{{FmtSlashDate(header.CREATEDDATETIME)}}</td>
                </tr>
                <tr>
                  <td></td><td>TELEPHONE</td>
                  <td class='po-lbl'>Site / Warehouse:</td><td><span>{{Enc(header.Site)}}</span> / <span>{{Enc(header.Warehouse)}}</span></td>
                </tr>
                <tr>
                  <td class='po-lbl' style='border:none'>Telephone</td><td style='border:none'>{{Enc(header.TELEPHONE)}}</td>
                  <td class='po-lbl' style='border:none'>Vendor Reference:</td><td style='border:none'>{{Enc(header.Customer_Reference)}}</td>
                </tr>
                <tr>
                  <td class='po-lbl'>Email</td><td>{{Enc(header.Email)}}</td>
                  <td class='po-lbl'>Pool:</td><td>{{Enc(header.PurchPoolId)}}</td>
                </tr>
                <tr>
                  <td class='po-lbl'>Remarks:</td><td colspan='3'>{{Enc(header.Remarks)}}</td>
                </tr>
              </table>

              <div class='po-bar po-sec po-c' style='margin-top:0.08in;height:0.23in;line-height:0.19in'>Project &amp; SO Information</div>
              <table class='po-lg'>
                <colgroup><col style='width:15.3%'><col style='width:28.4%'><col style='width:10.9%'><col style='width:10.2%'><col style='width:12.9%'><col style='width:22.3%'></colgroup>
                <tr>
                  <td class='po-lbl'>Project Name:</td><td>{{Enc(header.ProjName)}}</td>
                  <td class='po-lbl'>Project # :</td><td>{{Enc(header.PROJID)}}</td>
                  <td class='po-lbl'>Location :</td><td>{{Enc(header.Location)}}</td>
                </tr>
                <tr>
                  <td class='po-lbl'>SO Name:</td><td>{{Enc(header.SalesName)}}</td>
                  <td class='po-lbl'>SO # :</td><td>{{Enc(header.SL_SALESID)}}</td>
                  <td class='po-lbl'>Department :</td><td>{{Enc(header.Department)}}</td>
                </tr>
                <tr>
                  <td class='po-lbl'>Service Order ID:</td><td></td>
                  <td class='po-lbl'>Service Order Date:</td><td></td>
                  <td class='po-lbl'>Section:</td><td>{{Enc(header.SecName)}}</td>
                </tr>
              </table>
            </div>

            <div class='po-bar po-sec po-c' style='margin-top:0.08in;font-size:10pt'>Payment Terms</div>
            <table class='po-bk po-pt'>
              <colgroup><col style='width:7.4%'><col style='width:36.7%'><col style='width:16.2%'><col style='width:9.1%'><col style='width:17.3%'><col style='width:13.4%'></colgroup>
              <thead><tr><th>Sr.#</th><th>Payment Description</th><th>Payment Method</th><th class='c'>Pay %</th><th class='c'>Amount</th><th class='c'>Due Date</th></tr></thead>
              <tbody>{{ptSb}}</tbody>
            </table>

            <table class='po-bk po-it' style='margin-top:0.1in'>
              <colgroup>
                <col style='width:5.1%'><col style='width:10.1%'><col style='width:12.5%'><col style='width:15.9%'><col style='width:9%'>
                <col style='width:5.6%'><col style='width:9.2%'><col style='width:9.1%'><col style='width:9.9%'><col style='width:13.7%'>
              </colgroup>
              <thead><tr>
                <th>S.no</th><th>ITEM ID</th><th>Search Name</th><th>Item Name</th><th>Quantity</th><th>Unit</th><th>Rate</th>
                <th class='c'>Discount</th><th>Line Tax</th><th class='c'>Net Amount<br>(exclude Tax)</th>
              </tr></thead>
              <tbody>{{itSb}}</tbody>
              <tfoot>
                <tr><td colspan='8' class='nb'></td><td class='val'>{{FmtSignedNum(sumTax, "#,0.00")}}</td><td class='val'>{{FmtSignedNum(sumNet, "#,0.00")}}</td></tr>
                <tr><td colspan='6' class='ft'></td><td colspan='3' class='fl'>Advance Income Tax:</td><td class='val'>{{FmtSignedNum(advTax, "#,0.00")}}</td></tr>
                <tr><td colspan='6' class='ft'></td><td colspan='3' class='fl'>Total Amount with GST:</td><td class='val'>{{FmtSignedNum(totalWithGst, "#,0.00")}}</td></tr>
              </tfoot>
            </table>

            <div class='po-bar po-sec po-c' style='margin-top:0.1in'>Electronic Approvals</div>
            <table class='po-appr'>
              <colgroup><col style='width:37.3%'><col style='width:31.2%'><col style='width:31.5%'></colgroup>
              <tr><td class='st'>{{Enc(appr.L1_STATUS)}}</td><td class='st'>{{Enc(appr.L2_STATUS)}}</td><td class='st'>{{Enc(appr.L3_STATUS)}}</td></tr>
              <tr><td class='nm'>{{Enc(appr.L1_Name)}}</td><td class='nm'>{{Enc(appr.L2_Name)}}</td><td class='nm'>{{Enc(appr.L3_Name)}}</td></tr>
              <tr><td class='ds'>{{Enc(appr.L1_Designation)}}</td><td class='ds'>{{Enc(appr.L2_Designation)}}</td><td class='ds'>{{Enc(appr.L3_Designation)}}</td></tr>
              <tr><td class='dt'>{{FmtApprovalDateTime(appr.L1_ACTIONDATETIME)}}</td><td class='dt'>{{FmtApprovalDateTime(appr.L2_ACTIONDATETIME)}}</td><td class='dt'>{{FmtApprovalDateTime(appr.L3_ACTIONDATETIME)}}</td></tr>
              <tr{{c13Class}}><td class='cm'>{{Enc(appr.L1_approvercomments)}}</td><td class='cm'>{{Enc(appr.L2_approvercomments)}}</td><td class='cm'>{{Enc(appr.L3_approvercomments)}}</td></tr>
              <tr{{l46Class}}><td class='st'>{{Enc(appr.L4_STATUS)}}</td><td class='st'>{{Enc(appr.L5_STATUS)}}</td><td class='st'>{{Enc(appr.L6_STATUS)}}</td></tr>
              <tr{{l46Class}}><td class='nm'>{{Enc(appr.L4_Name)}}</td><td class='nm'>{{Enc(appr.L5_Name)}}</td><td class='nm'>{{Enc(appr.L6_Name)}}</td></tr>
              <tr{{l46Class}}><td class='ds'>{{Enc(appr.L4_Designation)}}</td><td class='ds'>{{Enc(appr.L5_Designation)}}</td><td class='ds'>{{Enc(appr.L6_Designation)}}</td></tr>
              <tr{{l46Class}}><td class='dt'>{{FmtApprovalDateTime(appr.L4_ACTIONDATETIME)}}</td><td class='dt'>{{FmtApprovalDateTime(appr.L5_ACTIONDATETIME)}}</td><td class='dt'>{{FmtApprovalDateTime(appr.L6_ACTIONDATETIME)}}</td></tr>
              <tr{{c46Class}}><td class='cm'>{{Enc(appr.L4_approvercomments)}}</td><td class='cm'>{{Enc(appr.L5_approvercomments)}}</td><td class='cm'>{{Enc(appr.L6_approvercomments)}}</td></tr>
            </table>
          </div>
        </div>
        """;
    }

    // =========================================================================
    // PR REPORT PAGE (PER GROUP IN PRData)
    // =========================================================================
    private static string BuildPrPageHtml(string purchReqId, List<PrDataRow>? prRows, string? logoDataUri)
    {
        var rows = prRows ?? new List<PrDataRow>();

        var reqLines = rows
            .Where(r => string.Equals(r.SECTION?.Trim(), "PURCHREQUISITION", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var workflowRow = rows.FirstOrDefault(r =>
            string.Equals(r.SECTION?.Trim(), "WFLOWAPPROVAL", StringComparison.OrdinalIgnoreCase));

        var header = reqLines.FirstOrDefault() ?? rows.FirstOrDefault() ?? new PrDataRow();
        var appr = workflowRow ?? header;

        string resolvedPrNo = FirstNonEmpty(header.PURCHREQID, purchReqId);

        decimal totalNet = 0m;
        var itSb = new StringBuilder();

        for (int i = 0; i < reqLines.Count; i++)
        {
            var r = reqLines[i];
            totalNet += r.NetAmount;

            itSb.AppendLine("<tr>");
            itSb.AppendLine($"  <td class='c'>{i + 1}</td>");
            itSb.AppendLine($"  <td class='c'>{Enc(r.PriorityStatus)}</td>");
            itSb.AppendLine($"  <td>{Enc(r.ITEMID)}</td>");
            itSb.AppendLine($"  <td>{Enc(r.SearchName)}</td>");
            itSb.AppendLine($"  <td>{Enc(r.ItemName)}</td>");
            itSb.AppendLine($"  <td class='c'>{Enc(r.Fasset)}</td>");
            itSb.AppendLine($"  <td class='c'>{Enc(r.Unit)}</td>");
            itSb.AppendLine($"  <td class='c'>{FmtFixed2(r.PurchQty)}</td>");
            itSb.AppendLine($"  <td class='r'>{FmtSignedNum(r.PurchasePrice, "#,0.00")}</td>");
            itSb.AppendLine($"  <td class='r'>{FmtNon1900Date(r.POReqdate, "dd-MMM-yy")}</td>");
            itSb.AppendLine($"  <td class='r'>{FmtNon1900Date(r.REQUIREDDATE, "dd-MMM-yy")}</td>");
            itSb.AppendLine($"  <td class='r'>{FmtFixed2(r.AvailableQty)}</td>");
            itSb.AppendLine($"  <td class='r'>{FmtFixed2(r.LastPurchQty)}</td>");
            itSb.AppendLine($"  <td class='r'>{FmtSignedNum(r.LastPurchaseRate, "#,0.00")}</td>");
            itSb.AppendLine($"  <td class='r'>{FmtNon1900Date(r.LastPurchaseDate, "dd-MMM-yy")}</td>");
            itSb.AppendLine($"  <td class='r'>{FmtSignedNum(r.NetAmount, "#,0.00")}</td>");
            itSb.AppendLine("</tr>");
        }

        if (reqLines.Count == 0)
            itSb.AppendLine("<tr><td colspan='16' class='c'>No PR line items</td></tr>");

        bool hideComments = string.IsNullOrWhiteSpace(appr.L1_approvercomments) &&
                            string.IsNullOrWhiteSpace(appr.L2_approvercomments) &&
                            string.IsNullOrWhiteSpace(appr.L3_approvercomments);

        string cmRowClass = hideComments ? " class='hidden'" : string.Empty;
        string rightBadge = $"<div class='pr-local-import'>{Enc(header.LocalImport)}</div>";

        return $$"""
        <div class='pr-page'>
          {{BuildHeaderHtml(logoDataUri, rightBadge)}}

          <div class='pr-wrap'>
            <div class='pr-bar pr-title'>PURCHASE REQUISITION</div>
            <div class='pr-dept-line'>Department : <b><span>{{Enc(header.dcode)}}</span> - <span>{{Enc(header.Department)}}</span></b>Section : <b><span>{{Enc(header.scode)}}</span> - <span>{{Enc(header.SecName)}}</span></b>Location: <b><span>{{Enc(header.lcode)}}</span> - <span>{{Enc(header.Location)}}</span></b></div>

            <div class='pr-bar pr-sec'>Project &amp; SO Information</div>
            <table class='pr-bk pr-info'>
              <colgroup><col style='width:20.1%'><col style='width:19.7%'><col style='width:23.6%'><col style='width:19.6%'><col style='width:17%'></colgroup>
              <tr>
                <td class='pr-lbl'>Purchase Req No:</td><td>{{Enc(resolvedPrNo)}}</td>
                <td class='pr-lbl'>Purchase Req Date:</td><td>{{FmtNon1900Date(header.CREATEDDATETIME, "dd-MMM-yyyy")}}</td>
                <td style='font-size:7pt'><b>Procurement Nature: </b><span>{{Enc(header.procurenature)}}</span></td>
              </tr>
              <tr>
                <td class='pr-lbl'>Project ID:</td><td>{{Enc(header.PROJID)}}</td>
                <td class='pr-lbl'>Project Name:</td><td colspan='2'>{{Enc(header.ProjName)}}</td>
              </tr>
              <tr>
                <td class='pr-lbl'>SO ID:</td><td>{{Enc(header.Salesid)}}</td>
                <td class='pr-lbl'>SO Name:</td><td colspan='2'>{{Enc(header.Soname)}}</td>
              </tr>
              <tr>
                <td class='pr-lbl'>Dept Pool ID:</td><td>{{Enc(header.PURCHPOOLID)}}</td>
                <td class='pr-lbl'>Procurement Pool ID:</td><td colspan='2'>{{Enc(header.PROCUREPOOLID)}}</td>
              </tr>
              <tr>
                <td class='pr-lbl'>Sales Person:</td><td>{{Enc(header.SalesPerson)}}</td>
                <td class='pr-lbl'>Service Order ID/Name:</td><td colspan='2'><span>{{Enc(header.serviceorderid)}}</span> - <span>{{Enc(header.SvtDescription)}}</span></td>
              </tr>
              <tr>
                <td class='pr-lbl'>Project Head:</td><td>{{Enc(header.SalesHead)}}</td>
                <td class='pr-lbl'>Service Object ID/ Name:</td><td colspan='2'><span>{{Enc(header.SERVICEOBJECTID)}}</span> - <span>{{Enc(header.SObdescription)}}</span></td>
              </tr>
            </table>

            <div class='pr-bar pr-sec pr-c'>Items Detail</div>
            <table class='pr-bk pr-it'>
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
                <th class='c'>Net Amount<br><span>{{Enc(header.Currency)}}</span></th>
              </tr></thead>
              <tbody>{{itSb}}</tbody>
              <tfoot><tr>
                <td></td><td></td>
                <td colspan='12' style='text-align:right'>Total Amount&nbsp;&nbsp;&nbsp;</td>
                <td></td><td class='r' style='text-align:right'>{{FmtSignedNum(totalNet, "#,0.00")}}</td>
              </tr></tfoot>
            </table>

            <div class='pr-bar pr-sec pr-c'>Electronic Approvals</div>
            <table class='pr-appr'>
              <colgroup><col style='width:37.1%'><col style='width:31.1%'><col style='width:31.8%'></colgroup>
              <tr><td class='st'>{{Enc(appr.L1_STATUS)}}</td><td class='st'>{{Enc(appr.L2_STATUS)}}</td><td class='st'>{{Enc(appr.L3_STATUS)}}</td></tr>
              <tr><td class='nm'>{{Enc(appr.L1_Name)}}</td><td class='nm'>{{Enc(appr.L2_Name)}}</td><td class='nm'>{{Enc(appr.L3_Name)}}</td></tr>
              <tr><td class='ds'>{{Enc(appr.L1_Designation)}}</td><td class='ds'>{{Enc(appr.L2_Designation)}}</td><td class='ds'>{{Enc(appr.L3_Designation)}}</td></tr>
              <tr><td class='dt'>{{FmtApprovalDateTime(appr.L1_ACTIONDATETIME)}}</td><td class='dt'>{{FmtApprovalDateTime(appr.L2_ACTIONDATETIME)}}</td><td class='dt'>{{FmtApprovalDateTime(appr.L3_ACTIONDATETIME)}}</td></tr>
              <tr{{cmRowClass}}><td class='cm'>{{Enc(appr.L1_approvercomments)}}</td><td class='cm'>{{Enc(appr.L2_approvercomments)}}</td><td class='cm'>{{Enc(appr.L3_approvercomments)}}</td></tr>
            </table>
          </div>
        </div>
        """;
    }

    // =========================================================================
    // SHARED HEADER, LOGO & REPORT WRAPPER
    // =========================================================================
    private static string BuildHeaderHtml(string? logoDataUri, string? rightBadgeHtml)
    {
        string logoNode = !string.IsNullOrWhiteSpace(logoDataUri)
            ? $"<img src='{logoDataUri}' alt='OES Logo' style='width:0.5in;height:0.5in;object-fit:contain;flex:none;' />"
            : "<div class='logo-ph'>LOGO</div>";

        string badge = rightBadgeHtml ?? string.Empty;

        return $"""
        <div class='page-header'>
          <div class='brand'>
            {logoNode}
            <div class='company'>Orient Energy Systems (Private) Limited</div>
          </div>
          {badge}
        </div>
        """;
    }

    private static string WrapReportHtml(string title, string bodyContentHtml)
    {
        return $$"""
        <!DOCTYPE html>
        <html lang="en">
        <head>
          <meta charset="utf-8" />
          <meta name="viewport" content="width=device-width, initial-scale=1" />
          <title>{{Enc(title)}}</title>
          <style>
            @page { size: A4 portrait; margin: 0.25in; }
            *, *::before, *::after { box-sizing: border-box; }
            body { margin: 0; background: #e5e5e5; font-family: Arial, Helvetica, sans-serif; font-size: 8pt; color: #000; }
            .page-break { page-break-before: always; break-before: page; }
            @media print {
              body { background: #fff; }
              .rop-page, .grn-page, .po-page, .pr-page { margin: 0 !important; padding: 0 !important; width: auto !important; min-height: 0 !important; }
            }

            .page-header { display: flex; align-items: center; justify-content: space-between; height: 0.54in; width: 7.39in; margin: 0 auto; }
            .brand { display: flex; align-items: center; }
            .logo-ph { width: 0.5in; height: 0.5in; border: 1px dashed #999; color: #999; font-size: 6pt; display: flex; align-items: center; justify-content: center; flex: none; }
            .company { font-family: Calibri, Arial, sans-serif; font-size: 16pt; font-weight: bold; margin-left: 4px; }
            .hidden { display: none; }

            /* ROP */
            .rop-page { width: 8.27in; min-height: 11.69in; margin: 0.2in auto; background: #fff; padding: 0.25in 0.15in; }
            .rop-wrap { width: 7.39in; margin: 0 auto; }
            .rop-title-row { display: flex; gap: 0.08in; margin-top: 0.04in; }
            .rop-bar { background: maroon; color: #fff; font-weight: bold; text-align: center; }
            .rop-title-row .rop-bar { height: 0.22in; line-height: 0.22in; }
            .rop-title-row .rop-t { flex: 6.06; font-size: 10pt; }
            .rop-title-row .rop-d { flex: 1.25; font-size: 8pt; }
            .rop-sec-bar { font-size: 8pt; padding: 2pt; height: 0.19in; margin-top: 0.08in; }
            .rop-page table { border-collapse: collapse; width: 100%; table-layout: fixed; }
            .rop-page td, .rop-page th { padding: 2pt; vertical-align: top; overflow-wrap: anywhere; }
            .rop-lg { border: 1pt solid #000; }
            .rop-lg td { border: 1px solid #d3d3d3; height: 0.2in; }
            .rop-lbl { font-weight: bold; }
            .rop-bk { border: 0.75pt solid #000; }
            .rop-bk td, .rop-bk th { border: 0.75pt solid #000; }
            .rop-bk th { font-weight: bold; text-align: center; font-size: 8pt; }
            .rop-bk.rop-sm th { font-size: 7pt; }
            .rop-bk td { font-size: 7pt; }
            .rop-bk tbody tr { page-break-inside: avoid; }
            .rop-page .r { text-align: right; }
            .rop-page .c { text-align: center; }
            .rop-appr { border: 1pt solid #000; border-bottom: 1pt dashed #000; }
            .rop-appr td { text-align: center; padding: 2pt; }
            .rop-appr .st { font-size: 9pt; font-weight: bold; border-bottom: 1pt dashed #000; }
            .rop-appr .nm { font-size: 8pt; font-weight: bold; }
            .rop-appr .ds { font-size: 7pt; }
            .rop-appr .dt { font-size: 6pt; text-decoration: underline; }

            /* GRN */
            .grn-page { width: 8.27in; min-height: 11.69in; margin: 0.2in auto; background: #fff; padding: 0.25in; position: relative; }
            .grn-title-row { display: flex; gap: 0.04in; margin-top: 0.05in; }
            .grn-bar { background: maroon; color: #fff; font-weight: bold; text-align: center; height: 0.22in; line-height: 0.22in; }
            .grn-bar.grn-title { flex: 6.1; font-size: 10pt; }
            .grn-bar.grn-dd { flex: 1.45; font-size: 8pt; }
            .grn-dept-line { text-align: center; margin: 0.08in 0 0.06in; font-size: 8pt; }
            .grn-dept-line b { margin-right: 10px; }
            .grn-section-bar { background: maroon; color: #fff; font-weight: bold; font-size: 8pt; text-align: center; padding: 2pt; width: 100%; }
            .grn-page table { border-collapse: collapse; }
            .grn-page td, .grn-page th { padding: 2pt; vertical-align: top; }
            .grn-info { width: 100%; table-layout: fixed; border: 1pt solid #000; margin-top: 0.02in; }
            .grn-info td { border: 1px solid #d3d3d3; height: 0.2in; overflow-wrap: anywhere; }
            .grn-info td.l { font-weight: bold; }
            .grn-info td.sep { border-left: 1pt solid #000; }
            .grn-info tr.top td { border-top: 1pt solid #000; }
            .grn-pr { width: 3.815in; margin-top: 0.12in; table-layout: fixed; border: 0.75pt solid #000; }
            .grn-pr td { border: 0.75pt solid #000; height: 0.17in; }
            .grn-pr td.l { font-weight: bold; width: 0.79in; }
            .grn-items { width: 100%; table-layout: fixed; margin-top: 0.12in; border: 0.75pt solid #000; }
            .grn-items th, .grn-items td { border: 0.75pt solid #000; font-size: 7pt; }
            .grn-items th { font-size: 8pt; font-weight: bold; text-align: left; height: 0.25in; }
            .grn-items th.c { text-align: center; }
            .grn-items th small { font-size: 6pt; }
            .grn-items td { height: 0.25in; overflow-wrap: anywhere; }
            .grn-items td.r { text-align: right; }
            .grn-items td.c { text-align: center; }
            .grn-items tfoot td { font-weight: bold; }
            .grn-items thead { display: table-header-group; }
            .grn-items tr { page-break-inside: avoid; }

            /* PO */
            .po-page { width: 8.27in; min-height: 11.69in; margin: 0.2in auto; background: #fff; padding: 0.25in; }
            .po-wrap { width: 7.63in; margin: 0 auto; }
            .po-bar { background: maroon; color: #fff; font-weight: bold; text-align: center; padding: 2pt; }
            .po-title { height: 0.2in; line-height: 0.2in; padding: 0; font-size: 10pt; margin-top: 0.06in; }
            .po-dept-line { text-align: center; margin: 0.04in 0 0.06in; font-size: 10pt; }
            .po-dept-line b { margin-right: 10px; }
            .po-box { border: 0.75pt solid #000; margin-top: 0.04in; }
            .po-sec { height: 0.21in; line-height: 0.17in; font-size: 9pt; text-align: left; }
            .po-sec.po-c { text-align: center; font-size: 10pt; }
            .po-page table { border-collapse: collapse; width: 100%; table-layout: fixed; }
            .po-page td, .po-page th { padding: 2pt; vertical-align: top; overflow-wrap: anywhere; }
            .po-lg { border: 1pt solid #000; }
            .po-lg td { border: 1px solid #d3d3d3; height: 0.2in; }
            .po-lbl { font-weight: bold; }
            .po-bk { border: 0.75pt solid #000; }
            .po-bk th, .po-bk td { border: 0.75pt solid #000; }
            .po-bk th { font-weight: bold; text-align: left; height: 0.25in; }
            .po-bk.po-pt th, .po-bk.po-pt td { font-size: 8pt; }
            .po-bk.po-it th { font-size: 7pt; }
            .po-bk.po-it td { font-size: 6pt; }
            .po-bk tbody tr { page-break-inside: avoid; }
            .po-page .c { text-align: center; }
            .po-page .r { text-align: right; }
            .po-bk td.nb { border: none; border-top: 0.75pt solid #000; }
            .po-bk td.ft { border: none; }
            .po-bk td.val { border: 0.75pt solid #000; font-weight: bold; text-align: right; vertical-align: middle; }
            .po-bk td.fl { border: none; font-weight: bold; text-align: right; vertical-align: middle; }
            .po-appr { border: 0.75pt solid #000; }
            .po-appr td { text-align: center; padding: 2pt; }
            .po-appr .st { font-size: 9pt; font-weight: bold; border-bottom: 1pt dashed #000; }
            .po-appr .nm { font-size: 8pt; font-weight: bold; }
            .po-appr .ds { font-size: 7pt; }
            .po-appr .dt { font-size: 6pt; text-decoration: underline; }
            .po-appr .cm { font-size: 6pt; color: red; }

            /* PR */
            .pr-page { width: 8.27in; min-height: 11.69in; margin: 0.2in auto; background: #fff; padding: 0.25in; }
            .pr-local-import { font-size: 8pt; font-weight: bold; text-align: right; align-self: flex-end; padding: 2pt; }
            .pr-wrap { width: 7.63in; margin: 0 auto; }
            .pr-bar { background: maroon; color: #fff; font-weight: bold; padding: 2pt; }
            .pr-bar.pr-title { text-align: center; font-size: 10pt; height: 0.21in; line-height: 0.17in; margin-top: 0.05in; }
            .pr-bar.pr-sec { font-size: 9pt; height: 0.21in; line-height: 0.17in; margin-top: 0.06in; }
            .pr-bar.pr-sec.pr-c { text-align: center; }
            .pr-dept-line { text-align: center; font-size: 9pt; margin: 0.06in 0 0.04in; white-space: pre-wrap; }
            .pr-dept-line b { margin-right: 18px; }
            .pr-page table { border-collapse: collapse; width: 100%; table-layout: fixed; }
            .pr-page td, .pr-page th { padding: 2pt; vertical-align: top; overflow-wrap: anywhere; }
            .pr-bk { border: 0.75pt solid #000; }
            .pr-bk td, .pr-bk th { border: 0.75pt solid #000; }
            .pr-lbl { font-weight: bold; }
            .pr-info td { font-size: 8pt; height: 0.19in; }
            .pr-it th { font-size: 6pt; font-weight: bold; text-align: left; vertical-align: middle; height: 0.45in; }
            .pr-it td { font-size: 5pt; height: 0.25in; }
            .pr-it th.c, .pr-it td.c { text-align: center; }
            .pr-it td.r { text-align: right; }
            .pr-it thead { display: table-header-group; }
            .pr-it tbody tr { page-break-inside: avoid; }
            .pr-it tfoot td { font-size: 7pt; font-weight: bold; height: 0.25in; }
            .pr-appr { border: 0.75pt solid #000; }
            .pr-appr td { text-align: center; padding: 2pt; }
            .pr-appr .st { font-size: 9pt; font-weight: bold; border-bottom: 1pt dashed #000; }
            .pr-appr .nm { font-size: 8pt; font-weight: bold; }
            .pr-appr .ds { font-size: 7pt; }
            .pr-appr .dt { font-size: 6pt; text-decoration: underline; }
            .pr-appr .cm { font-size: 6pt; color: red; }
          </style>
        </head>
        <body>
          {{bodyContentHtml}}
        </body>
        </html>
        """;
    }

    private static string BuildEmptyHtml(string message) =>
        WrapReportHtml("ROP Report", $"<div class='rop-page'><div style='text-align:center;color:#777;padding:20px;'>{Enc(message)}</div></div>");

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
                    string mime = GetMimeTypeFromFileName(fileName);
                    return $"data:{mime};base64,{Convert.ToBase64String(bytes)}";
                }
            }
            catch
            {
                // Try next candidate
            }
        }

        foreach (string fileName in imageFileNames)
        {
            string[] assetPaths =
            {
                $"Images/{fileName}",
                $"Resources/Images/{fileName}",
                fileName
            };

            foreach (string assetPath in assetPaths)
            {
                try
                {
                    using Stream stream = await FileSystem.OpenAppPackageFileAsync(assetPath);
                    using var ms = new MemoryStream();
                    await stream.CopyToAsync(ms, ct);
                    byte[] bytes = ms.ToArray();
                    if (bytes.Length > 0)
                    {
                        string mime = GetMimeTypeFromFileName(fileName);
                        return $"data:{mime};base64,{Convert.ToBase64String(bytes)}";
                    }
                }
                catch
                {
                    // Try next asset path
                }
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
                {
                    return $"data:image/png;base64,{Convert.ToBase64String(bytes)}";
                }
            }
            catch
            {
                // Try next drawable name
            }
        }
#endif

        return null;
    }

    private static string GetMimeTypeFromFileName(string fileName)
    {
        string ext = Path.GetExtension(fileName).ToLowerInvariant();
        return ext is ".jpg" or ".jpeg" ? "image/jpeg" : "image/png";
    }

    private static string FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim() ?? string.Empty;

    private static string FmtNon1900Date(DateTime? dt, string format) =>
        dt.HasValue && dt.Value != DateTime.MinValue && dt.Value.Year > 1900
            ? dt.Value.ToString(format, CultureInfo.InvariantCulture)
            : string.Empty;

    private static string FmtSlashDate(DateTime? dt) =>
        dt.HasValue && dt.Value != DateTime.MinValue && dt.Value.Year > 1900
            ? $"{dt.Value.Day:00}/{dt.Value.Month:00}/{dt.Value.Year}"
            : string.Empty;

    private static string FmtApprovalDateTime(DateTime? dt) =>
        dt.HasValue && dt.Value != DateTime.MinValue && dt.Value.Year > 1900
            ? $"{dt.Value:dd-MMM-yyyy} {dt.Value:HH:mm}"
            : string.Empty;

    private static string FmtFixed2(decimal val) =>
        val < 0
            ? $"({Math.Abs(val).ToString("0.00", CultureInfo.InvariantCulture)})"
            : val.ToString("0.00", CultureInfo.InvariantCulture);

    private static string FmtSignedNum(decimal val, string format)
    {
        decimal absVal = Math.Abs(val);
        string formatted = absVal.ToString(format, CultureInfo.InvariantCulture);
        return val < 0 ? $"({formatted})" : formatted;
    }

    private static string FmtNum(decimal val, string format) =>
        val.ToString(format, CultureInfo.InvariantCulture);

    private static string Enc(string? s) => WebUtility.HtmlEncode(s ?? string.Empty);
}