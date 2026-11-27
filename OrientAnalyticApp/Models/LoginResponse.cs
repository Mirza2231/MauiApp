using System.Text.Json.Serialization;

namespace OrientAnalyticApp.Models;

public class LoginResponse
{
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [JsonPropertyName("message")]
    public string Message { get; set; } = string.Empty;

    [JsonPropertyName("UserId")]
    public string UserId { get; set; } = string.Empty;

    [JsonPropertyName("UserName")]
    public string UserName { get; set; } = string.Empty;

    [JsonPropertyName("Designation")]
    public string Designation { get; set; } = string.Empty;

    [JsonPropertyName("Dept")]
    public string Dept { get; set; } = string.Empty;

    [JsonPropertyName("DepartmentName")]
    public string DepartmentName { get; set; } = string.Empty;
}