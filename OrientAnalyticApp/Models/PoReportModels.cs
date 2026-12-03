using System.Text.Json.Serialization;

namespace OrientAnalyticApp.Models;

public sealed class PoReportResponse
{
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [JsonPropertyName("count")]
    public int Count { get; set; }

    [JsonPropertyName("data")]
    public List<PoReportRow> Data { get; set; } = new();

    [JsonPropertyName("PRDATA")]
    public List<PrReportRow> PrData { get; set; } = new();
}

public sealed class PoReportRow
{
    [JsonPropertyName("SECTION")]
    public string? Section { get; set; }

    [JsonPropertyName("PURCHID")]
    public string? PurchId { get; set; }

    [JsonPropertyName("CREATEDDATETIME")]
    public DateTime? CreatedDateTime { get; set; }

    [JsonPropertyName("purchReqId")]
    public string? PurchReqId { get; set; }

    [JsonPropertyName("VendorName")]
    public string? VendorName { get; set; }

    [JsonPropertyName("duedate")]
    public DateTime? DueDate { get; set; }

    [JsonPropertyName("PRIMARY_ADDRESS")]
    public string? PrimaryAddress { get; set; }

    [JsonPropertyName("TELEPHONE")]
    public string? Telephone { get; set; }

    [JsonPropertyName("Email")]
    public string? Email { get; set; }

    [JsonPropertyName("PurchaseType")]
    public string? PurchaseType { get; set; }

    [JsonPropertyName("Status")]
    public string? Status { get; set; }

    [JsonPropertyName("POType")]
    public string? PoType { get; set; }

    [JsonPropertyName("LineStatus")]
    public string? LineStatus { get; set; }

    [JsonPropertyName("DocumentStatus")]
    public string? DocumentStatus { get; set; }

    [JsonPropertyName("Remarks")]
    public string? Remarks { get; set; }

    [JsonPropertyName("Region")]
    public string? Region { get; set; }

    [JsonPropertyName("Department")]
    public string? Department { get; set; }

    [JsonPropertyName("Location")]
    public string? Location { get; set; }

    [JsonPropertyName("SecName")]
    public string? SecName { get; set; }

    [JsonPropertyName("Legacy_PO_No")]
    public string? LegacyPoNo { get; set; }

    [JsonPropertyName("DELIVERYNAME")]
    public string? DeliveryName { get; set; }

    [JsonPropertyName("ITEMBUYERGROUPID")]
    public string? ItemBuyerGroupId { get; set; }

    [JsonPropertyName("PurchPoolId")]
    public string? PurchPoolId { get; set; }

    [JsonPropertyName("VENDGROUP")]
    public string? VendGroup { get; set; }

    [JsonPropertyName("SalesTaxGroup")]
    public string? SalesTaxGroup { get; set; }

    [JsonPropertyName("Currency")]
    public string? Currency { get; set; }

    [JsonPropertyName("ITEMGROUPID")]
    public string? ItemGroupId { get; set; }

    [JsonPropertyName("ItemPrincipal")]
    public string? ItemPrincipal { get; set; }

    [JsonPropertyName("ItemSubPrincipal")]
    public string? ItemSubPrincipal { get; set; }

    [JsonPropertyName("ITEMID")]
    public string? ItemId { get; set; }

    [JsonPropertyName("SearchName")]
    public string? SearchName { get; set; }

    [JsonPropertyName("ItemName")]
    public string? ItemName { get; set; }

    [JsonPropertyName("PartType")]
    public string? PartType { get; set; }

    [JsonPropertyName("PartSubType")]
    public string? PartSubType { get; set; }

    [JsonPropertyName("PurchQty")]
    public decimal? PurchQty { get; set; }

    [JsonPropertyName("PurchasePrice")]
    public decimal? PurchasePrice { get; set; }

    [JsonPropertyName("NetAmount")]
    public decimal? NetAmount { get; set; }

    [JsonPropertyName("Unit")]
    public string? Unit { get; set; }

    [JsonPropertyName("Site")]
    public string? Site { get; set; }

    [JsonPropertyName("Warehouse")]
    public string? Warehouse { get; set; }

    [JsonPropertyName("WhLocation")]
    public string? WhLocation { get; set; }

    [JsonPropertyName("LINEAMOUNT")]
    public decimal? LineAmount { get; set; }

    [JsonPropertyName("POAmount")]
    public decimal? PoAmount { get; set; }

    [JsonPropertyName("LineTax")]
    public decimal? LineTax { get; set; }

    [JsonPropertyName("FreightCharges")]
    public decimal? FreightCharges { get; set; }

    [JsonPropertyName("ReceivedQty")]
    public decimal? ReceivedQty { get; set; }

    [JsonPropertyName("RemainingQty")]
    public decimal? RemainingQty { get; set; }

