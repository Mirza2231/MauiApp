using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OrientAnalyticApp.Models;
using OrientAnalyticApp.Services;
using OrientAnalyticApp.Views;

namespace OrientAnalyticApp.ViewModels;

public partial class HomeViewModel : ObservableObject
{
    private readonly ISessionService _sessionService;
    private readonly ApiServices _apiServices;
    private IDispatcherTimer? _clockTimer;
    private readonly IApprovalNotificationService? _notificationService;
    private readonly IThemeService _themeService;
    private readonly PushTokenManager? _pushTokenManager;

    private readonly Dictionary<string, ApprovalCountItem> _liveModuleCounts =
        new(StringComparer.OrdinalIgnoreCase);

    private CancellationTokenSource? _countsCts;

    [ObservableProperty]
    private bool _isThemePickerOpen;

    [ObservableProperty]
    private string _selectedThemeKey = ThemeService.CrimsonKey;

    public IReadOnlyList<AppThemeOption> AvailableThemes => _themeService.AvailableThemes;

    public IReadOnlyList<string> ChartFilterOptions { get; } =
        ["All", "PR", "PO", "ROP", "Travel", "Leave", "Payment"];

    [ObservableProperty]
    private string _selectedChartModule = "All";

    [ObservableProperty]
    private string _userName = string.Empty;

    [ObservableProperty]
    private string _userId = string.Empty;

    [ObservableProperty]
    private string _designation = string.Empty;

    [ObservableProperty]
    private string _dept = string.Empty;

    [ObservableProperty]
    private string _departmentName = string.Empty;

    [ObservableProperty]
    private string _designationDeptLine = string.Empty;

    [ObservableProperty]
    private string _currentTime = string.Empty;

    [ObservableProperty]
    private string _currentDayDate = string.Empty;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private bool _isNavigating;

    [ObservableProperty]
    private bool _isLoadingCounts;

    [ObservableProperty]
    private int _pendingCount;

    [ObservableProperty]
    private int _approvedCount;

    [ObservableProperty]
    private int _rejectedCount;

    private int _chartRefreshStamp;
    public int ChartRefreshStamp
    {
        get => _chartRefreshStamp;
        set => SetProperty(ref _chartRefreshStamp, value);
    }

    private string _lastRefreshStamp = string.Empty;
    public string LastRefreshStamp
    {
        get => _lastRefreshStamp;
        set => SetProperty(ref _lastRefreshStamp, value);
    }

    //public int TotalActionsCount =>
    //    Math.Max(0, PendingCount) + Math.Max(0, ApprovedCount) + Math.Max(0, RejectedCount);

    //public string ApprovedPercentText => TotalActionsCount == 0
    //    ? "0%"
    //    : $"{Math.Round((ApprovedCount / (double)TotalActionsCount) * 100)}%";

    //public string PendingPercentText => TotalActionsCount == 0
    //    ? "0%"
    //    : $"{Math.Round((PendingCount / (double)TotalActionsCount) * 100)}%";

    //public string RejectedPercentText => TotalActionsCount == 0
    //    ? "0%"
    //    : $"{Math.Round((RejectedCount / (double)TotalActionsCount) * 100)}%";

    public int TotalActionsCount =>
    Math.Max(0, PendingCount) + Math.Max(0, ApprovedCount) + Math.Max(0, RejectedCount);

    public string ApprovedPercentText => FormatPercent(ApprovedCount, TotalActionsCount);

    public string PendingPercentText => FormatPercent(PendingCount, TotalActionsCount);

    public string RejectedPercentText => FormatPercent(RejectedCount, TotalActionsCount);

    private static string FormatPercent(int count, int total)
    {
        if (total <= 0 || count <= 0)
            return "0%";

        double pct = (count / (double)total) * 100.0;

        if (pct < 0.01)
            return "<0.01%";

        if (pct < 1.0)
            return $"{pct:0.##}%";

        return $"{Math.Round(pct)}%";
    }

    public ObservableCollection<DashboardTile> Tiles { get; } = new();
    public ObservableCollection<RecentActivityItem> RecentActivities { get; } = new();

    public HomeViewModel(
        ISessionService sessionService,
        ApiServices apiServices,
        IThemeService themeService,
        IApprovalNotificationService? notificationService = null,
        PushTokenManager? pushTokenManager = null)
    {
        _sessionService = sessionService;
        _apiServices = apiServices;
        _themeService = themeService;
        _notificationService = notificationService;
        _pushTokenManager = pushTokenManager;

        SelectedThemeKey = _themeService.CurrentThemeKey;
        LoadUserProfile();

        UpdateDateTime();
        StartClock();
        LoadDashboardTiles();
        ApplyChartModule(SelectedChartModule);

        if (_sessionService.IsLoggedIn)
        {
            _notificationService?.StartBackgroundSync();
            _ = RefreshCountsAsync();
        }
    }

