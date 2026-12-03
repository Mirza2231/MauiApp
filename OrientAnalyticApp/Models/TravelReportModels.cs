using System.Text.Json.Serialization;

namespace OrientAnalyticApp.Models;

public sealed class TravelReportResponse
{
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }

    [JsonPropertyName("TravelData")]
    public List<TravelDataRow> TravelData { get; set; } = new();

    [JsonPropertyName("Traveldata_WorkFlow")]
    public List<TravelWorkFlowRow> TravelWorkFlow { get; set; } = new();

    [JsonPropertyName("Traveldata_Budget")]
    public List<TravelBudgetRow> TravelBudget { get; set; } = new();

    [JsonPropertyName("Traveldata_destination")]
    public List<TravelDestinationRow> TravelDestinations { get; set; } = new();

    [JsonPropertyName("Traveldata_CustomerInfo")]
    public List<TravelCustomerInfoRow> TravelCustomerInfo { get; set; } = new();
}

public sealed class TravelDataRow
{
    [JsonPropertyName("Id")]
    public string? Id { get; set; }

    [JsonPropertyName("EmpId")]
    public string? EmpId { get; set; }

    [JsonPropertyName("RequestNo")]
    public string? RequestNo { get; set; }

    [JsonPropertyName("EmpName")]
    public string? EmpName { get; set; }

    [JsonPropertyName("AdvanceAmountPKR")]
    public decimal? AdvanceAmountPkr { get; set; }

    [JsonPropertyName("ApplicationType")]
    public string? ApplicationType { get; set; }

    [JsonPropertyName("Type")]
    public string? Type { get; set; }

    [JsonPropertyName("Grade")]
    public string? Grade { get; set; }

    [JsonPropertyName("DepartmentName")]
    public string? DepartmentName { get; set; }

    [JsonPropertyName("Region")]
    public string? Region { get; set; }

    [JsonPropertyName("Designation")]
    public string? Designation { get; set; }

    [JsonPropertyName("DepartureDate")]
    public DateTime? DepartureDate { get; set; }

    [JsonPropertyName("ReturnDate")]
    public DateTime? ReturnDate { get; set; }

    [JsonPropertyName("City")]
    public string? City { get; set; }

    [JsonPropertyName("Country")]
    public string? Country { get; set; }

    [JsonPropertyName("NoofDays")]
    public int? NoOfDays { get; set; }

    [JsonPropertyName("BusinessPurpose")]
    public string? BusinessPurpose { get; set; }

    [JsonPropertyName("TravelJustification")]
    public string? TravelJustification { get; set; }

    [JsonPropertyName("Expenses")]
    public string? Expenses { get; set; }

    [JsonPropertyName("Department")]
    public bool? Department { get; set; }

    [JsonPropertyName("Project")]
    public bool? Project { get; set; }

    [JsonPropertyName("Employee")]
    public bool? Employee { get; set; }

    [JsonPropertyName("Other")]
    public bool? Other { get; set; }

    [JsonPropertyName("No")]
    public string? No { get; set; }

    [JsonPropertyName("EstimatedCost")]
    public decimal? EstimatedCost { get; set; }

    [JsonPropertyName("ActualCostInLocal")]
    public decimal? ActualCostInLocal { get; set; }

    [JsonPropertyName("DeptBudget")]
    public decimal? DeptBudget { get; set; }

    [JsonPropertyName("DeptBudgetAvail")]
    public decimal? DeptBudgetAvail { get; set; }

    [JsonPropertyName("DeptBudgetConsume")]
    public decimal? DeptBudgetConsume { get; set; }

    [JsonPropertyName("RemainingBudget")]
    public decimal? RemainingBudget { get; set; }

    [JsonPropertyName("FromDestination")]
    public string? FromDestination { get; set; }

    [JsonPropertyName("ToDestination")]
    public string? ToDestination { get; set; }

    [JsonPropertyName("ProjDept")]
    public string? ProjDept { get; set; }
}

public sealed class TravelWorkFlowRow
{
    [JsonPropertyName("Sequence")]
    public int? Sequence { get; set; }

    [JsonPropertyName("Role")]
    public string? Role { get; set; }

    [JsonPropertyName("ApproverEmpId")]
    public string? ApproverEmpId { get; set; }

    [JsonPropertyName("EmpName")]
    public string? EmpName { get; set; }

    [JsonPropertyName("ReminderCount")]
    public int? ReminderCount { get; set; }

    [JsonPropertyName("Email")]
    public string? Email { get; set; }

    [JsonPropertyName("Status")]
    public string? Status { get; set; }

    [JsonPropertyName("Remarks")]
    public string? Remarks { get; set; }

    [JsonPropertyName("DecisionApprovalEmpId")]
    public string? DecisionApprovalEmpId { get; set; }

    [JsonPropertyName("DecisionApprovalName")]
    public string? DecisionApprovalName { get; set; }

    [JsonPropertyName("DeligationEmpName")]
    public string? DeligationEmpName { get; set; }
}

public sealed class TravelBudgetRow
{
    [JsonPropertyName("AdvanceAmountPKR")]
    public decimal? AdvanceAmountPkr { get; set; }

    [JsonPropertyName("DeptBudget")]
    public decimal? DeptBudget { get; set; }

    [JsonPropertyName("DeptBudgetAvail")]
    public decimal? DeptBudgetAvail { get; set; }

    [JsonPropertyName("DeptBudgetConsume")]
    public decimal? DeptBudgetConsume { get; set; }

    [JsonPropertyName("RemainingBudget")]
    public decimal? RemainingBudget { get; set; }

    [JsonPropertyName("Id")]
    public string? Id { get; set; }

    [JsonPropertyName("EmpName")]
    public string? EmpName { get; set; }

    [JsonPropertyName("TotalActual")]
    public decimal? TotalActual { get; set; }
}

public sealed class TravelDestinationRow
{
    [JsonPropertyName("Sequence")]
    public int? Sequence { get; set; }

    [JsonPropertyName("FromDestination")]
    public string? FromDestination { get; set; }

    [JsonPropertyName("ToDestination")]
    public string? ToDestination { get; set; }

    [JsonPropertyName("DepartureDate")]
    public DateTime? DepartureDate { get; set; }

    [JsonPropertyName("DepartureTime")]
    public string? DepartureTime { get; set; }

    [JsonPropertyName("ReturnDate")]
    public DateTime? ReturnDate { get; set; }

    [JsonPropertyName("ReturnTime")]
    public string? ReturnTime { get; set; }
}

public sealed class TravelCustomerInfoRow
{
    [JsonPropertyName("CustomerName")]
    public string? CustomerName { get; set; }

    [JsonPropertyName("TravellerName")]
    public string? TravellerName { get; set; }

    [JsonPropertyName("ContactNo")]
    public string? ContactNo { get; set; }
}