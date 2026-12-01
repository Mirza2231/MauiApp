using System.Text.Json.Serialization;

namespace OrientAnalyticApp.Models;

public sealed class PrReportResponse
{
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }

    [JsonPropertyName("PRData")]
    public List<PrReportRow> Data { get; set; } = new();

    [JsonIgnore]
    public int Count => Data?.Count ?? 0;
}

public sealed class PrReportRow
{
    [JsonPropertyName("SECTION")]
    public string? Section { get; set; }

    [JsonPropertyName("Isprocessed")]
    public int? IsProcessed { get; set; }

    [JsonPropertyName("PURCHREQID")]
    public string? PurchReqId { get; set; }

    [JsonPropertyName("CREATEDDATETIME")]
    public DateTime? CreatedDateTime { get; set; }

    [JsonPropertyName("purchid")]
    public string? PurchId { get; set; }

    [JsonPropertyName("REQUIREDDATE")]
    public DateTime? RequiredDate { get; set; }

    [JsonPropertyName("POReqdate")]
    public DateTime? PoReqDate { get; set; }

    [JsonPropertyName("PurchReqName")]
    public string? PurchReqName { get; set; }

    [JsonPropertyName("REASON")]
    public string? Reason { get; set; }

    [JsonPropertyName("DETAILS")]
    public string? Details { get; set; }

    [JsonPropertyName("VendorName")]
    public string? VendorName { get; set; }

    [JsonPropertyName("PRIMARY_ADDRESS")]
    public string? PrimaryAddress { get; set; }

    [JsonPropertyName("TELEPHONE")]
    public string? Telephone { get; set; }

    [JsonPropertyName("Email")]
    public string? Email { get; set; }

    [JsonPropertyName("PURCHPOOLID")]
    public string? PurchPoolId { get; set; }

    [JsonPropertyName("PROCUREPOOLID")]
    public string? ProcurePoolId { get; set; }

    [JsonPropertyName("LocalImport")]
    public string? LocalImport { get; set; }

    [JsonPropertyName("procurenature")]
    public string? ProcureNature { get; set; }

    [JsonPropertyName("PriorityStatus")]
    public string? PriorityStatus { get; set; }

    [JsonPropertyName("Fasset")]
    public string? Fasset { get; set; }

    [JsonPropertyName("RequisitionStatus")]
    public string? RequisitionStatus { get; set; }

    [JsonPropertyName("Region")]
    public string? Region { get; set; }

    [JsonPropertyName("dcode")]
    public string? DCode { get; set; }

    [JsonPropertyName("Department")]
    public string? Department { get; set; }

    [JsonPropertyName("lcode")]
    public string? LCode { get; set; }

    [JsonPropertyName("Location")]
    public string? Location { get; set; }

    [JsonPropertyName("scode")]
    public string? SCode { get; set; }

    [JsonPropertyName("SecName")]
    public string? SecName { get; set; }

    [JsonPropertyName("Employee")]
    public string? Employee { get; set; }

    [JsonPropertyName("EmployeeName")]
    public string? EmployeeName { get; set; }

    [JsonPropertyName("Submittedby")]
    public string? SubmittedBy { get; set; }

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

    [JsonPropertyName("HSCode")]
    public string? HsCode { get; set; }

    [JsonPropertyName("Site")]
    public string? Site { get; set; }

    [JsonPropertyName("Warehouse")]
    public string? Warehouse { get; set; }

    [JsonPropertyName("WhLocation")]
    public string? WhLocation { get; set; }

    [JsonPropertyName("PartType")]
    public string? PartType { get; set; }

    [JsonPropertyName("PartSubType")]
    public string? PartSubType { get; set; }

    [JsonPropertyName("PurchQty")]
    public decimal? PurchQty { get; set; }

    [JsonPropertyName("Unit")]
    public string? Unit { get; set; }

    [JsonPropertyName("PurchasePrice")]
    public decimal? PurchasePrice { get; set; }

    [JsonPropertyName("NetAmount")]
    public decimal? NetAmount { get; set; }

    [JsonPropertyName("LastPurchaseRate")]
    public decimal? LastPurchaseRate { get; set; }

    [JsonPropertyName("LastPurchaseDate")]
    public DateTime? LastPurchaseDate { get; set; }

    [JsonPropertyName("LastPurchQty")]
    public decimal? LastPurchQty { get; set; }

    [JsonPropertyName("AvailableQty")]
    public decimal? AvailableQty { get; set; }

    [JsonPropertyName("Salesid")]
    public string? SalesId { get; set; }

    [JsonPropertyName("Soname")]
    public string? SoName { get; set; }

    [JsonPropertyName("serviceorderid")]
    public string? ServiceOrderId { get; set; }

    [JsonPropertyName("SvtDescription")]
    public string? SvtDescription { get; set; }

    [JsonPropertyName("SERVICEOBJECTID")]
    public string? ServiceObjectId { get; set; }

    [JsonPropertyName("SObdescription")]
    public string? SObDescription { get; set; }

    [JsonPropertyName("PROJID")]
    public string? ProjId { get; set; }

    [JsonPropertyName("ProjName")]
    public string? ProjName { get; set; }

    [JsonPropertyName("SalesHead")]
    public string? SalesHead { get; set; }

    [JsonPropertyName("SalesPerson")]
    public string? SalesPerson { get; set; }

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
}