using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json;
using OrientAnalyticApp.Models;

namespace OrientAnalyticApp.Services
{
    public class ApiServices
    {
        private readonly HttpClient _httpClient;
        private const string BaseUrl = "https://ep.orient-power.com:86/";
        private List<ApprovalWorkFlowItem> _cachedApprovalItems = new();
        private string _cachedEmpId = string.Empty;

        public ApiServices(HttpClient httpClient)
        {
            _httpClient = httpClient;
            _httpClient.Timeout = TimeSpan.FromSeconds(60);

            if (_httpClient.DefaultRequestHeaders.UserAgent.Count == 0)
            {
                _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("OrientAnalyticApp/1.0");
            }

            if (_httpClient.BaseAddress == null)
            {
                _httpClient.BaseAddress = new Uri(BaseUrl);
            }
        }

        public async Task<string> LoginAsync(string Email = "", string Password = "")
        {
            string endpoint = string.Empty;

            try
            {
                endpoint = $"{BaseUrl.TrimEnd('/')}/approval/ApprovalWorkFlow/Login?Email={Uri.EscapeDataString(Email ?? string.Empty)}&Password={Uri.EscapeDataString(Password ?? string.Empty)}";

                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(45));
                using HttpResponseMessage response = await _httpClient.GetAsync(endpoint, cts.Token);
                string responseBody = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    throw new HttpRequestException(
                        $"API request failed with status {(int)response.StatusCode} ({response.ReasonPhrase}). " +
                        $"Endpoint: {endpoint}. Response: {responseBody}");
                }