    [JsonPropertyName("SalesName")]
    public string? SalesName { get; set; }

    [JsonPropertyName("Customer_Reference")]
    public string? CustomerReference { get; set; }

    [JsonPropertyName("PROJID")]
    public string? ProjId { get; set; }

    [JsonPropertyName("ProjName")]
    public string? ProjName { get; set; }

    [JsonPropertyName("ReferenceNo")]
    public string? ReferenceNo { get; set; }

    [JsonPropertyName("Requestid")]
    public int? RequestId { get; set; }

    [JsonPropertyName("L1_STATUS")]
    public string? L1Status { get; set; }

    [JsonPropertyName("L1_EmployeeId")]
    public string? L1EmployeeId { get; set; }

    [JsonPropertyName("L1_Name")]
    public string? L1Name { get; set; }

    [JsonPropertyName("L1_Designation")]
    public string? L1Designation { get; set; }

    [JsonPropertyName("L1_ACTIONDATETIME")]
    public DateTime? L1ActionDateTime { get; set; }

    [JsonPropertyName("L1_approvercomments")]
    public string? L1ApproverComments { get; set; }

    [JsonPropertyName("L2_STATUS")]
    public string? L2Status { get; set; }

    [JsonPropertyName("L2_EmployeeId")]
    public string? L2EmployeeId { get; set; }

    [JsonPropertyName("L2_Name")]
    public string? L2Name { get; set; }

    [JsonPropertyName("L2_Designation")]
    public string? L2Designation { get; set; }

    [JsonPropertyName("L2_ACTIONDATETIME")]
    public DateTime? L2ActionDateTime { get; set; }

    [JsonPropertyName("L2_approvercomments")]
    public string? L2ApproverComments { get; set; }

    [JsonPropertyName("L3_STATUS")]
    public string? L3Status { get; set; }

    [JsonPropertyName("L3_EmployeeId")]
    public string? L3EmployeeId { get; set; }

    [JsonPropertyName("L3_Name")]
    public string? L3Name { get; set; }

    [JsonPropertyName("L3_Designation")]
    public string? L3Designation { get; set; }

    [JsonPropertyName("L3_ACTIONDATETIME")]
    public DateTime? L3ActionDateTime { get; set; }

    [JsonPropertyName("L3_approvercomments")]
    public string? L3ApproverComments { get; set; }

    [JsonPropertyName("L4_STATUS")]
    public string? L4Status { get; set; }

    [JsonPropertyName("L4_EmployeeId")]
    public string? L4EmployeeId { get; set; }

    [JsonPropertyName("L4_Name")]
    public string? L4Name { get; set; }

    [JsonPropertyName("L4_Designation")]
    public string? L4Designation { get; set; }

    [JsonPropertyName("L4_ACTIONDATETIME")]
    public DateTime? L4ActionDateTime { get; set; }

    [JsonPropertyName("L4_approvercomments")]
    public string? L4ApproverComments { get; set; }

    [JsonPropertyName("L5_STATUS")]
    public string? L5Status { get; set; }

    [JsonPropertyName("L5_EmployeeId")]
    public string? L5EmployeeId { get; set; }

    [JsonPropertyName("L5_Name")]
    public string? L5Name { get; set; }

    [JsonPropertyName("L5_Designation")]
    public string? L5Designation { get; set; }

    [JsonPropertyName("L5_ACTIONDATETIME")]
    public DateTime? L5ActionDateTime { get; set; }

    [JsonPropertyName("L5_approvercomments")]
    public string? L5ApproverComments { get; set; }

    [JsonPropertyName("L6_STATUS")]
    public string? L6Status { get; set; }

    [JsonPropertyName("L6_EmployeeId")]
    public string? L6EmployeeId { get; set; }

    [JsonPropertyName("L6_Name")]
    public string? L6Name { get; set; }

    [JsonPropertyName("L6_Designation")]
    public string? L6Designation { get; set; }

    [JsonPropertyName("L6_ACTIONDATETIME")]
    public DateTime? L6ActionDateTime { get; set; }

    [JsonPropertyName("L6_approvercomments")]
    public string? L6ApproverComments { get; set; }

    [JsonPropertyName("TermsOfPayment")]
    public string? TermsOfPayment { get; set; }

    [JsonPropertyName("PaymentMethod")]
    public string? PaymentMethod { get; set; }

    [JsonPropertyName("DeliveryMode")]
    public string? DeliveryMode { get; set; }

    [JsonPropertyName("AdvanceIncomeTax")]
    public decimal? AdvanceIncomeTax { get; set; }

    [JsonPropertyName("IncoTerm")]
    public string? IncoTerm { get; set; }

    [JsonPropertyName("SL_SALESID")]
    public string? SlSalesId { get; set; }

    [JsonPropertyName("hscode")]
    public string? HsCode { get; set; }
}