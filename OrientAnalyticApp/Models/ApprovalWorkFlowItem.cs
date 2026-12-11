using System.Text.Json.Serialization;

namespace OrientAnalyticApp.Models;

public class ApprovalWorkFlowItem
{
    [JsonPropertyName("ID")]
    public int? Id { get; set; }

    [JsonPropertyName("REQUESTID")]
    public int? RequestId { get; set; }

    [JsonPropertyName("Doctype")]
    public string Doctype { get; set; } = "N/A";

    [JsonPropertyName("docno")]
    public string DocNo { get; set; } = "N/A";

    [JsonPropertyName("Docdate")]
    public DateTime? DocDate { get; set; }

    [JsonPropertyName("SubmissionDate")]
    public DateTime? SubmissionDate { get; set; }

    [JsonPropertyName("docamount")]
    public decimal? DocAmount { get; set; }

    [JsonPropertyName("PURCHPOOLID")]
    public string PurchPoolId { get; set; } = "N/A";

    [JsonPropertyName("projid")]
    public string ProjId { get; set; } = "N/A";

    [JsonPropertyName("projname")]
    public string ProjName { get; set; } = "N/A";

    [JsonPropertyName("deptname")]
    public string DeptName { get; set; } = "N/A";

    [JsonPropertyName("branchname")]
    public string BranchName { get; set; } = "N/A";

    [JsonPropertyName("secname")]
    public string SecName { get; set; } = "N/A";

    [JsonPropertyName("Procurenature")]
    public string ProcureNature { get; set; } = "N/A";

    [JsonPropertyName("PRType")]
    public string PRType { get; set; } = "N/A";

    [JsonPropertyName("subjecttxt")]
    public string SubjectTxt { get; set; } = "N/A";

    [JsonPropertyName("SUBMITBYNAME")]
    public string SubmitByName { get; set; } = "N/A";

    [JsonPropertyName("SUBMITBYUSERID")]
    public string SubmitByUserId { get; set; } = "N/A";

    [JsonPropertyName("requestdatetime")]
    public string RequestDateTime { get; set; } = "N/A";

    [JsonPropertyName("Appoverid")]
    public string ApproverId { get; set; } = "N/A";

    [JsonPropertyName("AppoverName")]
    public string ApproverName { get; set; } = "N/A";

    [JsonPropertyName("VENDORNAME")]
    public string VendorName { get; set; } = "N/A";

    [JsonPropertyName("token")]
    public string Token { get; set; } = "N/A";

    [JsonPropertyName("SubsequentDocument")]
    public string SubsequentDocument { get; set; } = "N/A";

    [JsonPropertyName("Status")]
    public string Status { get; set; } = "N/A";

    [JsonPropertyName("FinalStatus")]
    public string FinalStatus { get; set; } = "N/A";

    [JsonPropertyName("COMMENTS")]
    public string Comments { get; set; } = "N/A";

    [JsonPropertyName("Duration")]
    public string Duration { get; set; } = "N/A";

    [JsonPropertyName("AccessFolder")]
    public string AccessFolder { get; set; } = "N/A";

    [JsonPropertyName("Sequence")]
    public int? Sequence { get; set; }

    [JsonIgnore]
    public bool IsTravelRequest
    {
        get
        {
            string dt = Doctype?.Trim().ToUpperInvariant() ?? string.Empty;
            return dt is "TRAVEL" or "TRAVEL REQUEST" or "TRAVELREQUEST";
        }
    }

    [JsonIgnore]
    public string DisplayDocIdentifier
    {
        get
        {
            if (IsTravelRequest && RequestId.HasValue && RequestId.Value > 0)
                return RequestId.Value.ToString();

            return HasValue(DocNo) ? DocNo.Trim() : "N/A";
        }
    }

    private string? _searchIndex;
    [JsonIgnore]
    public string SearchIndex => _searchIndex ??=
        $"{DocNo} {DisplayDocIdentifier} {Doctype} {SubmitByName} {VendorName} {DeptName} {ProjName} {SubjectTxt} {Status}".ToLowerInvariant();

    private static bool HasValue(string? val) =>
        !string.IsNullOrWhiteSpace(val) && !val.Equals("N/A", StringComparison.OrdinalIgnoreCase);

    // UI Helper Properties
    public string FormattedDocDate => DocDate.HasValue && DocDate.Value.Year > 1900
        ? DocDate.Value.ToString("dd MMM yyyy")
        : "N/A";

    public string FormattedAmount => DocAmount.HasValue ? $"PKR {DocAmount.Value:N0}" : "N/A";

    public string DisplayTitle =>
        HasValue(SubjectTxt) ? SubjectTxt :
        HasValue(VendorName) ? VendorName :
        HasValue(DeptName) ? DeptName :
        (HasValue(Doctype) ? Doctype : "N/A");

    public string RequesterDeptLine =>
        HasValue(DeptName)
            ? $"{(HasValue(SubmitByName) ? SubmitByName : "N/A")} • {DeptName}"
            : (HasValue(SubmitByName) ? SubmitByName : "N/A");

    public string AmountDateLine => $"{FormattedAmount}  •  {FormattedDocDate}";

    public string CostCenterDisplay =>
        HasValue(PurchPoolId) ? PurchPoolId :
        (HasValue(ProjId) ? ProjId : "N/A");

    public string SupplierDisplay =>
        HasValue(VendorName) ? VendorName : "N/A";

    public string RemarksDisplay =>
        HasValue(Comments) ? Comments : "N/A";

    public string LineItemsDisplay =>
        $"Document Type: {(HasValue(Doctype) ? Doctype : "N/A")}\n" +
        $"Section: {(HasValue(SecName) ? SecName : "N/A")}\n" +
        $"Branch: {(HasValue(BranchName) ? BranchName : "N/A")}\n" +
        $"Approver: {(HasValue(ApproverName) ? ApproverName : "N/A")} ({(HasValue(Status) ? Status : "N/A")})";

    public Color StatusTextColor => Status?.Trim().ToUpperInvariant() switch
    {
        "APPROVE" or "APPROVED" => Color.FromArgb("#16A34A"),
        "REJECT" or "REJECTED" => Color.FromArgb("#DC2626"),
        _ => Color.FromArgb("#D97706")
    };

    public bool IsPending =>
        !HasValue(Status) ||
        Status.Trim().Equals("PENDING", StringComparison.OrdinalIgnoreCase);

    [JsonIgnore]
    public bool HasAccessFolder =>
        HasValue(AccessFolder) &&
        Uri.TryCreate(AccessFolder.Trim(), UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}