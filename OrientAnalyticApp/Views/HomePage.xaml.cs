using System.ComponentModel;
using OrientAnalyticApp.Models;
using OrientAnalyticApp.Services;
using OrientAnalyticApp.ViewModels;

namespace OrientAnalyticApp.Views;

public partial class HomePage : ContentPage
{
    private const string DonutAnimationName = "DonutChartSweepAnimation";
    private readonly HomeViewModel _viewModel;
    private readonly ApprovalDonutDrawable _donutDrawable = new();

    public HomePage(HomeViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
        ApprovalDonutView.Drawable = _donutDrawable;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        RefreshDonutChart(animate: true);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(HomeViewModel.PendingCount)
            or nameof(HomeViewModel.ApprovedCount)
            or nameof(HomeViewModel.RejectedCount)
            or nameof(HomeViewModel.SelectedChartModule)
            or nameof(HomeViewModel.SelectedThemeKey)
            or nameof(HomeViewModel.ChartRefreshStamp))
        {
            bool shouldAnimate = e.PropertyName != nameof(HomeViewModel.SelectedThemeKey);
            RefreshDonutChart(animate: shouldAnimate);

            if (e.PropertyName == nameof(HomeViewModel.ChartRefreshStamp))
            {
                _ = PulseDonutChartAsync();
            }
        }
    }

    private async Task PulseDonutChartAsync()
    {
        if (ApprovalDonutView is null)
            return;

        await ApprovalDonutView.ScaleTo(0.96, 110, Easing.CubicOut);
        await ApprovalDonutView.ScaleTo(1.0, 110, Easing.CubicIn);
    }

    private void ApplyDonutThemeColors()
    {
        if (Application.Current?.Resources is not null)
        {
            if (Application.Current.Resources.TryGetValue("TileBackground", out var holeObj) && holeObj is Color holeColor)
                _donutDrawable.CenterHoleColor = holeColor;

            if (Application.Current.Resources.TryGetValue("BorderSubtle", out var trackObj) && trackObj is Color trackColor)
                _donutDrawable.TrackColor = trackColor;

            if (Application.Current.Resources.TryGetValue("TextPrimary", out var primaryTextObj) && primaryTextObj is Color primaryText)
                _donutDrawable.PrimaryTextColor = primaryText;

            if (Application.Current.Resources.TryGetValue("TextSecondary", out var secondaryTextObj) && secondaryTextObj is Color secondaryText)
                _donutDrawable.SecondaryTextColor = secondaryText;
        }
    }

    private void RefreshDonutChart(bool animate = true)
    {
        _donutDrawable.PendingCount = _viewModel.PendingCount;
        _donutDrawable.ApprovedCount = _viewModel.ApprovedCount;
        _donutDrawable.RejectedCount = _viewModel.RejectedCount;
        ApplyDonutThemeColors();

        if (!animate || ApprovalDonutView is null)
        {
            _donutDrawable.FillProgress = 1.0;
            ApprovalDonutView?.Invalidate();
            return;
        }

        ApprovalDonutView.AbortAnimation(DonutAnimationName);
        _donutDrawable.FillProgress = 0.0;
        ApprovalDonutView.Invalidate();

        var animation = new Animation(
            v =>
            {
                _donutDrawable.FillProgress = v;
                ApprovalDonutView.Invalidate();
            },
            0.0,
            1.0,
            Easing.CubicOut);

        animation.Commit(
            owner: ApprovalDonutView,
            name: DonutAnimationName,
            rate: 16,
            length: 450,
            finished: (_, _) =>
            {
                _donutDrawable.FillProgress = 1.0;
                ApprovalDonutView.Invalidate();
            });
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.IsBusy = false;
        _viewModel.LoadUserProfile();
        _viewModel.StartClock();
        RefreshDonutChart(animate: true);

        if (!string.IsNullOrWhiteSpace(ApprovalNotificationState.PendingNavigationDoctype))
        {
            string doctype = ApprovalNotificationState.PendingNavigationDoctype;
            ApprovalNotificationState.PendingNavigationDoctype = null;

            await Shell.Current.GoToAsync($"{nameof(ApprovalListPage)}?doctype={Uri.EscapeDataString(doctype)}");
            return;
        }

        await _viewModel.RefreshCountsAsync();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        ApprovalDonutView?.AbortAnimation(DonutAnimationName);
        _viewModel.StopClock();
    }
}