using OrientAnalyticApp.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace OrientAnalyticApp.Services
{
    public class ApiServices
    {
        private const string FriendlyLoadErrorMessage =
            "Something went wrong while loading records. Please tap Reload to try again.";
        private const string FriendlyLoginErrorMessage =
            "Something went wrong while signing in. Please try again.";
        private const string FriendlyActionErrorMessage =
            "Something went wrong while updating approval. Please try again.";

        private static readonly TimeSpan RequestTimeout = Timeout.InfiniteTimeSpan;

        private readonly HttpClient _httpClient;
        private const string BaseUrl = "https://ep.orient-power.com:86/";
        private readonly Dictionary<string, List<ApprovalWorkFlowItem>> _cachedByKey = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Task<List<ApprovalWorkFlowItem>>> _inFlightByKey = new(StringComparer.OrdinalIgnoreCase);
        private string _cachedEmpId = string.Empty;
        private readonly NetworkStatusService? _networkStatus;
        private const int SlowThresholdMs = 2500;
        private readonly Dictionary<string, List<ApprovalWorkFlowItem>> _nonPendingCachedByKey = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Task<List<ApprovalWorkFlowItem>>> _nonPendingInFlightByKey = new(StringComparer.OrdinalIgnoreCase);
        private string _nonPendingCachedEmpId = string.Empty;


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
            _httpClient.Timeout = RequestTimeout;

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
            try
            {
                string endpoint = $"{BaseUrl.TrimEnd('/')}/approval/ApprovalWorkFlow/Login?Email={Uri.EscapeDataString(Email ?? string.Empty)}&Password={Uri.EscapeDataString(Password ?? string.Empty)}";

                return await ExecuteWithNetworkTrackingAsync(async () =>
                {
                    using var cts = new CancellationTokenSource();
                    using HttpResponseMessage response = await _httpClient.GetAsync(endpoint, cts.Token);
                    string body = await response.Content.ReadAsStringAsync(cts.Token);

                    if (!response.IsSuccessStatusCode)
                    {
                        throw new HttpRequestException($"Login failed with status {(int)response.StatusCode}.");
                    }

                    return body;
                });
            }
            catch (Exception ex)
            {
                string msg = $"[ApiServices.LoginAsync] {ex}";
                Console.WriteLine(msg);
                System.Diagnostics.Debug.WriteLine(msg);
                throw new InvalidOperationException(FriendlyLoginErrorMessage, ex);
            }
        }

        public async Task<List<ApprovalWorkFlowItem>> GetApprovalWorkFlowDataAsync(
            string empId,
            string doctype,
            bool forceRefresh = false)
        {
            string cleanEmpId = empId?.Trim() ?? string.Empty;
            string normalizedDoctype = doctype?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(cleanEmpId) || string.IsNullOrWhiteSpace(normalizedDoctype))
                return new List<ApprovalWorkFlowItem>();

            if (!_cachedEmpId.Equals(cleanEmpId, StringComparison.OrdinalIgnoreCase))
            {
                _cachedByKey.Clear();
                _cachedEmpId = cleanEmpId;
            }

            string cacheKey = $"{cleanEmpId}_{normalizedDoctype}";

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
                var diskItems = await LoadFromDiskCacheAsync(cleanEmpId, normalizedDoctype);
                if (diskItems.Count > 0)
                {
                    _cachedByKey[cacheKey] = diskItems;

                    // Refresh silently in background so next tap has latest pending records
                    _ = RefreshSilentlyInBackgroundAsync(cleanEmpId, normalizedDoctype, cacheKey);
                    return diskItems;
                }
            }

            // 3. Deduplicate concurrent calls for the same (EmpId + Doctype)
            if (_inFlightByKey.TryGetValue(cacheKey, out var existingTask))
            {
                return await existingTask;
            }

            var fetchTask = FetchAndCacheFromApiAsync(cleanEmpId, normalizedDoctype, cacheKey);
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

        private async Task RefreshSilentlyInBackgroundAsync(string empId, string doctype, string cacheKey)
        {
            try
            {
                await FetchAndCacheFromApiAsync(empId, doctype, cacheKey);
            }
            catch (Exception ex)
            {
                string msg = $"[ApiServices.BackgroundRefresh] doctype={doctype}, {ex}";
                Console.WriteLine(msg);
                System.Diagnostics.Debug.WriteLine(msg);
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
                using var cts = new CancellationTokenSource();

                string rawBody = string.Empty;
                const int maxAttempts = 3;

                for (int attempt = 1; attempt <= maxAttempts; attempt++)
                {
                    try
                    {
                        rawBody = await ExecuteWithNetworkTrackingAsync(async () =>
                        {
                            using HttpResponseMessage response = await _httpClient.GetAsync(endpoint, cts.Token);
                            string body = await response.Content.ReadAsStringAsync(cts.Token);

                            if (!response.IsSuccessStatusCode)
                            {
                                string statusMsg = $"[ApiServices.Fetch] HTTP {(int)response.StatusCode} ({response.ReasonPhrase}) for doctype={doctype}, empId={empId}. Body: {TruncateForLog(body)}";
                                Console.WriteLine(statusMsg);
                                System.Diagnostics.Debug.WriteLine(statusMsg);
                                throw new HttpRequestException($"Approval API failed with status {(int)response.StatusCode}.");
                            }

                            return body;
                        });
                        break;
                    }
                    catch when (attempt < maxAttempts && !cts.IsCancellationRequested)
                    {
                        string retryMsg = $"[ApiServices.Retry] Attempt {attempt} failed for doctype={doctype}, retrying...";
                        Console.WriteLine(retryMsg);
                        System.Diagnostics.Debug.WriteLine(retryMsg);
                        await Task.Delay(attempt * 450, cts.Token);
                    }
                }

                string trimmedBody = rawBody?.Trim() ?? string.Empty;

                if (string.IsNullOrWhiteSpace(trimmedBody) ||
                    trimmedBody.Equals("[]", StringComparison.Ordinal) ||
                    trimmedBody.Equals("{}", StringComparison.Ordinal) ||
                    trimmedBody.Equals("null", StringComparison.OrdinalIgnoreCase))
                {
                    var emptyList = new List<ApprovalWorkFlowItem>();
                    _cachedByKey[cacheKey] = emptyList;
                    _ = SaveToDiskCacheAsync(empId, doctype, emptyList);
                    return emptyList;
                }

                List<ApprovalWorkFlowItem> items = await Task.Run(() =>
                {
                    try
                    {
                        using JsonDocument doc = JsonDocument.Parse(trimmedBody);
                        List<ApprovalWorkFlowItem> parsed = ParseApprovalItems(doc.RootElement, SafeJsonOptions);

                        if (parsed.Count == 0)
                            return new List<ApprovalWorkFlowItem>();

                        var validItems = new List<ApprovalWorkFlowItem>(parsed.Count);
                        foreach (var item in parsed)
                        {
                            if (item == null)
                                continue;

                            try
                            {
                                if (item.DocNo != "N/A" || item.RequestId.HasValue || item.Id.HasValue)
                                {
                                    _ = item.SearchIndex;
                                    validItems.Add(item);
                                }
                            }
                            catch (Exception itemEx)
                            {
                                string itemMsg = $"[ApiServices.ItemSkip] doctype={doctype}, err={itemEx}";
                                Console.WriteLine(itemMsg);
                                System.Diagnostics.Debug.WriteLine(itemMsg);
                            }
                        }

                        return validItems;
                    }
                    catch (Exception parseEx)
                    {
                        string parseMsg = $"[ApiServices.JsonParse] doctype={doctype}, err={parseEx}, body={TruncateForLog(trimmedBody)}";
                        Console.WriteLine(parseMsg);
                        System.Diagnostics.Debug.WriteLine(parseMsg);
                        throw;
                    }
                });

                _cachedByKey[cacheKey] = items;
                _ = SaveToDiskCacheAsync(empId, doctype, items);

                return items;
            }
            catch (Exception ex)
            {
                string errMsg = $"[ApiServices.FetchAndCacheFromApiAsync] doctype={doctype}, empId={empId} => {ex}";
                Console.WriteLine(errMsg);
                System.Diagnostics.Debug.WriteLine(errMsg);
                throw new InvalidOperationException(FriendlyLoadErrorMessage, ex);
            }
        }

        private static string TruncateForLog(string? text, int maxLength = 400)
        {
            if (string.IsNullOrEmpty(text))
                return "<empty>";

            return text.Length <= maxLength ? text : text[..maxLength] + "...";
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
            _nonPendingCachedByKey.Clear();
            _nonPendingCachedEmpId = string.Empty;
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
                if (root.TryGetProperty("count", out JsonElement countProp) &&
                    countProp.ValueKind == JsonValueKind.Number &&
                    countProp.TryGetInt32(out int countVal) &&
                    countVal == 0)
                {
                    return new List<ApprovalWorkFlowItem>();
                }

                if (root.TryGetProperty("data", out JsonElement dataProp))
                {
                    if (dataProp.ValueKind == JsonValueKind.Null)
                        return new List<ApprovalWorkFlowItem>();

                    if (dataProp.ValueKind == JsonValueKind.Array)
                    {
                        return dataProp.Deserialize<List<ApprovalWorkFlowItem>>(options)
                               ?? new List<ApprovalWorkFlowItem>();
                    }

                    if (dataProp.ValueKind == JsonValueKind.String)
                    {
                        string? nested = dataProp.GetString();
                        if (string.IsNullOrWhiteSpace(nested) || nested.Trim() is "[]" or "null")
                            return new List<ApprovalWorkFlowItem>();

                        using JsonDocument nestedDoc = JsonDocument.Parse(nested);
                        return ParseApprovalItems(nestedDoc.RootElement, options);
                    }
                }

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
            try
            {
                string safeToken = Uri.EscapeDataString(token ?? string.Empty);
                string safeRemarks = Uri.EscapeDataString(remarks ?? string.Empty);
                string safeCommand = Uri.EscapeDataString(command ?? string.Empty);
                string safeEmployeeId = Uri.EscapeDataString(Employee ?? string.Empty);

                string baseUrl = BaseUrl.TrimEnd('/');
                string endpoint = $"{baseUrl}/approval/ApprovalData/ApprovalUpdate?token={safeToken}&remarks={safeRemarks}&command={safeCommand}&employee={safeEmployeeId}";

                return await ExecuteWithNetworkTrackingAsync(async () =>
                {
                    using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
                    using var cts = new CancellationTokenSource();

                    using HttpResponseMessage response = await _httpClient.SendAsync(request, cts.Token);
                    string body = await response.Content.ReadAsStringAsync(cts.Token);

                    if (!response.IsSuccessStatusCode)
                    {
                        throw new HttpRequestException($"Approval update failed with status {(int)response.StatusCode}.");
                    }

                    return body;
                });
            }
            catch (Exception ex)
            {
                string msg = $"[ApiServices.UpdateApprovalDataAsync] {ex}";
                Console.WriteLine(msg);
                System.Diagnostics.Debug.WriteLine(msg);
                throw new InvalidOperationException(FriendlyActionErrorMessage, ex);
            }
        }

        public async Task<string> PowerLoginAsync(string email, string password)
        {
            try
            {
                string url = $"{BaseUrl.TrimEnd('/')}/approval/ApprovalWorkFlow/PowerLogin?Email={Uri.EscapeDataString(email ?? string.Empty)}&Password={Uri.EscapeDataString(password ?? string.Empty)}";

                return await ExecuteWithNetworkTrackingAsync(async () =>
                {
                    using var cts = new CancellationTokenSource();
                    using var response = await _httpClient.GetAsync(url, cts.Token);
                    string responseBody = await response.Content.ReadAsStringAsync(cts.Token);

                    if (!response.IsSuccessStatusCode)
                    {
                        throw new HttpRequestException($"PowerLogin failed with status {(int)response.StatusCode}.");
                    }

                    return responseBody;
                });
            }
            catch (Exception ex)
            {
                string msg = $"[ApiServices.PowerLoginAsync] {ex}";
                Console.WriteLine(msg);
                System.Diagnostics.Debug.WriteLine(msg);
                throw new InvalidOperationException(FriendlyLoginErrorMessage, ex);
            }
        }

        public async Task<bool> RegisterDeviceTokenAsync(
    string empId,
    string deviceToken,
    string platform = "Android",
    CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(empId) || string.IsNullOrWhiteSpace(deviceToken))
                return false;

            string safeEmpId = Uri.EscapeDataString(empId.Trim());
            string safeToken = Uri.EscapeDataString(deviceToken.Trim());
            string safePlatform = Uri.EscapeDataString(string.IsNullOrWhiteSpace(platform) ? "Android" : platform.Trim());

            string endpoint =
                $"{BaseUrl.TrimEnd('/')}/approval/ApprovalWorkFlow/RegisterDeviceToken?EmpId={safeEmpId}&DeviceToken={safeToken}&Platform={safePlatform}";

            try
            {
                return await ExecuteWithNetworkTrackingAsync(async () =>
                {
                    using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
                    using var response = await _httpClient.SendAsync(request, ct);
                    return response.IsSuccessStatusCode;
                });
            }
            catch (Exception ex)
            {
                string msg = $"[ApiServices.RegisterDeviceTokenAsync] {ex}";
                Console.WriteLine(msg);
                System.Diagnostics.Debug.WriteLine(msg);
                return false;
            }
        }

        public async Task<bool> UnregisterDeviceTokenAsync(
            string deviceToken,
            string? empId = null,
            CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(deviceToken))
                return false;

            string safeToken = Uri.EscapeDataString(deviceToken.Trim());
            string endpoint = string.IsNullOrWhiteSpace(empId)
                ? $"{BaseUrl.TrimEnd('/')}/approval/ApprovalWorkFlow/UnregisterDeviceToken?DeviceToken={safeToken}"
                : $"{BaseUrl.TrimEnd('/')}/approval/ApprovalWorkFlow/UnregisterDeviceToken?DeviceToken={safeToken}&EmpId={Uri.EscapeDataString(empId.Trim())}";

            try
            {
                return await ExecuteWithNetworkTrackingAsync(async () =>
                {
                    using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
                    using var response = await _httpClient.SendAsync(request, ct);
                    return response.IsSuccessStatusCode;
                });
            }
            catch (Exception ex)
            {
                string msg = $"[ApiServices.UnregisterDeviceTokenAsync] {ex}";
                Console.WriteLine(msg);
                System.Diagnostics.Debug.WriteLine(msg);
                return false;
            }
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


        public async Task<List<ApprovalWorkFlowItem>> GetNonPendingApprovalWorkFlowDataAsync(
            string empId,
            string doctype,
            bool forceRefresh = false)
        {
            string cleanEmpId = empId?.Trim() ?? string.Empty;
            string normalizedDoctype = doctype?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(cleanEmpId) || string.IsNullOrWhiteSpace(normalizedDoctype))
                return new List<ApprovalWorkFlowItem>();

            if (!_nonPendingCachedEmpId.Equals(cleanEmpId, StringComparison.OrdinalIgnoreCase))
            {
                _nonPendingCachedByKey.Clear();
                _nonPendingCachedEmpId = cleanEmpId;
            }

            string cacheKey = $"{cleanEmpId}_{normalizedDoctype}_NONPENDING";

            if (!forceRefresh &&
                _nonPendingCachedByKey.TryGetValue(cacheKey, out var ramItems) &&
                ramItems.Count > 0)
            {
                return ramItems;
            }

            if (!forceRefresh)
            {
                var diskItems = await LoadFromDiskCacheAsync(cleanEmpId, $"{normalizedDoctype}_NONPENDING");
                if (diskItems.Count > 0)
                {
                    _nonPendingCachedByKey[cacheKey] = diskItems;
                    _ = RefreshNonPendingSilentlyInBackgroundAsync(cleanEmpId, normalizedDoctype, cacheKey);
                    return diskItems;
                }
            }

            if (_nonPendingInFlightByKey.TryGetValue(cacheKey, out var existingTask))
            {
                return await existingTask;
            }

            var fetchTask = FetchNonPendingFromApiAsync(cleanEmpId, normalizedDoctype, cacheKey);
            _nonPendingInFlightByKey[cacheKey] = fetchTask;

            try
            {
                return await fetchTask;
            }
            finally
            {
                _nonPendingInFlightByKey.Remove(cacheKey);
            }
        }

        private async Task RefreshNonPendingSilentlyInBackgroundAsync(string empId, string doctype, string cacheKey)
        {
            try
            {
                await FetchNonPendingFromApiAsync(empId, doctype, cacheKey);
            }
            catch (Exception ex)
            {
                string msg = $"[ApiServices.NonPendingBackgroundRefresh] doctype={doctype}, {ex}";
                Console.WriteLine(msg);
                System.Diagnostics.Debug.WriteLine(msg);
            }
        }

        private async Task<List<ApprovalWorkFlowItem>> FetchNonPendingFromApiAsync(
            string empId,
            string doctype,
            string cacheKey)
        {
            string endpoint =
                $"{BaseUrl.TrimEnd('/')}/approval/ApprovalWorkFlow/GetApprovalData_App_NON_Pending?EmpId={Uri.EscapeDataString(empId.Trim())}&DocType={Uri.EscapeDataString(doctype.Trim())}";

            try
            {
                using var cts = new CancellationTokenSource();
                string rawBody = string.Empty;
                const int maxAttempts = 3;

                for (int attempt = 1; attempt <= maxAttempts; attempt++)
                {
                    try
                    {
                        rawBody = await ExecuteWithNetworkTrackingAsync(async () =>
                        {
                            using HttpResponseMessage response = await _httpClient.GetAsync(endpoint, cts.Token);
                            string body = await response.Content.ReadAsStringAsync(cts.Token);

                            if (!response.IsSuccessStatusCode)
                            {
                                string statusMsg = $"[ApiServices.FetchNonPending] HTTP {(int)response.StatusCode} ({response.ReasonPhrase}) for doctype={doctype}, empId={empId}. Body: {TruncateForLog(body)}";
                                Console.WriteLine(statusMsg);
                                System.Diagnostics.Debug.WriteLine(statusMsg);
                                throw new HttpRequestException($"Non-pending approval API failed with status {(int)response.StatusCode}.");
                            }

                            return body;
                        });
                        break;
                    }
                    catch when (attempt < maxAttempts && !cts.IsCancellationRequested)
                    {
                        await Task.Delay(attempt * 450, cts.Token);
                    }
                }

                string trimmedBody = rawBody?.Trim() ?? string.Empty;

                if (string.IsNullOrWhiteSpace(trimmedBody) ||
                    trimmedBody.Equals("[]", StringComparison.Ordinal) ||
                    trimmedBody.Equals("{}", StringComparison.Ordinal) ||
                    trimmedBody.Equals("null", StringComparison.OrdinalIgnoreCase))
                {
                    var emptyList = new List<ApprovalWorkFlowItem>();
                    _nonPendingCachedByKey[cacheKey] = emptyList;
                    _ = SaveToDiskCacheAsync(empId, $"{doctype}_NONPENDING", emptyList);
                    return emptyList;
                }

                List<ApprovalWorkFlowItem> items = await Task.Run(() =>
                {
                    using JsonDocument doc = JsonDocument.Parse(trimmedBody);
                    List<ApprovalWorkFlowItem> parsed = ParseApprovalItems(doc.RootElement, SafeJsonOptions);

                    if (parsed.Count == 0)
                        return new List<ApprovalWorkFlowItem>();

                    var validItems = new List<ApprovalWorkFlowItem>(parsed.Count);
                    foreach (var item in parsed)
                    {
                        if (item == null)
                            continue;

                        if (item.DocNo != "N/A" || item.RequestId.HasValue || item.Id.HasValue)
                        {
                            _ = item.SearchIndex;
                            validItems.Add(item);
                        }
                    }

                    return validItems;
                });

                _nonPendingCachedByKey[cacheKey] = items;
                _ = SaveToDiskCacheAsync(empId, $"{doctype}_NONPENDING", items);

                return items;
            }
            catch (Exception ex)
            {
                string errMsg = $"[ApiServices.FetchNonPendingFromApiAsync] doctype={doctype}, empId={empId} => {ex}";
                Console.WriteLine(errMsg);
                System.Diagnostics.Debug.WriteLine(errMsg);
                throw new InvalidOperationException(FriendlyLoadErrorMessage, ex);
            }
        }


        public async Task<List<ApprovalCountItem>> GetEmployeeApprovalCountAsync(
            string empId,
            CancellationToken ct = default)
        {
            string cleanEmpId = empId?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(cleanEmpId))
                return new List<ApprovalCountItem>();

            string endpoint =
                $"{BaseUrl.TrimEnd('/')}/approval/ApprovalWorkFlow/GetEmployeeApprovalCount?EmpId={Uri.EscapeDataString(cleanEmpId)}";

            try
            {
                string rawBody = await ExecuteWithNetworkTrackingAsync(async () =>
                {
                    using HttpResponseMessage response = await _httpClient.GetAsync(endpoint, ct);
                    string body = await response.Content.ReadAsStringAsync(ct);

                    if (!response.IsSuccessStatusCode)
                    {
                        string statusMsg = $"[ApiServices.GetEmployeeApprovalCountAsync] HTTP {(int)response.StatusCode} for empId={cleanEmpId}. Body: {TruncateForLog(body)}";
                        Console.WriteLine(statusMsg);
                        System.Diagnostics.Debug.WriteLine(statusMsg);
                        throw new HttpRequestException($"Approval count API failed with status {(int)response.StatusCode}.");
                    }

                    return body;
                });

                string trimmed = rawBody?.Trim() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(trimmed) ||
                    trimmed.Equals("null", StringComparison.OrdinalIgnoreCase))
                {
                    return new List<ApprovalCountItem>();
                }

                ApprovalCountResponse? payload = JsonSerializer.Deserialize<ApprovalCountResponse>(trimmed, SafeJsonOptions);
                return payload?.Data ?? new List<ApprovalCountItem>();
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                string errMsg = $"[ApiServices.GetEmployeeApprovalCountAsync] empId={cleanEmpId} => {ex}";
                Console.WriteLine(errMsg);
                System.Diagnostics.Debug.WriteLine(errMsg);
                throw new InvalidOperationException(FriendlyLoadErrorMessage, ex);
            }
        }


        public async Task<List<RecentActivityItem>> GetEmployeeRecentActivityAsync(
    string empId,
    CancellationToken cancellationToken = default)
        {
            string cleanEmpId = empId?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(cleanEmpId))
                return new List<RecentActivityItem>();

            string endpoint =
                $"{BaseUrl.TrimEnd('/')}/approval/ApprovalWorkFlow/GetEmployeeRecentActivity?EmpId={Uri.EscapeDataString(cleanEmpId)}";

            string rawBody = await ExecuteWithNetworkTrackingAsync(async () =>
            {
                using HttpResponseMessage response = await _httpClient.GetAsync(endpoint, cancellationToken);
                string body = await response.Content.ReadAsStringAsync(cancellationToken);

                if (!response.IsSuccessStatusCode)
                {
                    throw new HttpRequestException(
                        $"Recent activity API failed with status {(int)response.StatusCode}: {TruncateForLog(body)}");
                }

                return body;
            });

            if (string.IsNullOrWhiteSpace(rawBody))
                return new List<RecentActivityItem>();

            using JsonDocument doc = JsonDocument.Parse(rawBody);
            JsonElement root = doc.RootElement;

            if (root.TryGetProperty("success", out var successProp) &&
                successProp.ValueKind == JsonValueKind.False)
            {
                return new List<RecentActivityItem>();
            }

            if (!root.TryGetProperty("data", out var dataProp) ||
                dataProp.ValueKind != JsonValueKind.Array)
            {
                return new List<RecentActivityItem>();
            }

            var result = new List<RecentActivityItem>();

            foreach (var element in dataProp.EnumerateArray())
            {
                if (element.ValueKind != JsonValueKind.Object)
                    continue;

                string statusUpdateRaw = GetRecentActivityString(element, "StatusUpdateTime");
                string createdDateRaw = GetRecentActivityString(element, "CreatedDate");

                DateTime parsedDate = DateTime.Now;
                if (!string.IsNullOrWhiteSpace(statusUpdateRaw) && DateTime.TryParse(statusUpdateRaw, out var updDt))
                    parsedDate = updDt;
                else if (!string.IsNullOrWhiteSpace(createdDateRaw) && DateTime.TryParse(createdDateRaw, out var crtDt))
                    parsedDate = crtDt;

                result.Add(new RecentActivityItem
                {
                    Doctype = GetRecentActivityString(element, "DocType"),
                    DocNo = GetRecentActivityString(element, "Documentno"),
                    Title = GetRecentActivityString(element, "Heading"),
                    ActionStatus = GetRecentActivityString(element, "Status"),
                    Remarks = GetRecentActivityString(element, "Remarks"),
                    AccessFolder = GetRecentActivityString(element, "AccessFolder"),
                    ActionDateTime = parsedDate
                });
            }

            return result
                .OrderByDescending(x => x.ActionDateTime)
                .ToList();
        }

        private static string GetRecentActivityString(JsonElement obj, string propertyName)
        {
            if (!obj.TryGetProperty(propertyName, out var prop) ||
                prop.ValueKind == JsonValueKind.Null ||
                prop.ValueKind == JsonValueKind.Undefined)
            {
                return string.Empty;
            }

            return prop.ValueKind == JsonValueKind.String
                ? prop.GetString()?.Trim() ?? string.Empty
                : prop.ToString().Trim();
        }


        public sealed class ApprovalWorkflowUpdateResult
        {
            public bool Success { get; set; }
            public bool Warning { get; set; }
            public string Message { get; set; } = string.Empty;
        }

        public async Task<ApprovalWorkflowUpdateResult> ApprovalUpdateAsync(
            string token,
            string remarks,
            string command,
            string employeeId,
            string timeValue,
            CancellationToken cancellationToken = default)
        {
            string normalizedCommand = command?.Trim().ToUpperInvariant() switch
            {
                "REJECT" => "Reject",
                "RETURN" => "Return",
                _ => "Approve"
            };

            string safeTime = FormatTimeSpanParam(timeValue);

            string url =
                $"{BaseUrl.TrimEnd('/')}/approval/ApprovalWorkFlow/ApprovalUpdate" +
                $"?Token={Uri.EscapeDataString(token ?? string.Empty)}" +
                $"&Remarks={Uri.EscapeDataString(remarks ?? string.Empty)}" +
                $"&Command={Uri.EscapeDataString(normalizedCommand)}" +
                $"&Employee={Uri.EscapeDataString(employeeId ?? string.Empty)}" +
                $"&Time={Uri.EscapeDataString(safeTime)}";

            System.Diagnostics.Debug.WriteLine($"[ApprovalUpdateAsync] POST URL => {url}");

            try
            {
                string rawBody = await ExecuteWithNetworkTrackingAsync(async () =>
                {
                    using var request = new HttpRequestMessage(HttpMethod.Post, url);
                    using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
                    string body = await response.Content.ReadAsStringAsync(cancellationToken);

                    if (!response.IsSuccessStatusCode)
                    {
                        System.Diagnostics.Debug.WriteLine($"[ApprovalUpdateAsync] HTTP {(int)response.StatusCode} Body => {body}");
                        throw new HttpRequestException($"ApprovalUpdate failed with status {(int)response.StatusCode}.");
                    }

                    return body;
                });

                using JsonDocument doc = JsonDocument.Parse(rawBody);
                var root = doc.RootElement;

                bool success = TryGetBoolCaseInsensitive(root, "success");
                bool warning = TryGetBoolCaseInsensitive(root, "Warning");
                string message = TryGetStringCaseInsensitive(root, "message");

                return new ApprovalWorkflowUpdateResult
                {
                    Success = success,
                    Warning = warning,
                    Message = message
                };
            }
            catch (Exception ex)
            {
                string msg = $"[ApiServices.ApprovalUpdateAsync] {ex}";
                Console.WriteLine(msg);
                System.Diagnostics.Debug.WriteLine(msg);
                throw new InvalidOperationException(FriendlyActionErrorMessage, ex);
            }
        }

        private static string FormatTimeSpanParam(string? rawDuration)
        {
            TimeSpan maxSqlTime = new(23, 59, 59);
            TimeSpan result = TimeSpan.Zero;

            if (!string.IsNullOrWhiteSpace(rawDuration) &&
                !string.Equals(rawDuration.Trim(), "N/A", StringComparison.OrdinalIgnoreCase))
            {
                string cleaned = rawDuration.Trim();

                if (TimeSpan.TryParse(cleaned, out TimeSpan parsedTs))
                {
                    result = parsedTs;
                }
                else if (int.TryParse(cleaned, out int seconds) && seconds >= 0)
                {
                    result = TimeSpan.FromSeconds(seconds);
                }
            }

            if (result < TimeSpan.Zero)
                result = TimeSpan.Zero;

            if (result > maxSqlTime)
                result = maxSqlTime;

            return result.ToString(@"hh\:mm\:ss");
        }


        private static bool TryGetBoolCaseInsensitive(JsonElement obj, string propName)
        {
            foreach (var prop in obj.EnumerateObject())
            {
                if (string.Equals(prop.Name, propName, StringComparison.OrdinalIgnoreCase))
                    return prop.Value.ValueKind == JsonValueKind.True;
            }
            return false;
        }

        private static string TryGetStringCaseInsensitive(JsonElement obj, string propName)
        {
            foreach (var prop in obj.EnumerateObject())
            {
                if (string.Equals(prop.Name, propName, StringComparison.OrdinalIgnoreCase))
                {
                    return prop.Value.ValueKind == JsonValueKind.String
                        ? prop.Value.GetString() ?? string.Empty
                        : prop.Value.ToString();
                }
            }
            return string.Empty;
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