    partial void OnPendingCountChanged(int value) => NotifyAnalyticsComputed();
    partial void OnApprovedCountChanged(int value) => NotifyAnalyticsComputed();
    partial void OnRejectedCountChanged(int value) => NotifyAnalyticsComputed();

    private void NotifyAnalyticsComputed()
    {
        OnPropertyChanged(nameof(TotalActionsCount));
        OnPropertyChanged(nameof(ApprovedPercentText));
        OnPropertyChanged(nameof(PendingPercentText));
        OnPropertyChanged(nameof(RejectedPercentText));
    }

    [RelayCommand]
    private void SelectChartModule(string? moduleKey)
    {
        if (string.IsNullOrWhiteSpace(moduleKey))
            return;

        ApplyChartModule(moduleKey.Trim());
    }

    public void ApplyChartModule(string? moduleKey)
    {
        string key = string.IsNullOrWhiteSpace(moduleKey) ? "All" : moduleKey.Trim();
        SelectedChartModule = key;

        if (string.Equals(key, "All", StringComparison.OrdinalIgnoreCase))
        {
            var allModules = _liveModuleCounts
                .Where(kvp => !string.Equals(kvp.Key, "All", StringComparison.OrdinalIgnoreCase))
                .Select(kvp => kvp.Value);

            PendingCount = allModules.Sum(x => Math.Max(0, x.Pending));
            ApprovedCount = allModules.Sum(x => Math.Max(0, x.Approved));
            RejectedCount = allModules.Sum(x => Math.Max(0, x.Reject));
            return;
        }

        if (_liveModuleCounts.TryGetValue(key, out var stats))
        {
            PendingCount = stats.Pending;
            ApprovedCount = stats.Approved;
            RejectedCount = stats.Reject;
        }
        else
        {
            PendingCount = 0;
            ApprovedCount = 0;
            RejectedCount = 0;
        }
    }

    [RelayCommand]
    public async Task RefreshCountsAsync()
    {
        _countsCts?.Cancel();
        _countsCts?.Dispose();
        var cts = new CancellationTokenSource();
        _countsCts = cts;

        try
        {
            IsLoadingCounts = true;

            LoadUserProfile();

            string empId = !string.IsNullOrWhiteSpace(_sessionService.UserId)
                ? _sessionService.UserId.Trim()
                : UserId?.Trim() ?? string.Empty;

            if (string.IsNullOrWhiteSpace(empId))
                return;

            List<ApprovalCountItem> items = await _apiServices.GetEmployeeApprovalCountAsync(empId, cts.Token);
            if (cts.Token.IsCancellationRequested)
                return;

            _liveModuleCounts.Clear();

            var groupedCounts = items
                .Where(x => !string.IsNullOrWhiteSpace(x.DocType) &&
                            !string.Equals(x.DocType.Trim(), "All", StringComparison.OrdinalIgnoreCase))
                .GroupBy(x => x.DocType.Trim(), StringComparer.OrdinalIgnoreCase);

            foreach (var group in groupedCounts)
            {
                string docTypeKey = group.Key.ToUpperInvariant() switch
                {
                    "PR" => "PR",
                    "PO" => "PO",
                    "ROP" => "ROP",
                    "TRAVEL" => "Travel",
                    "LEAVE" or "LEAVEREQUEST" => "Leave",
                    "PAYMENT" => "Payment",
                    _ => group.Key
                };

                int totalPending = group.Sum(x => Math.Max(0, x.Pending));
                int totalApproved = group.Sum(x => Math.Max(0, x.Approved));
                int totalReject = group.Sum(x => Math.Max(0, x.Reject));

                var firstItem = group.First();
                _liveModuleCounts[docTypeKey] = new ApprovalCountItem
                {
                    EmpId = firstItem.EmpId,
                    DocType = docTypeKey,
                    Pending = totalPending,
                    Approved = totalApproved,
                    Reject = totalReject
                };
            }

            ApplyChartModule(SelectedChartModule);
            await LoadRecentActivitiesAsync(empId, cts.Token);
            LastRefreshStamp = $"Updated at {DateTime.Now:hh:mm:ss tt}";
            ChartRefreshStamp++;
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer refresh
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[HomeViewModel.RefreshCountsAsync] {ex}");
        }
        finally
        {
            if (ReferenceEquals(_countsCts, cts))
            {
                _countsCts = null;
                IsLoadingCounts = false;
            }
            cts.Dispose();
        }
    }

