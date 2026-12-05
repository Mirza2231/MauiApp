using OrientAnalyticApp.Models;
using System;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace OrientAnalyticApp.Services
{
    public class ApiServices
    {
        private readonly HttpClient _httpClient;
        private const string BaseUrl = "https://ep.orient-power.com:86/";
        //private List<ApprovalWorkFlowItem> _cachedApprovalItems = new();
        //private string _cachedEmpId = string.Empty;
        //private Task<List<ApprovalWorkFlowItem>>? _inFlightTask;
        //private string _inFlightEmpId = string.Empty;
        private readonly Dictionary<string, List<ApprovalWorkFlowItem>> _cachedByKey = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Task<List<ApprovalWorkFlowItem>>> _inFlightByKey = new(StringComparer.OrdinalIgnoreCase);
        private string _cachedEmpId = string.Empty;
        private readonly NetworkStatusService? _networkStatus;
        private const int SlowThresholdMs = 2500;
        private static readonly JsonSerializerOptions SafeJsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            NumberHandling = JsonNumberHandling.AllowReadingFromString,
            Converters =
            {
                new TolerantStringConverter(),
                new TolerantNullableIntConverter(),
                new TolerantNullableDecimalConverter(),
                new TolerantNullableDateTimeConverter()
            }
        };
        public ApiServices(HttpClient httpClient, NetworkStatusService? networkStatus = null)
        {
            _httpClient = httpClient;
            _networkStatus = networkStatus;
            _httpClient.Timeout = TimeSpan.FromSeconds(60);     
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

                string responseBody = await ExecuteWithNetworkTrackingAsync(async () =>
                {
                    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(45));
                    using HttpResponseMessage response = await _httpClient.GetAsync(endpoint, cts.Token);
                    string body = await response.Content.ReadAsStringAsync(cts.Token);

                    if (!response.IsSuccessStatusCode)
                    {
                        throw new HttpRequestException(
                            $"API request failed with status {(int)response.StatusCode} ({response.ReasonPhrase}). " +
                            $"Endpoint: {endpoint}. Response: {body}");
                    }

                    return body;
                });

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

        public async Task<List<ApprovalWorkFlowItem>> GetApprovalWorkFlowDataAsync(
                    string empId,
                    string doctype,
                    bool forceRefresh = false)
        {
            if (string.IsNullOrWhiteSpace(empId) || string.IsNullOrWhiteSpace(doctype))
                return new List<ApprovalWorkFlowItem>();

            if (!_cachedEmpId.Equals(empId, StringComparison.OrdinalIgnoreCase))
            {
                _cachedByKey.Clear();
                _cachedEmpId = empId;
            }

            string normalizedDoctype = doctype.Trim();
            string cacheKey = $"{empId.Trim()}_{normalizedDoctype}";

            // 1. Instant RAM hit for this doctype
            if (!forceRefresh &&
                _cachedByKey.TryGetValue(cacheKey, out var ramItems) &&
                ramItems.Count > 0)
            {
                return ramItems;
            }

            // 2. Instant Disk hit when app was closed & reopened (Android & iOS)
            if (!forceRefresh)
            {
                var diskItems = await LoadFromDiskCacheAsync(empId, normalizedDoctype);
                if (diskItems.Count > 0)
                {
                    _cachedByKey[cacheKey] = diskItems;

                    // Refresh silently in background so next tap has latest pending records
                    _ = FetchAndCacheFromApiAsync(empId, normalizedDoctype, cacheKey);
                    return diskItems;
                }
            }

            // 3. Deduplicate concurrent calls for the same (EmpId + Doctype)
            if (_inFlightByKey.TryGetValue(cacheKey, out var existingTask))
            {
                return await existingTask;
            }

            var fetchTask = FetchAndCacheFromApiAsync(empId, normalizedDoctype, cacheKey);
            _inFlightByKey[cacheKey] = fetchTask;

            try
            {
                return await fetchTask;
            }
            finally
            {
                _inFlightByKey.Remove(cacheKey);
            }
        }

        private async Task<List<ApprovalWorkFlowItem>> FetchAndCacheFromApiAsync(
                    string empId,
                    string doctype,
                    string cacheKey)
        {
            string endpoint = $"{BaseUrl.TrimEnd('/')}/approval/ApprovalWorkFlow/GetApprovalData_App?EmpId={Uri.EscapeDataString(empId.Trim())}&doctype={Uri.EscapeDataString(doctype.Trim())}";

            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(45));

                string rawBody = await ExecuteWithNetworkTrackingAsync(async () =>
                {
                    using HttpResponseMessage response = await _httpClient.GetAsync(endpoint, cts.Token);
                    string body = await response.Content.ReadAsStringAsync(cts.Token);

                    if (!response.IsSuccessStatusCode)
                    {
                        throw new HttpRequestException(
                            $"API request failed with status {(int)response.StatusCode} ({response.ReasonPhrase}).");
                    }

                    return body;
                });

                if (string.IsNullOrWhiteSpace(rawBody) ||
                    rawBody.Trim().Equals("[]", StringComparison.Ordinal) ||
                    rawBody.Trim().Equals("null", StringComparison.OrdinalIgnoreCase))
                {
                    var emptyList = new List<ApprovalWorkFlowItem>();
                    _cachedByKey[cacheKey] = emptyList;
                    _ = SaveToDiskCacheAsync(empId, doctype, emptyList);
                    return emptyList;
                }

                List<ApprovalWorkFlowItem> items = await Task.Run(() =>
                {
                    using JsonDocument doc = JsonDocument.Parse(rawBody);
                    List<ApprovalWorkFlowItem> parsed = ParseApprovalItems(doc.RootElement, SafeJsonOptions);

                    var validItems = new List<ApprovalWorkFlowItem>(parsed.Count);
                    foreach (var item in parsed)
                    {
                        if (item != null && (item.DocNo != "N/A" || item.RequestId.HasValue || item.Id.HasValue))
                        {
                            _ = item.SearchIndex;
                            validItems.Add(item);
                        }
                    }

                    return validItems;
                }, cts.Token);

                _cachedByKey[cacheKey] = items;
                _ = SaveToDiskCacheAsync(empId, doctype, items);

                return items;
            }
            catch (OperationCanceledException ex) when (!ex.CancellationToken.IsCancellationRequested)
            {
                throw new TimeoutException("Server took too long to respond. Please try again.", ex);
            }
            catch (Exception ex)
            {
                Exception rootException = ex.GetBaseException();
                string details = rootException == ex
                    ? $"{ex.Message}\n{ex.StackTrace}"
                    : $"{ex.Message} Root cause: {rootException.Message}\n{rootException.StackTrace}";

                throw new InvalidOperationException($"Unable to load approval records. {details}", ex);
            }
        }

        private static string GetCacheFilePath(string empId, string doctype)
        {
            string safeId = string.Concat(empId.Where(char.IsLetterOrDigit));
            string safeDoc = string.IsNullOrWhiteSpace(doctype)
                ? "ALL"
                : string.Concat(doctype.Where(char.IsLetterOrDigit)).ToUpperInvariant();
            return Path.Combine(FileSystem.AppDataDirectory, $"approvals_cache_{safeId}_{safeDoc}.json");
        }

        private static async Task SaveToDiskCacheAsync(string empId, string doctype, List<ApprovalWorkFlowItem> items)
        {
            try
            {
                string path = GetCacheFilePath(empId, doctype);
                string tempPath = path + ".tmp";

                await using (FileStream fs = new(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true))
                {
                    await JsonSerializer.SerializeAsync(fs, items, SafeJsonOptions);
                }

                File.Move(tempPath, path, overwrite: true);
            }
            catch { }
        }

        private static async Task<List<ApprovalWorkFlowItem>> LoadFromDiskCacheAsync(string empId, string doctype)
        {
            try
            {
                string path = GetCacheFilePath(empId, doctype);
                if (!File.Exists(path))
                    return new List<ApprovalWorkFlowItem>();

                await using FileStream fs = new(path, FileMode.Open, FileAccess.Read, FileShare.Read, 8192, true);
                var items = await JsonSerializer.DeserializeAsync<List<ApprovalWorkFlowItem>>(fs, SafeJsonOptions);

                if (items == null)
                    return new List<ApprovalWorkFlowItem>();

                foreach (var item in items)
                    _ = item.SearchIndex;

                return items;
            }
            catch
            {
                return new List<ApprovalWorkFlowItem>();
            }
        }

        public void ClearApprovalCache()
        {
            if (!string.IsNullOrWhiteSpace(_cachedEmpId))
            {
                try
                {
                    string safeId = string.Concat(_cachedEmpId.Where(char.IsLetterOrDigit));
                    foreach (var file in Directory.GetFiles(FileSystem.AppDataDirectory, $"approvals_cache_{safeId}_*.json"))
                    {
                        File.Delete(file);
                    }
                }
                catch { }
            }

            _cachedByKey.Clear();
            _cachedEmpId = string.Empty;
        }

        private static List<ApprovalWorkFlowItem> ParseApprovalItems(JsonElement root, JsonSerializerOptions options)
        {
            if (root.ValueKind == JsonValueKind.String)
            {
                string? innerJson = root.GetString();
                if (string.IsNullOrWhiteSpace(innerJson))
                    return new List<ApprovalWorkFlowItem>();

                using JsonDocument innerDoc = JsonDocument.Parse(innerJson);
                return ParseApprovalItems(innerDoc.RootElement, options);
            }

            if (root.ValueKind == JsonValueKind.Array)
            {
                return root.Deserialize<List<ApprovalWorkFlowItem>>(options)
                       ?? new List<ApprovalWorkFlowItem>();
            }

            if (root.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty prop in root.EnumerateObject())
                {
                    if (prop.Value.ValueKind == JsonValueKind.Array)
                    {
                        return prop.Value.Deserialize<List<ApprovalWorkFlowItem>>(options)
                               ?? new List<ApprovalWorkFlowItem>();
                    }
                }

                if (root.TryGetProperty("Doctype", out _) || root.TryGetProperty("doctype", out _))
                {
                    var singleItem = root.Deserialize<ApprovalWorkFlowItem>(options);
                    return singleItem != null ? new List<ApprovalWorkFlowItem> { singleItem } : new List<ApprovalWorkFlowItem>();
                }
            }

            return new List<ApprovalWorkFlowItem>();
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

                string responseBody = await ExecuteWithNetworkTrackingAsync(async () =>
                {
                    using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
                    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(45));

                    using HttpResponseMessage response = await _httpClient.SendAsync(request, cts.Token);
                    string body = await response.Content.ReadAsStringAsync(cts.Token);

                    if (!response.IsSuccessStatusCode)
                    {
                        throw new HttpRequestException(
                            $"API request failed with status {(int)response.StatusCode} ({response.StatusCode}).\n" +
                            $"Endpoint: {endpoint}\nResponse: {body}");
                    }

                    return body;
                });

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

            return await ExecuteWithNetworkTrackingAsync(async () =>
            {
                using var response = await _httpClient.GetAsync(url);
                string responseBody = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    throw new Exception($"PowerLogin failed ({(int)response.StatusCode}): {responseBody}");
                }

                return responseBody;
            });
        }


        private async Task<T> ExecuteWithNetworkTrackingAsync<T>(Func<Task<T>> action)
        {
            _networkStatus?.RefreshConnectivityState();

            bool markedSlow = false;
            using var slowCts = new CancellationTokenSource();

            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(SlowThresholdMs, slowCts.Token);
                    if (!slowCts.IsCancellationRequested &&
                        Connectivity.Current.NetworkAccess == NetworkAccess.Internet)
                    {
                        markedSlow = true;
                        _networkStatus?.ReportSlowRequestStarted();
                    }
                }
                catch (TaskCanceledException)
                {
                    // Request finished before threshold; normal speed
                }
            });

            try
            {
                return await action();
            }
            finally
            {
                slowCts.Cancel();
                if (markedSlow)
                {
                    _networkStatus?.ReportSlowRequestEnded();
                }
                else
                {
                    _networkStatus?.RefreshConnectivityState();
                }
            }
        }

        public class TolerantStringConverter : JsonConverter<string>
        {
            public override string Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                if (reader.TokenType == JsonTokenType.Null)
                    return "N/A";

                if (reader.TokenType == JsonTokenType.String)
                {
                    string? value = reader.GetString();
                    return string.IsNullOrWhiteSpace(value) ? "N/A" : value.Trim();
                }

                if (reader.TokenType == JsonTokenType.Number && reader.TryGetDecimal(out decimal num))
                    return num.ToString(System.Globalization.CultureInfo.InvariantCulture);

                if (reader.TokenType == JsonTokenType.True) return "True";
                if (reader.TokenType == JsonTokenType.False) return "False";

                return "N/A";
            }

            public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
            {
                writer.WriteStringValue(string.IsNullOrWhiteSpace(value) ? "N/A" : value);
            }
        }

        public class TolerantNullableIntConverter : JsonConverter<int?>
        {
            public override int? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                if (reader.TokenType == JsonTokenType.Null)
                    return null;

                if (reader.TokenType == JsonTokenType.Number)
                {
                    if (reader.TryGetInt32(out int intVal)) return intVal;
                    if (reader.TryGetDouble(out double doubleVal)) return (int)doubleVal;
                    return null;
                }

                if (reader.TokenType == JsonTokenType.String)
                {
                    string? str = reader.GetString();
                    if (string.IsNullOrWhiteSpace(str)) return null;
                    if (int.TryParse(str, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out int parsed))
                        return parsed;
                    if (decimal.TryParse(str, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal decParsed))
                        return (int)decParsed;
                }

                return null;
            }

            public override void Write(Utf8JsonWriter writer, int? value, JsonSerializerOptions options)
            {
                if (value.HasValue) writer.WriteNumberValue(value.Value);
                else writer.WriteNullValue();
            }
        }

        public class TolerantNullableDecimalConverter : JsonConverter<decimal?>
        {
            public override decimal? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                if (reader.TokenType == JsonTokenType.Null)
                    return null;

                if (reader.TokenType == JsonTokenType.Number && reader.TryGetDecimal(out decimal decVal))
                    return decVal;

                if (reader.TokenType == JsonTokenType.String)
                {
                    string? str = reader.GetString();
                    if (string.IsNullOrWhiteSpace(str)) return null;
                    if (decimal.TryParse(str, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal parsed))
                        return parsed;
                }

                return null;
            }

            public override void Write(Utf8JsonWriter writer, decimal? value, JsonSerializerOptions options)
            {
                if (value.HasValue) writer.WriteNumberValue(value.Value);
                else writer.WriteNullValue();
            }
        }

        public class TolerantNullableDateTimeConverter : JsonConverter<DateTime?>
        {
            public override DateTime? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                if (reader.TokenType == JsonTokenType.Null)
                    return null;

                if (reader.TokenType == JsonTokenType.String)
                {
                    string? str = reader.GetString();
                    if (string.IsNullOrWhiteSpace(str)) return null;
                    return DateTime.TryParse(str, out DateTime dt) ? dt : null;
                }

                return null;
            }

            public override void Write(Utf8JsonWriter writer, DateTime? value, JsonSerializerOptions options)
            {
                if (value.HasValue) writer.WriteStringValue(value.Value);
                else writer.WriteNullValue();
            }
        }


    }
}