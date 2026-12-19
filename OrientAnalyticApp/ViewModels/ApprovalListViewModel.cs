using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OrientAnalyticApp.Models;
using OrientAnalyticApp.Services;

namespace OrientAnalyticApp.ViewModels;

[QueryProperty(nameof(Doctype), "doctype")]
[QueryProperty(nameof(DocNo), "docno")]
public partial class ApprovalListViewModel : ObservableObject
{
    private readonly ApiServices _apiServices;
    private readonly ISessionService _sessionService;

    private const int PageSize = 35;
    private List<ApprovalWorkFlowItem> _allDoctypeItems = new();
    private List<ApprovalWorkFlowItem> _currentMatchedItems = new();
    private CancellationTokenSource? _searchCts;
    private CancellationTokenSource? _loadCts;
    private int _loadGeneration;
    private bool _isLoadingMore;
    private bool _isFetchInProgress;
    private string? _pendingTargetDocNo;
    public static bool NeedsApprovalTabsRefresh { get; set; }

    [ObservableProperty]
    private string _doctype = string.Empty;

    [ObservableProperty]
    private string _docNo = string.Empty;

    [ObservableProperty]
    private string _pageTitle = "Approvals";

    [ObservableProperty]
    private string _queueSubtitle = "Approval Queue";

    [ObservableProperty]
    private string _listHeaderLabel = "APPROVAL LIST";

    [ObservableProperty]
    private string _documentHeaderTitle = "APPROVAL DOCUMENT";

    [ObservableProperty]
    private string _countBadgeText = "0 Items";

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private string _actionRemarks = string.Empty;

    [ObservableProperty]
    private bool _isActionSubmitting;

    private bool _isRopSelected;
    public bool IsRopSelected
    {
        get => _isRopSelected;
        set
        {
            if (SetProperty(ref _isRopSelected, value))
                NotifyActionVisibility();
        }
    }

    private bool _hasRopReport = true;
    public bool HasRopReport
    {
        get => _hasRopReport;
        set
        {
            if (SetProperty(ref _hasRopReport, value))
                NotifyActionVisibility();
        }
    }

    public int CurrentSequence => SelectedItem?.Sequence ?? 0;

    public bool IsReportConditionMet => !IsRopSelected || HasRopReport;

    public bool CanShowRejectAction
    {
        get
        {
            if (SelectedItem is null || !SelectedItem.IsPending)
                return false;

            if (!IsRopSelected)
                return true;

            return HasRopReport && CurrentSequence == 1;
        }
    }

    public bool CanShowApproveAction
    {
        get
        {
            if (SelectedItem is null || !SelectedItem.IsPending)
                return false;

            if (!IsRopSelected)
                return true;

            return HasRopReport && CurrentSequence >= 2;
        }
    }

    private bool _isNonPendingTab;
    public bool IsNonPendingTab
    {
        get => _isNonPendingTab;
        set
        {
            if (SetProperty(ref _isNonPendingTab, value))
            {
                OnPropertyChanged(nameof(IsPendingTab));
                NotifyActionVisibility();
            }
        }
    }

    public bool IsPendingTab => !IsNonPendingTab;

    private string _selectedStatusFilter = "All";
    public string SelectedStatusFilter
    {
        get => _selectedStatusFilter;
        set
        {
            if (SetProperty(ref _selectedStatusFilter, value))
            {
                OnPropertyChanged(nameof(IsFilterApproved));
                OnPropertyChanged(nameof(IsFilterRejected));
            }
        }
    }

    public bool IsFilterApproved => string.Equals(SelectedStatusFilter, "Approved", StringComparison.OrdinalIgnoreCase);
    public bool IsFilterRejected => string.Equals(SelectedStatusFilter, "Rejected", StringComparison.OrdinalIgnoreCase);

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private bool _isEmpty;

    [ObservableProperty]
    private string _emptyMessage = "No data found";

    [ObservableProperty]
    private ApprovalWorkFlowItem? _selectedItem;

    [ObservableProperty]
    private bool _isDetailsModalVisible;

    [ObservableProperty]
    private bool _isDocumentPreviewVisible;

    [ObservableProperty]
    private bool _isRefreshing;