                return responseBody;
            }
            catch (OperationCanceledException ex) when (!ex.CancellationToken.IsCancellationRequested)
            {
                throw new TimeoutException("Server took too long to respond. Please try again.", ex);
            }
            catch (Exception ex)
            {
                Exception rootException = ex.GetBaseException();
                string details = rootException == ex
                    ? ex.Message
                    : $"{ex.Message} Root cause: {rootException.Message}";

                throw new InvalidOperationException(
                    $"Unable to connect to login service. {details}", ex);
            }
        }

        public async Task<List<ApprovalWorkFlowItem>> GetApprovalWorkFlowDataAsync(string empId, bool forceRefresh = false)
        {
            if (string.IsNullOrWhiteSpace(empId))
                return new List<ApprovalWorkFlowItem>();

            // Agar is EmpId ka data pehle se loaded hai aur forceRefresh false hai to cached list return karein
            if (!forceRefresh &&
                _cachedEmpId.Equals(empId, StringComparison.OrdinalIgnoreCase) &&
                _cachedApprovalItems.Count > 0)
            {
                return _cachedApprovalItems;
            }

            string endpoint = $"{BaseUrl.TrimEnd('/')}/approval/ApprovalWorkFlow/GetApprovalData_App?EmpId={Uri.EscapeDataString(empId)}";

            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(45));
                using HttpResponseMessage response = await _httpClient.GetAsync(endpoint, cts.Token);
                string responseBody = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    throw new HttpRequestException(
                        $"API request failed with status {(int)response.StatusCode} ({response.ReasonPhrase}).");
                }

                if (string.IsNullOrWhiteSpace(responseBody))
                {
                    _cachedEmpId = empId;
                    _cachedApprovalItems = new List<ApprovalWorkFlowItem>();
                    return _cachedApprovalItems;
                }

                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                    NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowReadingFromString
                };

                List<ApprovalWorkFlowItem> items = ParseApprovalItems(responseBody, options);

                _cachedEmpId = empId;
                _cachedApprovalItems = items;

                return _cachedApprovalItems;
            }
            catch (OperationCanceledException ex) when (!ex.CancellationToken.IsCancellationRequested)
            {
                throw new TimeoutException("Server took too long to respond. Please try again.", ex);
            }
            catch (Exception ex)
            {
                Exception rootException = ex.GetBaseException();
                string details = rootException == ex
                    ? ex.Message
                    : $"{ex.Message} Root cause: {rootException.Message}";

                throw new InvalidOperationException($"Unable to load approval records. {details}", ex);
            }
        }

        private static List<ApprovalWorkFlowItem> ParseApprovalItems(string json, JsonSerializerOptions options)
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;

            // Case 1: API ne double-encoded JSON string bheji ho ("[{...}]")
            if (root.ValueKind == JsonValueKind.String)
            {
                string? innerJson = root.GetString();
                if (string.IsNullOrWhiteSpace(innerJson))
                    return new List<ApprovalWorkFlowItem>();

                return ParseApprovalItems(innerJson, options);
            }

            // Case 2: Direct JSON Array ([{...}, {...}])
            if (root.ValueKind == JsonValueKind.Array)
            {
                return JsonSerializer.Deserialize<List<ApprovalWorkFlowItem>>(root.GetRawText(), options)
                       ?? new List<ApprovalWorkFlowItem>();
            }

            // Case 3: Wrapper Object (e.g. { "data": [...] } ya single item { "Doctype": "ROP", ... })
            if (root.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty prop in root.EnumerateObject())
                {
                    if (prop.Value.ValueKind == JsonValueKind.Array)
                    {
                        return JsonSerializer.Deserialize<List<ApprovalWorkFlowItem>>(prop.Value.GetRawText(), options)
                               ?? new List<ApprovalWorkFlowItem>();
                    }
                }

                // Agar object ke andar array nahi hai, to single record object ko list mein wrap karein
                if (root.TryGetProperty("Doctype", out _) || root.TryGetProperty("doctype", out _))
                {
                    var singleItem = JsonSerializer.Deserialize<ApprovalWorkFlowItem>(root.GetRawText(), options);
                    return singleItem != null ? new List<ApprovalWorkFlowItem> { singleItem } : new List<ApprovalWorkFlowItem>();
                }
            }

            return new List<ApprovalWorkFlowItem>();
        }
        public void ClearApprovalCache()
        {
            _cachedEmpId = string.Empty;
            _cachedApprovalItems = new List<ApprovalWorkFlowItem>();
        }
        public async Task<string> UpdateApprovalDataAsync(string token, string remarks, string command, string Employee)
        {
            string endpoint = string.Empty;

            try
            {
                string safeToken = Uri.EscapeDataString(token ?? string.Empty);
                string safeRemarks = Uri.EscapeDataString(remarks ?? string.Empty);
                string safeCommand = Uri.EscapeDataString(command ?? string.Empty);
                string safeEmployeeId = Uri.EscapeDataString(Employee ?? string.Empty);

                string baseUrl = BaseUrl.TrimEnd('/');
                endpoint = $"{baseUrl}/approval/ApprovalData/ApprovalUpdate?token={safeToken}&remarks={safeRemarks}&command={safeCommand}&employee={safeEmployeeId}";

                using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(45));

                HttpResponseMessage response = await _httpClient.SendAsync(request, cts.Token);
                string responseBody = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    throw new HttpRequestException(
                        $"API request failed with status {(int)response.StatusCode} ({response.StatusCode}).\n" +
                        $"Endpoint: {endpoint}\nResponse: {responseBody}");
                }

                return responseBody;
            }
            catch (OperationCanceledException ex) when (!ex.CancellationToken.IsCancellationRequested)
            {
                throw new TimeoutException("Server took too long to respond. Please try again.", ex);
            }
            catch (Exception ex)
            {
                Exception rootException = ex.GetBaseException();
                string details = rootException == ex ? ex.Message : $"{ex.Message} Root cause: {rootException.Message}";

                throw new InvalidOperationException($"Unable to process approval data. Details: {details}", ex);
            }
        }

        public async Task<string> PowerLoginAsync(string email, string password)
        {
            string url = $"{BaseUrl.TrimEnd('/')}/approval/ApprovalWorkFlow/PowerLogin?Email={Uri.EscapeDataString(email)}&Password={Uri.EscapeDataString(password)}";

            using var response = await _httpClient.GetAsync(url);
            string responseBody = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                throw new Exception($"PowerLogin failed ({(int)response.StatusCode}): {responseBody}");
            }

            return responseBody;
        }

    }
}