    public void LoadUserProfile()
    {
        UserName = _sessionService.CurrentUserName;
        UserId = _sessionService.UserId;
        Designation = _sessionService.Designation;
        Dept = _sessionService.Dept;
        DepartmentName = _sessionService.DepartmentName;

        string deptDisplay = !string.IsNullOrWhiteSpace(DepartmentName) ? DepartmentName : Dept;

        DesignationDeptLine = (!string.IsNullOrWhiteSpace(Designation) && !string.IsNullOrWhiteSpace(deptDisplay))
            ? $"{Designation} • {deptDisplay}"
            : $"{Designation}{deptDisplay}";
    }

    public void StartClock()
    {
        UpdateDateTime();

        if (_clockTimer is null)
        {
            _clockTimer = Application.Current?.Dispatcher.CreateTimer();
            if (_clockTimer is not null)
            {
                _clockTimer.Interval = TimeSpan.FromSeconds(1);
                _clockTimer.Tick += (_, _) => UpdateDateTime();
            }
        }

        if (_clockTimer is not null && !_clockTimer.IsRunning)
            _clockTimer.Start();
    }

    public void StopClock()
    {
        if (_clockTimer is not null && _clockTimer.IsRunning)
            _clockTimer.Stop();
    }

    private void UpdateDateTime()
    {
        var now = DateTime.Now;
        CurrentTime = now.ToString("hh:mm:ss tt");
        CurrentDayDate = now.ToString("ddd, dd MMM yyyy");
    }

    private void LoadDashboardTiles()
    {
        Tiles.Clear();

        Tiles.Add(new DashboardTile { Title = "PR", Subtitle = "Purchase Req.", IconImage = "ic_pr.png", RouteKey = "PR", IsEnabled = true });
        Tiles.Add(new DashboardTile { Title = "PO", Subtitle = "Purchase Order", IconImage = "ic_po.png", RouteKey = "PO", IsEnabled = true });
        Tiles.Add(new DashboardTile { Title = "ROP", Subtitle = "Reorder Point", IconImage = "ic_rop.png", RouteKey = "ROP", IsEnabled = true });

        Tiles.Add(new DashboardTile { Title = "Travel", Subtitle = "Travel Req.", IconImage = "ic_travel.png", RouteKey = "Travel", IsEnabled = true });
        Tiles.Add(new DashboardTile { Title = "Leave Request", Subtitle = "HR Leave", IconImage = "ic_leave.png", RouteKey = "LeaveRequest", IsEnabled = true });
        Tiles.Add(new DashboardTile { Title = "Payment", Subtitle = "Vouchers", IconImage = "ic_payment.png", RouteKey = "Payment", IsEnabled = true });
    }

    public void AddRecentActivity(RecentActivityItem item)
    {
        if (item is null)
            return;

        DateTime cutoffDate = DateTime.Now.Date.AddDays(-3);
        if (item.ActionDateTime < cutoffDate)
            return;

        RecentActivities.Insert(0, item);
    }

