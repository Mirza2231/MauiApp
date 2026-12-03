using System.Text.Json.Serialization;

namespace OrientAnalyticApp.Models;

public sealed class RopReportApiResponse
{
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }

    [JsonPropertyName("ROPData")]
    public List<RopReportRow> RopData { get; set; } = new();

    [JsonPropertyName("POData")]
    public List<PoReportRow> PoData { get; set; } = new();

    [JsonPropertyName("GRNData")]
    public List<object> GrnData { get; set; } = new();

    [JsonPropertyName("PRData")]
    public List<PrReportRow> PrData { get; set; } = new();
}

public sealed class RopReportRow
{
    public string? SECTION { get; set; }
    public string? ropdocno { get; set; }
    public DateTime? RopDate { get; set; }
    public string? PURCHID { get; set; }
    public DateTime? POdate { get; set; }
    public string? PurchReqId { get; set; }
    public string? VendorName { get; set; }
    public string? PRIMARY_ADDRESS { get; set; }
    public string? NTN { get; set; }
    public string? STRN { get; set; }
    public string? TELEPHONE { get; set; }
    public string? Email { get; set; }
    public string? DirectDelivery { get; set; }
    public DateTime? ReleasPaymentdate { get; set; }
    public string? Comments { get; set; }
    public string? Region { get; set; }
    public string? Department { get; set; }
    public string? Location { get; set; }
    public string? SecName { get; set; }
    public string? DELIVERYNAME { get; set; }
    public string? PurchPoolId { get; set; }
    public string? VENDGROUP { get; set; }
    public string? Currency { get; set; }
    public DateTime? submitTofinance { get; set; }
    public string? Inoicetype { get; set; }
    public DateTime? InvRecFromVendor { get; set; }
    public string? ISURGENT { get; set; }
    public string? SONo { get; set; }
    public DateTime? Sodate { get; set; }
    public string? SOName { get; set; }
    public string? Customer_Reference { get; set; }
    public string? PROJID { get; set; }
    public string? ProjName { get; set; }

    // PRODUCTRECEIPT
    public string? PackingSlipId { get; set; }
    public DateTime? deliverydate { get; set; }
    public string? Voucher { get; set; }
    public decimal? GRNAmount { get; set; }

    // HISTORYINVOICES & PENDINGINVOICES
    public DateTime? InvoiceReleaseDate { get; set; }
    public DateTime? InvoiceDate { get; set; }
    public string? CommercialInvoiceNumber { get; set; }
    public string? SalesTaxInvoiceNumber { get; set; }
    public DateTime? DueDate { get; set; }
    public decimal? charges { get; set; }
    public decimal? amount { get; set; }
    public decimal? StaxAmount { get; set; }
    public decimal? SettleAmountCur { get; set; }
    public decimal? Balance { get; set; }
    public string? Prepayment { get; set; }
    public string? APPROVED { get; set; }
    public string? GrNNo { get; set; }

    // WFLOWAPPROVAL (L1 - L6)
    public int? Requestid { get; set; }
    public string? L1_STATUS { get; set; }
    public string? L1_EmployeeId { get; set; }
    public string? L1_Name { get; set; }
    public string? L1_Designation { get; set; }
    public DateTime? L1_ACTIONDATETIME { get; set; }

    public string? L2_STATUS { get; set; }
    public string? L2_EmployeeId { get; set; }
    public string? L2_Name { get; set; }
    public string? L2_Designation { get; set; }
    public DateTime? L2_ACTIONDATETIME { get; set; }

    public string? L3_STATUS { get; set; }
    public string? L3_EmployeeId { get; set; }
    public string? L3_Name { get; set; }
    public string? L3_Designation { get; set; }
    public DateTime? L3_ACTIONDATETIME { get; set; }

    public string? L4_STATUS { get; set; }
    public string? L4_EmployeeId { get; set; }
    public string? L4_Name { get; set; }
    public string? L4_Designation { get; set; }
    public DateTime? L4_ACTIONDATETIME { get; set; }

    public string? L5_STATUS { get; set; }
    public string? L5_EmployeeId { get; set; }
    public string? L5_Name { get; set; }
    public string? L5_Designation { get; set; }
    public DateTime? L5_ACTIONDATETIME { get; set; }

    public string? L6_STATUS { get; set; }
    public string? L6_EmployeeId { get; set; }
    public string? L6_Name { get; set; }
    public string? L6_Designation { get; set; }
    public DateTime? L6_ACTIONDATETIME { get; set; }

    public int? POLocalImport { get; set; }
}