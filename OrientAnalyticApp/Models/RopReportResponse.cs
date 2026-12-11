using System.Text.Json.Serialization;

namespace OrientAnalyticApp.Models;

public class RopReportResponse

{
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;

    [JsonPropertyName("ROPData")]
    public List<RopDataRow> RopData { get; set; } = new();

    [JsonPropertyName("POData")]
    public List<List<PoDataRow>> PoData { get; set; } = new();

    [JsonPropertyName("GRNData")]
    public List<List<GrnDataRow>> GrnData { get; set; } = new();

    [JsonPropertyName("PRData")]
    public List<List<PrDataRow>> PrData { get; set; } = new();
}

public class RopDataRow
{
    public string SECTION { get; set; } = string.Empty;
    public string ropdocno { get; set; } = string.Empty;
    public DateTime? RopDate { get; set; }
    public string PURCHID { get; set; } = string.Empty;
    public DateTime? POdate { get; set; }
    public string PurchReqId { get; set; } = string.Empty;
    public string VendorName { get; set; } = string.Empty;
    public string PRIMARY_ADDRESS { get; set; } = string.Empty;
    public string NTN { get; set; } = string.Empty;
    public string STRN { get; set; } = string.Empty;
    public string TELEPHONE { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string DirectDelivery { get; set; } = string.Empty;
    public DateTime? ReleasPaymentdate { get; set; }
    public string Comments { get; set; } = string.Empty;
    public string Region { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public string SecName { get; set; } = string.Empty;
    public string DELIVERYNAME { get; set; } = string.Empty;
    public string PurchPoolId { get; set; } = string.Empty;
    public string VENDGROUP { get; set; } = string.Empty;
    public string Currency { get; set; } = string.Empty;
    public DateTime? submitTofinance { get; set; }
    public string Inoicetype { get; set; } = string.Empty;
    public DateTime? InvRecFromVendor { get; set; }
    public string ISURGENT { get; set; } = string.Empty;
    public string SONo { get; set; } = string.Empty;
    public DateTime? Sodate { get; set; }
    public string SOName { get; set; } = string.Empty;
    public string Customer_Reference { get; set; } = string.Empty;
    public string PROJID { get; set; } = string.Empty;
    public string ProjName { get; set; } = string.Empty;
    public string PackingSlipId { get; set; } = string.Empty;
    public DateTime? deliverydate { get; set; }
    public string Voucher { get; set; } = string.Empty;
    public decimal GRNAmount { get; set; }
    public DateTime? InvoiceReleaseDate { get; set; }
    public DateTime? InvoiceDate { get; set; }
    public string CommercialInvoiceNumber { get; set; } = string.Empty;
    public string SalesTaxInvoiceNumber { get; set; } = string.Empty;
    public DateTime? DueDate { get; set; }
    public decimal charges { get; set; }
    public decimal amount { get; set; }
    public decimal StaxAmount { get; set; }
    public decimal SettleAmountCur { get; set; }
    public decimal Balance { get; set; }
    public string Prepayment { get; set; } = string.Empty;
    public string APPROVED { get; set; } = string.Empty;
    public string GrNNo { get; set; } = string.Empty;
    public int Requestid { get; set; }
    public string? L0_CreatedBy { get; set; }
    public DateTime? L0_CreatedDateTime { get; set; }

    public string L1_STATUS { get; set; } = string.Empty;
    public string L1_EmployeeId { get; set; } = string.Empty;
    public string L1_Name { get; set; } = string.Empty;
    public string L1_Designation { get; set; } = string.Empty;
    public DateTime? L1_ACTIONDATETIME { get; set; }

    public string L2_STATUS { get; set; } = string.Empty;
    public string L2_EmployeeId { get; set; } = string.Empty;
    public string L2_Name { get; set; } = string.Empty;
    public string L2_Designation { get; set; } = string.Empty;
    public DateTime? L2_ACTIONDATETIME { get; set; }

    public string L3_STATUS { get; set; } = string.Empty;
    public string L3_EmployeeId { get; set; } = string.Empty;
    public string L3_Name { get; set; } = string.Empty;
    public string L3_Designation { get; set; } = string.Empty;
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

    public int POLocalImport { get; set; }
}

public class PoDataRow
{
    public string SECTION { get; set; } = string.Empty;
    public string PURCHID { get; set; } = string.Empty;
    public DateTime? CREATEDDATETIME { get; set; }
    public string purchReqId { get; set; } = string.Empty;
    public string VendorName { get; set; } = string.Empty;
    public DateTime? duedate { get; set; }
    public string PRIMARY_ADDRESS { get; set; } = string.Empty;
    public string TELEPHONE { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PurchaseType { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string POType { get; set; } = string.Empty;
    public string LineStatus { get; set; } = string.Empty;
    public string DocumentStatus { get; set; } = string.Empty;
    public string Remarks { get; set; } = string.Empty;
    public string Region { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public string SecName { get; set; } = string.Empty;
    public string Legacy_PO_No { get; set; } = string.Empty;
    public string DELIVERYNAME { get; set; } = string.Empty;
    public string ITEMBUYERGROUPID { get; set; } = string.Empty;
    public string PurchPoolId { get; set; } = string.Empty;
    public string VENDGROUP { get; set; } = string.Empty;
    public string SalesTaxGroup { get; set; } = string.Empty;
    public string Currency { get; set; } = string.Empty;
    public string ITEMGROUPID { get; set; } = string.Empty;
    public string ItemPrincipal { get; set; } = string.Empty;
    public string ItemSubPrincipal { get; set; } = string.Empty;
    public string ITEMID { get; set; } = string.Empty;
    public string SearchName { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public string PartType { get; set; } = string.Empty;
    public string PartSubType { get; set; } = string.Empty;
    public decimal PurchQty { get; set; }
    public decimal PurchasePrice { get; set; }
    public decimal NetAmount { get; set; }
    public string Unit { get; set; } = string.Empty;
    public string Site { get; set; } = string.Empty;
    public string Warehouse { get; set; } = string.Empty;
    public string WhLocation { get; set; } = string.Empty;
    public decimal LINEAMOUNT { get; set; }
    public decimal POAmount { get; set; }
    public decimal LineTax { get; set; }
    public decimal FreightCharges { get; set; }
    public decimal ReceivedQty { get; set; }
    public decimal RemainingQty { get; set; }
    public string? SalesName { get; set; }
    public string? Customer_Reference { get; set; }
    public string PROJID { get; set; } = string.Empty;
    public string? ProjName { get; set; }
    public string ReferenceNo { get; set; } = string.Empty;
    public int Requestid { get; set; }

    public string L1_STATUS { get; set; } = string.Empty;
    public string L1_EmployeeId { get; set; } = string.Empty;
    public string L1_Name { get; set; } = string.Empty;
    public string L1_Designation { get; set; } = string.Empty;
    public DateTime? L1_ACTIONDATETIME { get; set; }
    public string L1_approvercomments { get; set; } = string.Empty;

    public string L2_STATUS { get; set; } = string.Empty;
    public string L2_EmployeeId { get; set; } = string.Empty;
    public string L2_Name { get; set; } = string.Empty;
    public string L2_Designation { get; set; } = string.Empty;
    public DateTime? L2_ACTIONDATETIME { get; set; }
    public string L2_approvercomments { get; set; } = string.Empty;

    public string L3_STATUS { get; set; } = string.Empty;
    public string L3_EmployeeId { get; set; } = string.Empty;
    public string L3_Name { get; set; } = string.Empty;
    public string L3_Designation { get; set; } = string.Empty;
    public DateTime? L3_ACTIONDATETIME { get; set; }
    public string L3_approvercomments { get; set; } = string.Empty;

    public string L4_STATUS { get; set; } = string.Empty;
    public string L4_EmployeeId { get; set; } = string.Empty;
    public string L4_Name { get; set; } = string.Empty;
    public string L4_Designation { get; set; } = string.Empty;
    public DateTime? L4_ACTIONDATETIME { get; set; }
    public string L4_approvercomments { get; set; } = string.Empty;

    public string L5_STATUS { get; set; } = string.Empty;
    public string L5_EmployeeId { get; set; } = string.Empty;
    public string L5_Name { get; set; } = string.Empty;
    public string L5_Designation { get; set; } = string.Empty;
    public DateTime? L5_ACTIONDATETIME { get; set; }
    public string L5_approvercomments { get; set; } = string.Empty;

    public string L6_STATUS { get; set; } = string.Empty;
    public string L6_EmployeeId { get; set; } = string.Empty;
    public string L6_Name { get; set; } = string.Empty;
    public string L6_Designation { get; set; } = string.Empty;
    public DateTime? L6_ACTIONDATETIME { get; set; }
    public string L6_approvercomments { get; set; } = string.Empty;

    public string TermsOfPayment { get; set; } = string.Empty;
    public string PaymentMethod { get; set; } = string.Empty;
    public string DeliveryMode { get; set; } = string.Empty;
    public decimal AdvanceIncomeTax { get; set; }
    public string IncoTerm { get; set; } = string.Empty;
    public string SL_SALESID { get; set; } = string.Empty;
    public string? hscode { get; set; }
}

public class GrnDataRow
{
    public string SECTION { get; set; } = string.Empty;
    public string GRNNO { get; set; } = string.Empty;
    public string OES_GRNVoucher { get; set; } = string.Empty;
    public DateTime? GRNDATE { get; set; }
    public string purchreqid { get; set; } = string.Empty;
    public string PURCHID { get; set; } = string.Empty;
    public DateTime? podate { get; set; }
    public DateTime? SalesCreationDate { get; set; }
    public string DirectDelivery { get; set; } = string.Empty;
    public string INVOICEACCOUNT { get; set; } = string.Empty;
    public string VENDOR_NAME { get; set; } = string.Empty;
    public string PRIMARY_ADDRESS { get; set; } = string.Empty;
    public string TELEPHONE { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public int DOCUMENTSTATUS { get; set; }
    public string DELIVERYNAME { get; set; } = string.Empty;
    public string description { get; set; } = string.Empty;
    public string PURCHPOOLID { get; set; } = string.Empty;
    public string VENDGROUP { get; set; } = string.Empty;
    public string VENDORREF { get; set; } = string.Empty;
    public string REMARKS { get; set; } = string.Empty;
    public string Employee { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public string Submittedby { get; set; } = string.Empty;
    public string ITEMID { get; set; } = string.Empty;
    public string SearchName { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string PROJID { get; set; } = string.Empty;
    public string ProjName { get; set; } = string.Empty;
    public string projtype { get; set; } = string.Empty;
    public string? salesid { get; set; }
    public DateTime? sodate { get; set; }
    public string? SalesName { get; set; }
    public string? CustomerName { get; set; }
    public string? DcNo { get; set; }
    public DateTime? DcDate { get; set; }
    public decimal Packing_Slip_Ordered { get; set; }
    public string unit { get; set; } = string.Empty;
    public decimal Packing_Slip_Qty { get; set; }
    public decimal RemQty { get; set; }
    public decimal PRICEUNIT { get; set; }
    public decimal VALUEMST { get; set; }
    public string Site { get; set; } = string.Empty;
    public string Warehouse { get; set; } = string.Empty;
    public string BinLocation { get; set; } = string.Empty;
    public string Batchno { get; set; } = string.Empty;
    public string Serialno { get; set; } = string.Empty;
    public string Region { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public string SectionName { get; set; } = string.Empty;
    public string GoodsResponsible { get; set; } = string.Empty;
    public DateTime? DeliveryDate { get; set; }
    public DateTime? acknowledgeDate { get; set; }
}

public class PrDataRow
{
    public string SECTION { get; set; } = string.Empty;
    public int Isprocessed { get; set; }
    public string PURCHREQID { get; set; } = string.Empty;
    public DateTime? CREATEDDATETIME { get; set; }
    public string purchid { get; set; } = string.Empty;
    public DateTime? REQUIREDDATE { get; set; }
    public DateTime? POReqdate { get; set; }
    public string PurchReqName { get; set; } = string.Empty;
    public string REASON { get; set; } = string.Empty;
    public string DETAILS { get; set; } = string.Empty;
    public string? VendorName { get; set; }
    public string? PRIMARY_ADDRESS { get; set; }
    public string? TELEPHONE { get; set; }
    public string? Email { get; set; }
    public string PURCHPOOLID { get; set; } = string.Empty;
    public string PROCUREPOOLID { get; set; } = string.Empty;
    public string LocalImport { get; set; } = string.Empty;
    public string procurenature { get; set; } = string.Empty;
    public string PriorityStatus { get; set; } = string.Empty;
    public string Fasset { get; set; } = string.Empty;
    public string? RequisitionStatus { get; set; }
    public string Region { get; set; } = string.Empty;
    public string dcode { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public string lcode { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public string scode { get; set; } = string.Empty;
    public string SecName { get; set; } = string.Empty;
    public string Employee { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public string Submittedby { get; set; } = string.Empty;
    public string Currency { get; set; } = string.Empty;
    public string ITEMGROUPID { get; set; } = string.Empty;
    public string ItemPrincipal { get; set; } = string.Empty;
    public string ItemSubPrincipal { get; set; } = string.Empty;
    public string ITEMID { get; set; } = string.Empty;
    public string SearchName { get; set; } = string.Empty;
    public string ItemName { get; set; } = string.Empty;
    public string HSCode { get; set; } = string.Empty;
    public string Site { get; set; } = string.Empty;
    public string Warehouse { get; set; } = string.Empty;
    public string WhLocation { get; set; } = string.Empty;
    public string PartType { get; set; } = string.Empty;
    public string PartSubType { get; set; } = string.Empty;
    public decimal PurchQty { get; set; }
    public string Unit { get; set; } = string.Empty;
    public decimal PurchasePrice { get; set; }
    public decimal NetAmount { get; set; }
    public decimal LastPurchaseRate { get; set; }
    public DateTime? LastPurchaseDate { get; set; }
    public decimal LastPurchQty { get; set; }
    public decimal AvailableQty { get; set; }
    public string Salesid { get; set; } = string.Empty;
    public string? Soname { get; set; }
    public string serviceorderid { get; set; } = string.Empty;
    public string SvtDescription { get; set; } = string.Empty;
    public string SERVICEOBJECTID { get; set; } = string.Empty;
    public string SObdescription { get; set; } = string.Empty;
    public string PROJID { get; set; } = string.Empty;
    public string ProjName { get; set; } = string.Empty;
    public string? SalesHead { get; set; }
    public string? SalesPerson { get; set; }
    public int Requestid { get; set; }

    public string L1_STATUS { get; set; } = string.Empty;
    public string L1_EmployeeId { get; set; } = string.Empty;
    public string L1_Name { get; set; } = string.Empty;
    public string L1_Designation { get; set; } = string.Empty;
    public DateTime? L1_ACTIONDATETIME { get; set; }
    public string L1_approvercomments { get; set; } = string.Empty;

    public string L2_STATUS { get; set; } = string.Empty;
    public string L2_EmployeeId { get; set; } = string.Empty;
    public string L2_Name { get; set; } = string.Empty;
    public string L2_Designation { get; set; } = string.Empty;
    public DateTime? L2_ACTIONDATETIME { get; set; }
    public string L2_approvercomments { get; set; } = string.Empty;

    public string L3_STATUS { get; set; } = string.Empty;
    public string L3_EmployeeId { get; set; } = string.Empty;
    public string L3_Name { get; set; } = string.Empty;
    public string L3_Designation { get; set; } = string.Empty;
    public DateTime? L3_ACTIONDATETIME { get; set; }
    public string L3_approvercomments { get; set; } = string.Empty;

    public string L4_STATUS { get; set; } = string.Empty;
    public string L4_EmployeeId { get; set; } = string.Empty;
    public string L4_Name { get; set; } = string.Empty;
    public string L4_Designation { get; set; } = string.Empty;
    public DateTime? L4_ACTIONDATETIME { get; set; }
    public string L4_approvercomments { get; set; } = string.Empty;

    public string L5_STATUS { get; set; } = string.Empty;
    public string L5_EmployeeId { get; set; } = string.Empty;
    public string L5_Name { get; set; } = string.Empty;
    public string L5_Designation { get; set; } = string.Empty;
    public DateTime? L5_ACTIONDATETIME { get; set; }
    public string L5_approvercomments { get; set; } = string.Empty;

    public string L6_STATUS { get; set; } = string.Empty;
    public string L6_EmployeeId { get; set; } = string.Empty;
    public string L6_Name { get; set; } = string.Empty;
    public string L6_Designation { get; set; } = string.Empty;
    public DateTime? L6_ACTIONDATETIME { get; set; }
    public string L6_approvercomments { get; set; } = string.Empty;
}