    [ObservableProperty]
    private bool _isOpeningDetails;

    public bool HasPendingTargetDoc =>
        !string.IsNullOrWhiteSpace(_pendingTargetDocNo) ||
        !string.IsNullOrWhiteSpace(DocNo) ||
        !string.IsNullOrWhiteSpace(ApprovalNotificationState.PendingNavigationDocNo);

    public ObservableCollection<ApprovalWorkFlowItem> FilteredItems { get; } = new();

    public ApprovalListViewModel(ApiServices apiServices, ISessionService sessionService)
    {
        _apiServices = apiServices;
        _sessionService = sessionService;
    }

    public void SetRopReportState(bool isRop, bool hasReport)
    {
        IsRopSelected = isRop;
        HasRopReport = !isRop || hasReport;
        NotifyActionVisibility();
    }

    private void NotifyActionVisibility()
    {
        OnPropertyChanged(nameof(CurrentSequence));
        OnPropertyChanged(nameof(IsReportConditionMet));
        OnPropertyChanged(nameof(CanShowRejectAction));
        OnPropertyChanged(nameof(CanShowApproveAction));
        OnPropertyChanged(nameof(CanShowApproveButton));
        OnPropertyChanged(nameof(CanShowRejectButton));
    }

    partial void OnDocNoChanged(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return;

        _pendingTargetDocNo = value.Trim();

        if (!string.IsNullOrWhiteSpace(Doctype))
        {
            _ = TryOpenPendingTargetDocAsync();
        }
    }

    partial void OnDoctypeChanged(string value)
    {
        if (string.IsNullOrWhiteSpace(_pendingTargetDocNo) &&
            !string.IsNullOrWhiteSpace(ApprovalNotificationState.PendingNavigationDocNo))
        {
            _pendingTargetDocNo = ApprovalNotificationState.PendingNavigationDocNo.Trim();
            ApprovalNotificationState.PendingNavigationDocNo = null;
        }

        string code = value?.Trim().ToUpperInvariant() ?? string.Empty;

        PageTitle = code switch
        {
            "PR" => "Purchase Requisitions",
            "PO" => "Purchase Orders",
            "ROP" => "Request for Payment",
            "TRAVEL" => "Travel Requests",
            "GATEPASS" or "GATE PASS" => "Gate Pass Requests",
            "LEAVEREQUEST" or "LEAVE REQUEST" or "LEAVE" => "Leave Requests",
            "PAYMENT" => "Payment Requests",
            _ => string.IsNullOrWhiteSpace(value) ? "Approvals" : $"{value} Approvals"
        };

        IsNonPendingTab = false;
        SelectedStatusFilter = "All";
        UpdateLabelsForTab();
        NotifyActionVisibility();
        EmptyMessage = "No data found";

        string incomingDocNo = !string.IsNullOrWhiteSpace(_pendingTargetDocNo)
            ? _pendingTargetDocNo
            : (!string.IsNullOrWhiteSpace(DocNo)
                ? DocNo
                : (ApprovalNotificationState.PendingNavigationDocNo ?? string.Empty));

        if (!string.IsNullOrWhiteSpace(incomingDocNo))
        {
            _pendingTargetDocNo = incomingDocNo.Trim();
            ApprovalNotificationState.PendingNavigationDocNo = null;
        }

        bool hasTargetDoc = !string.IsNullOrWhiteSpace(_pendingTargetDocNo);
        _ = LoadDataAndOpenTargetAsync(forceRefresh: hasTargetDoc);
    }

    private void UpdateLabelsForTab()
    {
        string docLabel = string.IsNullOrWhiteSpace(Doctype) ? "Approval" : Doctype;
        string upperDoc = string.IsNullOrWhiteSpace(Doctype) ? "APPROVAL" : Doctype.ToUpperInvariant();

        if (IsNonPendingTab)
        {
            QueueSubtitle = $"{docLabel} Non-Pending History";
            ListHeaderLabel = $"{upperDoc} NON-PENDING LIST";
        }
        else
        {
            QueueSubtitle = $"{docLabel} Approval Queue";
            ListHeaderLabel = $"{upperDoc} PENDING LIST";
        }

        DocumentHeaderTitle = $"{upperDoc} DOCUMENT";
    }

