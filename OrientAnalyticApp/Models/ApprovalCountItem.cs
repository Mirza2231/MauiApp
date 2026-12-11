using System.Text.Json.Serialization;

namespace OrientAnalyticApp.Models;

public sealed class ApprovalCountResponse
{
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [JsonPropertyName("count")]
    public int Count { get; set; }

    [JsonPropertyName("data")]
    public List<ApprovalCountItem> Data { get; set; } = new();
}

public sealed class ApprovalCountItem
{
    [JsonPropertyName("EmpId")]
    public string EmpId { get; set; } = string.Empty;

    [JsonPropertyName("DocType")]
    public string DocType { get; set; } = string.Empty;

    [JsonPropertyName("Pending")]
    public int Pending { get; set; }

    [JsonPropertyName("Approved")]
    public int Approved { get; set; }

    [JsonPropertyName("Reject")]
    public int Reject { get; set; }
}