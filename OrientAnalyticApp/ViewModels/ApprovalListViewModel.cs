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
    private bool _isLoadingMore;
    private bool _isFetchInProgress;
    private string? _pendingTargetDocNo;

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

    public ObservableCollection<ApprovalWorkFlowItem> FilteredItems { get; } = new();

    public ApprovalListViewModel(ApiServices apiServices, ISessionService sessionService)
    {
        _apiServices = apiServices;
        _sessionService = sessionService;
    }

    partial void OnDocNoChanged(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return;

        _pendingTargetDocNo = value.Trim();

        if (!string.IsNullOrWhiteSpace(Doctype) && !IsLoading && _allDoctypeItems.Count > 0)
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

        QueueSubtitle = $"{(string.IsNullOrWhiteSpace(value) ? "Approval" : value)} Approval Queue";
        ListHeaderLabel = $"{(string.IsNullOrWhiteSpace(value) ? "APPROVAL" : value.ToUpperInvariant())} LIST";
        DocumentHeaderTitle = $"{(string.IsNullOrWhiteSpace(value) ? "APPROVAL" : value.ToUpperInvariant())} DOCUMENT";
        EmptyMessage = "No data found";

        bool hasTargetDoc = !string.IsNullOrWhiteSpace(_pendingTargetDocNo);
        _ = LoadDataAndOpenTargetAsync(forceRefresh: hasTargetDoc);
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

        if (string.IsNullOrWhiteSpace(target) || IsLoading)
            return;

        var match = _allDoctypeItems.FirstOrDefault(x =>
            string.Equals(x.DocNo?.Trim(), target, StringComparison.OrdinalIgnoreCase))
            ?? FilteredItems.FirstOrDefault(x =>
                string.Equals(x.DocNo?.Trim(), target, StringComparison.OrdinalIgnoreCase));

        if (match is null)
            return;

        _pendingTargetDocNo = null;
        DocNo = string.Empty;

        await OpenDetailsAsync(match);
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
        if (SelectedItem == null) return;
        IsDetailsModalVisible = false;
        await Shell.Current.DisplayAlert("Approved", $"{SelectedItem.DocNo} marked for approval.", "OK");
    }

    [RelayCommand]
    private async Task RejectAsync()
    {
        if (SelectedItem == null) return;
        IsDetailsModalVisible = false;
        await Shell.Current.DisplayAlert("Rejected", $"{SelectedItem.DocNo} marked as rejected.", "OK");
    }

    public async Task LoadDataAsync(bool forceRefresh = false)
    {
        if (_isFetchInProgress)
            return;

        _searchCts?.Cancel();
        _isFetchInProgress = true;

        try
        {
            bool shouldForce = forceRefresh;

            while (true)
            {
                try
                {
                    IsLoading = true;
                    IsEmpty = false;

                    string empId = _sessionService.UserId?.Trim() ?? string.Empty;
                    string targetDoctype = Doctype?.Trim() ?? string.Empty;

                    var records = await _apiServices.GetApprovalWorkFlowDataAsync(
                        empId,
                        doctype: targetDoctype,
                        forceRefresh: shouldForce);

                    _allDoctypeItems = string.IsNullOrWhiteSpace(targetDoctype)
                        ? records
                        : records
                            .Where(x => string.IsNullOrWhiteSpace(x.Doctype) ||
                                        x.Doctype.Trim().Equals(targetDoctype, StringComparison.OrdinalIgnoreCase))
                            .ToList();

                    await ApplySearchFilterAsync(SearchText, CancellationToken.None);
                    break;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[ApprovalListViewModel.LoadDataAsync] {ex}");

                    _allDoctypeItems.Clear();
                    _currentMatchedItems.Clear();
                    FilteredItems.Clear();
                    IsEmpty = true;
                    EmptyMessage = "Something went wrong. Pull down or tap Reload to try again.";
                    UpdateBadgeCount();

                    IsLoading = false;
                    IsRefreshing = false;

                    bool reload = false;
                    if (Shell.Current is not null)
                    {
                        reload = await Shell.Current.DisplayAlert(
                            "Unable to Load",
                            "Something went wrong while loading records. Please reload and try again.",
                            "Reload",
                            "Close");
                    }

                    if (!reload)
                        break;

                    shouldForce = true;
                }
            }
        }
        finally
        {
            _isFetchInProgress = false;
            IsLoading = false;
            IsRefreshing = false;
        }
    }

    private async Task ApplySearchFilterAsync(string? rawSearch, CancellationToken token)
    {
        var sourceList = _allDoctypeItems;
        string term = rawSearch?.Trim().ToLowerInvariant() ?? string.Empty;

        List<ApprovalWorkFlowItem> matched = await Task.Run(() =>
        {
            if (string.IsNullOrEmpty(term))
                return sourceList;

            return sourceList
                .Where(x => x.SearchIndex.Contains(term, StringComparison.Ordinal))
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
        if (_isFetchInProgress)
        {
            IsRefreshing = false;
            return;
        }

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
        if (SelectedItem is null || !SelectedItem.HasAccessFolder)
            return;

        var rawUrl = SelectedItem.AccessFolder?.Trim();

        if (string.IsNullOrWhiteSpace(rawUrl) ||
            !Uri.TryCreate(rawUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            await Shell.Current.DisplayAlert("Invalid Link", "The access folder link is invalid.", "OK");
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
}