    public async Task LoadRecentActivitiesAsync(string? empId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            string cleanEmpId = !string.IsNullOrWhiteSpace(empId)
                ? empId.Trim()
                : (!string.IsNullOrWhiteSpace(_sessionService.UserId)
                    ? _sessionService.UserId.Trim()
                    : UserId?.Trim() ?? string.Empty);

            if (string.IsNullOrWhiteSpace(cleanEmpId))
                return;

            List<RecentActivityItem> items = await _apiServices
                .GetEmployeeRecentActivityAsync(cleanEmpId, cancellationToken)
                .ConfigureAwait(false);

            if (cancellationToken.IsCancellationRequested)
                return;

            List<RecentActivityItem> top20 = await Task.Run(() =>
                items
                    .Where(x => x is not null)
                    .OrderByDescending(x => x.ActionDateTime)
                    .Take(20)
                    .ToList(),
                cancellationToken).ConfigureAwait(false);

            if (cancellationToken.IsCancellationRequested)
                return;

            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (cancellationToken.IsCancellationRequested)
                    return;

                RecentActivities.Clear();
                foreach (var activity in top20)
                {
                    RecentActivities.Add(activity);
                }
            });
        }
        catch (OperationCanceledException)
        {
            // Superseded by newer refresh
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[HomeViewModel.LoadRecentActivitiesAsync] {ex}");
        }
    }

    private static DateTime ResolveActivityDate(ApprovalWorkFlowItem item)
    {
        if (item.DocDate.HasValue && item.DocDate.Value.Year > 1900)
            return item.DocDate.Value;

        if (item.SubmissionDate.HasValue && item.SubmissionDate.Value.Year > 1900)
            return item.SubmissionDate.Value;

        if (!string.IsNullOrWhiteSpace(item.RequestDateTime) &&
            !item.RequestDateTime.Equals("N/A", StringComparison.OrdinalIgnoreCase) &&
            DateTime.TryParse(item.RequestDateTime.Trim(), out var parsed))
        {
            return parsed;
        }

        return DateTime.Now;
    }

    private static string NormalizeDoctypeForRoute(string? doctype)
    {
        string code = doctype?.Trim().ToUpperInvariant() ?? string.Empty;
        return code switch
        {
            "TRAVEL REQUEST" or "TRAVELREQUEST" or "TRAVEL" => "Travel",
            "PR" => "PR",
            "PO" => "PO",
            "ROP" => "ROP",
            _ => doctype?.Trim() ?? string.Empty
        };
    }

    [RelayCommand]
    private async Task OpenRecentActivityAsync(RecentActivityItem? item)
    {
        if (item is null || IsNavigating)
            return;

        string routeDoctype = NormalizeDoctypeForRoute(item.Doctype);
        string targetDocNo = item.DocNo?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(routeDoctype))
            return;

        try
        {
            IsNavigating = true;
            await Task.Yield();

            string route = string.IsNullOrWhiteSpace(targetDocNo) || targetDocNo.Equals("N/A", StringComparison.OrdinalIgnoreCase)
                ? $"{nameof(ApprovalListPage)}?doctype={Uri.EscapeDataString(routeDoctype)}"
                : $"{nameof(ApprovalListPage)}?doctype={Uri.EscapeDataString(routeDoctype)}&docno={Uri.EscapeDataString(targetDocNo)}";

            await Shell.Current.GoToAsync(route);
        }
        finally
        {
            IsNavigating = false;
        }
    }

    [RelayCommand]
    private async Task OpenModuleAsync(string? moduleKey)
    {
        if (IsBusy || string.IsNullOrWhiteSpace(moduleKey))
            return;

        if (moduleKey == "PR")
        {
            try
            {
                IsBusy = true;
                await Task.Delay(60);
                await Shell.Current.GoToAsync(nameof(Views.PRListPage), animate: false);
            }
            finally
            {
                IsBusy = false;
            }
            return;
        }

        await Shell.Current.DisplayAlert(
            moduleKey,
            $"{moduleKey} module is coming next.",
            "OK");
    }

    [RelayCommand]
    private async Task LogoutAsync()
    {
        bool confirm = await Shell.Current.DisplayAlert(
            "Confirm Logout",
            "Are you sure you want to logout?",
            "Yes",
            "Cancel");

        if (!confirm)
            return;

        string? currentUserId = !string.IsNullOrWhiteSpace(_sessionService.UserId)
            ? _sessionService.UserId.Trim()
            : UserId?.Trim();

        StopClock();
        _notificationService?.StopBackgroundSync();

        if (_pushTokenManager is not null)
        {
            try
            {
                await _pushTokenManager.UnregisterCurrentDeviceAsync(currentUserId);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[HomeViewModel.LogoutAsync.UnregisterPushToken] {ex}");
            }
        }

        _sessionService.Clear();
        await Shell.Current.GoToAsync("//LoginPage");
    }

    [RelayCommand]
    private async Task OpenApprovalCategoryAsync(string doctype)
    {
        if (string.IsNullOrWhiteSpace(doctype) || IsNavigating)
            return;

        string normalized = doctype.Trim().ToUpperInvariant();

        if (normalized is not ("PR" or "PO" or "ROP" or "TRAVEL"))
        {
            var page = Shell.Current?.CurrentPage ?? Application.Current?.MainPage;
            if (page is not null)
            {
                await page.DisplayAlert(
                    "Coming Soon",
                    "This module is coming soon.",
                    "OK");
            }
            return;
        }

        try
        {
            IsNavigating = true;
            await Task.Yield();

            await Shell.Current.GoToAsync($"{nameof(ApprovalListPage)}?doctype={Uri.EscapeDataString(doctype)}");
        }
        finally
        {
            IsNavigating = false;
        }
    }

    [RelayCommand]
    private void OpenThemePicker()
    {
        SelectedThemeKey = _themeService.CurrentThemeKey;
        IsThemePickerOpen = true;
    }

    [RelayCommand]
    private void CloseThemePicker()
    {
        IsThemePickerOpen = false;
    }

    [RelayCommand]
    private void SelectTheme(string? themeKey)
    {
        if (string.IsNullOrWhiteSpace(themeKey))
            return;

        _themeService.ApplyTheme(themeKey);
        SelectedThemeKey = _themeService.CurrentThemeKey;
        IsThemePickerOpen = false;
    }
}