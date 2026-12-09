using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OrientAnalyticApp.Models;
using OrientAnalyticApp.Services;
using OrientAnalyticApp.Views;
using System.Collections.ObjectModel;

namespace OrientAnalyticApp.ViewModels;

public partial class HomeViewModel : ObservableObject
{
    private readonly ISessionService _sessionService;
    private IDispatcherTimer? _clockTimer;
    private readonly IApprovalNotificationService? _notificationService;
    private readonly IThemeService _themeService;

    [ObservableProperty]
    private bool _isThemePickerOpen;

    [ObservableProperty]
    private string _selectedThemeKey = ThemeService.CrimsonKey;

    public IReadOnlyList<AppThemeOption> AvailableThemes => _themeService.AvailableThemes;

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

    public ObservableCollection<DashboardTile> Tiles { get; } = new();
    public ObservableCollection<RecentActivityItem> RecentActivities { get; } = new();

    public HomeViewModel(
        ISessionService sessionService,
        IThemeService themeService,
        IApprovalNotificationService? notificationService = null)
    {
        _sessionService = sessionService;
        _themeService = themeService;
        _notificationService = notificationService;
        SelectedThemeKey = _themeService.CurrentThemeKey;
        LoadUserProfile();

        UpdateDateTime();
        StartClock();
        LoadDashboardTiles();
        LoadDummyRecentActivities();

        if (_sessionService.IsLoggedIn)
        {
            _notificationService?.StartBackgroundSync();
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

    /// <summary>
    /// Dummy data for last 4 days (Approved & Rejected).
    /// Replace or feed from Approve/Reject API history once wired.
    /// </summary>
    public void LoadDummyRecentActivities()
    {
        DateTime now = DateTime.Now;
        DateTime cutoffDate = now.Date.AddDays(-3); // Covers today + last 3 days = 4 days window

        var dummyItems = new List<RecentActivityItem>
        {
            new()
            {
                DocNo = "PO-004812",
                Doctype = "PO",
                Title = "Switchgear Cabling",
                ActionStatus = "Approved",
                ActionDateTime = now.AddHours(-2)
            },
            new()
            {
                DocNo = "ROP-000914",
                Doctype = "ROP",
                Title = "Site Fuel Reorder",
                ActionStatus = "Rejected",
                ActionDateTime = now.AddDays(-1).AddHours(-3)
            },
            new()
            {
                DocNo = "PR-002109",
                Doctype = "PR",
                Title = "Control Panel Spares",
                ActionStatus = "Approved",
                ActionDateTime = now.AddDays(-2).AddHours(-1)
            },
            new()
            {
                DocNo = "TRV-000458",
                Doctype = "Travel",
                Title = "Islamabad Site Visit",
                ActionStatus = "Approved",
                ActionDateTime = now.AddDays(-3).AddHours(-2)
            },
            new()
            {
                DocNo = "PR-002088",
                Doctype = "PR",
                Title = "Extra Contingency Item",
                ActionStatus = "Rejected",
                ActionDateTime = now.AddDays(-3).AddHours(-5)
            }
        };

        RecentActivities.Clear();
        foreach (var entry in dummyItems
            .Where(x => x.ActionDateTime >= cutoffDate)
            .OrderByDescending(x => x.ActionDateTime))
        {
            RecentActivities.Add(entry);
        }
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

        StopClock();
        _notificationService?.StopBackgroundSync();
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