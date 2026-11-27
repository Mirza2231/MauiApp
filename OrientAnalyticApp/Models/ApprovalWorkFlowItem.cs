using System.Text.Json.Serialization;

namespace OrientAnalyticApp.Models;

public class ApprovalWorkFlowItem
{
    [JsonPropertyName("ID")]
    public int Id { get; set; }

    [JsonPropertyName("REQUESTID")]
    public int RequestId { get; set; }

    [JsonPropertyName("Doctype")]
    public string Doctype { get; set; } = string.Empty;

    [JsonPropertyName("docno")]
    public string DocNo { get; set; } = string.Empty;

    [JsonPropertyName("Docdate")]
    public DateTime? DocDate { get; set; }

    [JsonPropertyName("SubmissionDate")]
    public DateTime? SubmissionDate { get; set; }

    [JsonPropertyName("docamount")]
    public decimal DocAmount { get; set; }

    [JsonPropertyName("PURCHPOOLID")]
    public string PurchPoolId { get; set; } = string.Empty;

    [JsonPropertyName("projid")]
    public string ProjId { get; set; } = string.Empty;

    [JsonPropertyName("projname")]
    public string ProjName { get; set; } = string.Empty;

    [JsonPropertyName("deptname")]
    public string DeptName { get; set; } = string.Empty;

    [JsonPropertyName("branchname")]
    public string BranchName { get; set; } = string.Empty;

    [JsonPropertyName("secname")]
    public string SecName { get; set; } = string.Empty;

    [JsonPropertyName("Procurenature")]
    public string ProcureNature { get; set; } = string.Empty;

    [JsonPropertyName("PRType")]
    public string PRType { get; set; } = string.Empty;

    [JsonPropertyName("subjecttxt")]
    public string SubjectTxt { get; set; } = string.Empty;

    [JsonPropertyName("SUBMITBYNAME")]
    public string SubmitByName { get; set; } = string.Empty;

    [JsonPropertyName("SUBMITBYUSERID")]
    public string SubmitByUserId { get; set; } = string.Empty;

    [JsonPropertyName("requestdatetime")]
    public string RequestDateTime { get; set; } = string.Empty;

    [JsonPropertyName("Appoverid")]
    public string ApproverId { get; set; } = string.Empty;

    [JsonPropertyName("AppoverName")]
    public string ApproverName { get; set; } = string.Empty;

    [JsonPropertyName("VENDORNAME")]
    public string VendorName { get; set; } = string.Empty;

    [JsonPropertyName("token")]
    public string Token { get; set; } = string.Empty;

    [JsonPropertyName("SubsequentDocument")]
    public string SubsequentDocument { get; set; } = string.Empty;

    [JsonPropertyName("Status")]
    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("FinalStatus")]
    public string FinalStatus { get; set; } = string.Empty;

    [JsonPropertyName("COMMENTS")]
    public string Comments { get; set; } = string.Empty;

    [JsonPropertyName("Duration")]
    public string Duration { get; set; } = string.Empty;

    [JsonPropertyName("AccessFolder")]
    public string AccessFolder { get; set; } = string.Empty;

    [JsonPropertyName("Sequence")]
    public int Sequence { get; set; }

    // UI Helper Properties (Card par saaf formatting dikhane ke liye)
    public string FormattedDocDate => DocDate.HasValue && DocDate.Value.Year > 1900
        ? DocDate.Value.ToString("dd MMM yyyy")
        : "-";

    public string FormattedAmount => $"PKR {DocAmount:N0}";

    public string DisplayTitle =>
        !string.IsNullOrWhiteSpace(SubjectTxt) ? SubjectTxt :
        !string.IsNullOrWhiteSpace(VendorName) ? VendorName :
        !string.IsNullOrWhiteSpace(DeptName) ? DeptName :
        (!string.IsNullOrWhiteSpace(Doctype) ? Doctype : Doctype);

    public string RequesterDeptLine =>
        !string.IsNullOrWhiteSpace(DeptName)
            ? $"{SubmitByName} • {DeptName}"
            : SubmitByName;

    public string AmountDateLine => $"{FormattedAmount}  •  {FormattedDocDate}";

    public string CostCenterDisplay =>
        !string.IsNullOrWhiteSpace(PurchPoolId) ? PurchPoolId :
        (!string.IsNullOrWhiteSpace(ProjId) ? ProjId : "-");

    public string SupplierDisplay =>
        !string.IsNullOrWhiteSpace(VendorName) ? VendorName : "-";

    public string RemarksDisplay =>
        !string.IsNullOrWhiteSpace(Comments) ? Comments : "No remarks provided.";

    public string LineItemsDisplay =>
        $"Document Type: {Doctype} ({Doctype})\n" +
        $"Section: {(string.IsNullOrWhiteSpace(SecName) ? "-" : SecName)}\n" +
        $"Branch: {(string.IsNullOrWhiteSpace(BranchName) ? "-" : BranchName)}\n" +
        $"Approver: {(string.IsNullOrWhiteSpace(ApproverName) ? "-" : ApproverName)} ({Status})";

    public Color StatusTextColor => Status?.Trim().ToUpperInvariant() switch
    {
        "APPROVE" or "APPROVED" => Color.FromArgb("#16A34A"),
        "REJECT" or "REJECTED" => Color.FromArgb("#DC2626"),
        _ => Color.FromArgb("#D97706")
    };

    public bool IsPending =>
        string.IsNullOrWhiteSpace(Status) ||
        Status.Trim().Equals("PENDING", StringComparison.OrdinalIgnoreCase);
}