    private void CancelActiveLoad()
    {
        _loadGeneration++;
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        _loadCts = null;
        IsRefreshing = false;
    }

    [RelayCommand]
    private async Task SelectPendingTabAsync()
    {
        if (!IsNonPendingTab && !_isFetchInProgress && _allDoctypeItems.Count > 0)
            return;

        CancelActiveLoad();
        IsNonPendingTab = false;
        SelectedStatusFilter = "All";
        UpdateLabelsForTab();
        await LoadDataAsync(forceRefresh: false);
    }

    [RelayCommand]
    private async Task SelectNonPendingTabAsync()
    {
        if (IsNonPendingTab && !_isFetchInProgress && _allDoctypeItems.Count > 0)
            return;

        CancelActiveLoad();
        IsNonPendingTab = true;
        SelectedStatusFilter = "All";
        UpdateLabelsForTab();
        await LoadDataAsync(forceRefresh: false);
    }

    private async Task LoadDataAndOpenTargetAsync(bool forceRefresh)
    {
        await LoadDataAsync(forceRefresh);
        await TryOpenPendingTargetDocAsync();
    }

    private async Task TryOpenPendingTargetDocAsync()
    {
        string target = !string.IsNullOrWhiteSpace(_pendingTargetDocNo)
            ? _pendingTargetDocNo.Trim()
            : (DocNo?.Trim() ?? string.Empty);

        if (string.IsNullOrWhiteSpace(target))
            return;

        int guard = 0;
        while ((IsLoading || _isFetchInProgress) && guard++ < 80)
        {
            await Task.Delay(50);
        }

        var match = FindDocByNo(target);

        if (match is null)
        {
            await LoadDataAsync(forceRefresh: true);

            int retryGuard = 0;
            while ((IsLoading || _isFetchInProgress) && retryGuard++ < 80)
            {
                await Task.Delay(50);
            }

            match = FindDocByNo(target);
        }

        if (match is null)
            return;

        _pendingTargetDocNo = null;
        DocNo = string.Empty;

        await OpenDetailsAsync(match);
    }

    private ApprovalWorkFlowItem? FindDocByNo(string targetDocNo)
    {
        string cleanTarget = targetDocNo.Trim();

        bool Matches(ApprovalWorkFlowItem x) =>
            string.Equals(x.DocNo?.Trim(), cleanTarget, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(x.DisplayDocIdentifier?.Trim(), cleanTarget, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(x.Token?.Trim(), cleanTarget, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(x.RequestId?.ToString(), cleanTarget, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(x.Id?.ToString(), cleanTarget, StringComparison.OrdinalIgnoreCase);

        return _allDoctypeItems.FirstOrDefault(Matches)
               ?? FilteredItems.FirstOrDefault(Matches);
    }

    partial void OnSearchTextChanged(string value)
    {
        _searchCts?.Cancel();
        _searchCts?.Dispose();
        _searchCts = new CancellationTokenSource();
        var token = _searchCts.Token;

        _ = DebouncedSearchAsync(value, token);
    }

    private async Task DebouncedSearchAsync(string queryText, CancellationToken token)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(queryText))
                await Task.Delay(250, token);

            if (token.IsCancellationRequested)
                return;

            await ApplySearchFilterAsync(queryText, token);
        }
        catch (TaskCanceledException)
        {
            // Superseded by newer keystroke
        }
    }

    [RelayCommand]
    private async Task GoBackAsync()
    {
        await Shell.Current.GoToAsync("..");
    }

    [RelayCommand]
    private async Task OpenDetailsAsync(ApprovalWorkFlowItem? item)
    {
        if (item is null || IsOpeningDetails)
            return;

        try
        {
            IsOpeningDetails = true;
            await Task.Yield();

            SelectedItem = item;
            ActionRemarks = string.Empty;
            IsDocumentPreviewVisible = false;
            IsDetailsModalVisible = true;

            await Task.Delay(50);
        }
        finally
        {
            IsOpeningDetails = false;
        }
    }

    [RelayCommand]
    private void CloseModal()
    {
        IsDetailsModalVisible = false;
        ActionRemarks = string.Empty;
    }

    [RelayCommand]
    private void OpenPdf()
    {
        if (SelectedItem is null)
            return;

        IsDocumentPreviewVisible = true;
    }

    [RelayCommand]
    private void CloseDocumentPreview()
    {
        IsDocumentPreviewVisible = false;
    }

    [RelayCommand]
    private async Task ApproveAsync()
    {
        await SubmitApprovalDecisionAsync("Approve");
    }

    [RelayCommand]
    private async Task RejectAsync()
    {
        await SubmitApprovalDecisionAsync("Reject");
    }

    private async Task SubmitApprovalDecisionAsync(string command)
    {
        if (SelectedItem is null || IsActionSubmitting)
            return;

        string normalizedCommand = command?.Trim().ToUpperInvariant() switch
        {
            "REJECT" => "Reject",
            "RETURN" => "Return",
            _ => "Approve"
        };

        string remarks = ActionRemarks?.Trim() ?? string.Empty;
        if (normalizedCommand is "Reject" or "Return" && string.IsNullOrWhiteSpace(remarks))
        {
            await Shell.Current.DisplayAlert(
                "Remarks Required",
                $"Please enter remarks before {normalizedCommand.ToLowerInvariant()}ing a request.",
                "OK");
            return;
        }

        string token = string.IsNullOrWhiteSpace(SelectedItem.Token) ||
                       string.Equals(SelectedItem.Token.Trim(), "N/A", StringComparison.OrdinalIgnoreCase)
            ? string.Empty
            : SelectedItem.Token.Trim();

        string employeeId = _sessionService.UserId?.Trim() ?? string.Empty;

        string timeValue = string.IsNullOrWhiteSpace(SelectedItem.Duration) ||
                           string.Equals(SelectedItem.Duration.Trim(), "N/A", StringComparison.OrdinalIgnoreCase)
            ? string.Empty
            : SelectedItem.Duration.Trim();

        try
        {
            IsActionSubmitting = true;

            var result = await _apiServices.ApprovalUpdateAsync(
                token: token,
                remarks: remarks,
                command: normalizedCommand,
                employeeId: employeeId,
                timeValue: timeValue);

            if (result.Warning)
            {
                await Shell.Current.DisplayAlert(
                    "Not Authorized",
                    string.IsNullOrWhiteSpace(result.Message)
                        ? "You are not authorized to perform this action."
                        : result.Message,
                    "OK");
                return;
            }

            if (!result.Success)
            {
                await Shell.Current.DisplayAlert(
                    "Action Failed",
                    string.IsNullOrWhiteSpace(result.Message)
                        ? "Unable to update approval status."
                        : result.Message,
                    "OK");
                return;
            }

            string successTitle = normalizedCommand switch
            {
                "Reject" => "Rejected",
                "Return" => "Returned",
                _ => "Approved"
            };

            string defaultMsg = normalizedCommand switch
            {
                "Reject" => "Request Rejected Successfully.",
                "Return" => "Request Returned Successfully.",
                _ => "Request Approved Successfully!"
            };

            NeedsApprovalTabsRefresh = true;
            ActionRemarks = string.Empty;
            IsDocumentPreviewVisible = false;
            IsDetailsModalVisible = false;
            SelectedItem = null;

            await Shell.Current.DisplayAlert(
                successTitle,
                string.IsNullOrWhiteSpace(result.Message) ? defaultMsg : result.Message,
                "OK");

            await Task.Delay(500);
            await LoadDataAsync(forceRefresh: true);
        }
        catch (Exception ex)
        {
            string rootReason = ex.InnerException?.Message ?? ex.Message;

            await Shell.Current.DisplayAlert(
                "Update Error",
                rootReason,
                "OK");
        }
        finally
        {
            IsActionSubmitting = false;
        }
    }

    private bool IsRequestCurrent(int generation, CancellationToken ct, bool requestNonPending, string requestDoctype)
    {
        if (ct.IsCancellationRequested || generation != _loadGeneration)
            return false;

        if (requestNonPending != IsNonPendingTab)
            return false;

        string currentDoctype = Doctype?.Trim() ?? string.Empty;
        return string.Equals(requestDoctype, currentDoctype, StringComparison.OrdinalIgnoreCase);
    }

    public async Task LoadDataAsync(bool forceRefresh = false)
    {
        _searchCts?.Cancel();

        int generation = ++_loadGeneration;
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        var cts = new CancellationTokenSource();
        _loadCts = cts;
        var ct = cts.Token;

        _isFetchInProgress = true;
        bool shouldForce = forceRefresh;
        bool fetchNonPending = IsNonPendingTab;
        string targetDoctype = Doctype?.Trim() ?? string.Empty;

        try
        {
            while (true)
            {
                if (!IsRequestCurrent(generation, ct, fetchNonPending, targetDoctype))
                    return;

                try
                {
                    IsLoading = true;
                    IsEmpty = false;

                    string empId = _sessionService.UserId?.Trim() ?? string.Empty;

                    var records = fetchNonPending
                        ? await _apiServices.GetNonPendingApprovalWorkFlowDataAsync(
                            empId,
                            doctype: targetDoctype,
                            forceRefresh: shouldForce)
                        : await _apiServices.GetApprovalWorkFlowDataAsync(
                            empId,
                            doctype: targetDoctype,
                            forceRefresh: shouldForce);

                    if (!IsRequestCurrent(generation, ct, fetchNonPending, targetDoctype))
                        return;

                    _allDoctypeItems = string.IsNullOrWhiteSpace(targetDoctype)
                        ? records
                        : records
                            .Where(x => string.IsNullOrWhiteSpace(x.Doctype) ||
                                        x.Doctype.Trim().Equals(targetDoctype, StringComparison.OrdinalIgnoreCase))
                            .ToList();

                    await ApplySearchFilterAsync(SearchText, ct);

                    if (!IsRequestCurrent(generation, ct, fetchNonPending, targetDoctype))
                        return;

                    break;
                }
                catch (OperationCanceledException) when (!IsRequestCurrent(generation, ct, fetchNonPending, targetDoctype))
                {
                    return;
                }
                catch
                {
                    if (!IsRequestCurrent(generation, ct, fetchNonPending, targetDoctype))
                        return;

                    _allDoctypeItems.Clear();
                    _currentMatchedItems.Clear();
                    FilteredItems.Clear();
                    IsEmpty = true;
                    EmptyMessage = "Something went wrong. Pull down or tap Reload to try again.";
                    UpdateBadgeCount();

                    IsLoading = false;
                    IsRefreshing = false;

                    bool reload = false;
                    if (Shell.Current is not null && IsRequestCurrent(generation, ct, fetchNonPending, targetDoctype))
                    {
                        reload = await Shell.Current.DisplayAlert(
                            "Unable to Load",
                            "Something went wrong while loading records. Please reload and try again.",
                            "Reload",
                            "Close");
                    }

                    if (!reload || !IsRequestCurrent(generation, ct, fetchNonPending, targetDoctype))
                        break;

                    shouldForce = true;
                }
            }
        }
        finally
        {
            if (ReferenceEquals(_loadCts, cts))
            {
                _loadCts = null;
                _isFetchInProgress = false;
                IsLoading = false;
                IsRefreshing = false;
            }
            cts.Dispose();
        }
    }

    [RelayCommand]
    private async Task SelectStatusFilterAsync(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
            return;

        string targetFilter = status.Trim();

        SelectedStatusFilter = string.Equals(SelectedStatusFilter, targetFilter, StringComparison.OrdinalIgnoreCase)
            ? "All"
            : targetFilter;

        await ApplySearchFilterAsync(SearchText, CancellationToken.None);
    }

    private static bool MatchesStatusFilter(ApprovalWorkFlowItem item, string statusFilter)
    {
        if (string.IsNullOrWhiteSpace(statusFilter) ||
            string.Equals(statusFilter, "All", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        string status = item.Status?.Trim() ?? string.Empty;

        if (string.Equals(statusFilter, "Approved", StringComparison.OrdinalIgnoreCase))
        {
            return status.Equals("APPROVE", StringComparison.OrdinalIgnoreCase) ||
                   status.Equals("APPROVED", StringComparison.OrdinalIgnoreCase);
        }

        if (string.Equals(statusFilter, "Rejected", StringComparison.OrdinalIgnoreCase))
        {
            return status.Equals("REJECT", StringComparison.OrdinalIgnoreCase) ||
                   status.Equals("REJECTED", StringComparison.OrdinalIgnoreCase);
        }

        return true;
    }

    private async Task ApplySearchFilterAsync(string? rawSearch, CancellationToken token)
    {
        var sourceList = _allDoctypeItems;
        string term = rawSearch?.Trim().ToLowerInvariant() ?? string.Empty;
        string activeStatusFilter = IsNonPendingTab ? SelectedStatusFilter : "All";

        List<ApprovalWorkFlowItem> matched = await Task.Run(() =>
        {
            return sourceList
                .Where(x =>
                    MatchesStatusFilter(x, activeStatusFilter) &&
                    (string.IsNullOrEmpty(term) || x.SearchIndex.Contains(term, StringComparison.Ordinal)))
                .ToList();
        }, token);

        if (token.IsCancellationRequested)
            return;

        _currentMatchedItems = matched;

        FilteredItems.Clear();
        int initialCount = Math.Min(PageSize, _currentMatchedItems.Count);
        for (int i = 0; i < initialCount; i++)
        {
            FilteredItems.Add(_currentMatchedItems[i]);
        }

        IsEmpty = _currentMatchedItems.Count == 0;
        EmptyMessage = "No data found";
        UpdateBadgeCount();
    }

    [RelayCommand]
    private void LoadMoreItems()
    {
        if (_isLoadingMore || FilteredItems.Count >= _currentMatchedItems.Count)
            return;

        try
        {
            _isLoadingMore = true;
            int startIndex = FilteredItems.Count;
            int endIndex = Math.Min(startIndex + PageSize, _currentMatchedItems.Count);

            for (int i = startIndex; i < endIndex; i++)
            {
                FilteredItems.Add(_currentMatchedItems[i]);
            }
        }
        finally
        {
            _isLoadingMore = false;
        }
    }

    private void UpdateBadgeCount()
    {
        string label = string.IsNullOrWhiteSpace(Doctype) ? "Items" : $"{Doctype}s";
        CountBadgeText = $"{_currentMatchedItems.Count} {label}";
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        IsRefreshing = true;
        try
        {
            await LoadDataAsync(forceRefresh: true);
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    [RelayCommand]
    private async Task OpenAccessFolderAsync()
    {
        if (SelectedItem is null)
            return;

        var rawUrl = SelectedItem.AccessFolder?.Trim();

        if (!SelectedItem.HasAccessFolder ||
            string.IsNullOrWhiteSpace(rawUrl) ||
            !Uri.TryCreate(rawUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            await Shell.Current.DisplayAlert(
                "No Document",
                "Supporting document link is not available for this request.",
                "OK");
            return;
        }

        try
        {
            bool opened = await Launcher.Default.OpenAsync(uri);
            if (!opened)
            {
                await Browser.Default.OpenAsync(uri, BrowserLaunchMode.SystemPreferred);
            }
        }
        catch
        {
            try
            {
                await Browser.Default.OpenAsync(uri, BrowserLaunchMode.SystemPreferred);
            }
            catch
            {
                await Shell.Current.DisplayAlert("Error", "Unable to open the link right now. Please try again.", "OK");
            }
        }
    }

    private bool IsRopContext
    {
        get
        {
            string vmDoctype = Doctype?.Trim().ToUpperInvariant() ?? string.Empty;
            string itemDoctype = SelectedItem?.Doctype?.Trim().ToUpperInvariant() ?? string.Empty;
            return vmDoctype is "ROP" or "RELEASEOFPAYMENT" || itemDoctype is "ROP" or "RELEASEOFPAYMENT";
        }
    }

    public bool CanShowApproveButton => CanShowApproveAction;

    public bool CanShowRejectButton => CanShowRejectAction;

    partial void OnSelectedItemChanged(ApprovalWorkFlowItem? value)
    {
        IsRopSelected = IsRopContext;
        HasRopReport = true;
        NotifyActionVisibility();
    }
}
