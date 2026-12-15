using System.ComponentModel;
using System.Globalization;
using System.Net;
using OrientAnalyticApp.Models;
using OrientAnalyticApp.Services;
using OrientAnalyticApp.ViewModels;

namespace OrientAnalyticApp.Views;

public partial class HomePage : ContentPage
{
    private const string DonutAnimationName = "DonutChartSweepAnimation";
    private readonly HomeViewModel _viewModel;
    private readonly IRopReportService? _ropReportService;
    private readonly IPoReportService? _poReportService;
    private readonly IPrReportService? _prReportService;
    private readonly ITravelReportService? _travelReportService;
    private readonly ApprovalDonutDrawable _donutDrawable = new();
    private double _recentPreviewZoom = 1.0;
    private CancellationTokenSource? _recentReportCts;

    public HomePage(
        HomeViewModel viewModel,
        IRopReportService? ropReportService = null,
        IPoReportService? poReportService = null,
        IPrReportService? prReportService = null,
        ITravelReportService? travelReportService = null)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _ropReportService = ropReportService;
        _poReportService = poReportService;
        _prReportService = prReportService;
        _travelReportService = travelReportService;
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

        if (!string.IsNullOrWhiteSpace(ApprovalNotificationState.PendingDetailDoctype) ||
            !string.IsNullOrWhiteSpace(ApprovalNotificationState.PendingDetailDocNo))
        {
            await OpenPendingFirebaseDetailAsync();
            return;
        }

        if (!string.IsNullOrWhiteSpace(ApprovalNotificationState.PendingNavigationDoctype))
        {
            string doctype = ApprovalNotificationState.PendingNavigationDoctype;
            string? docNo = ApprovalNotificationState.PendingNavigationDocNo;

            ApprovalNotificationState.PendingNavigationDoctype = null;
            ApprovalNotificationState.PendingNavigationDocNo = null;

            string route = string.IsNullOrWhiteSpace(docNo)
                ? $"{nameof(ApprovalListPage)}?doctype={Uri.EscapeDataString(doctype)}"
                : $"{nameof(ApprovalListPage)}?doctype={Uri.EscapeDataString(doctype)}&docno={Uri.EscapeDataString(docNo)}";

            await Shell.Current.GoToAsync(route);
            return;
        }

        await _viewModel.RefreshCountsAsync();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        ApprovalDonutView?.AbortAnimation(DonutAnimationName);
        _viewModel.StopClock();
        CloseRecentPreview();
    }

    //private async void OnRecentActivityDetailTapped(object? sender, TappedEventArgs e)
    //{
    //    RecentActivityItem? item = e.Parameter as RecentActivityItem;
    //    if (item is null && sender is BindableObject bindable)
    //        item = bindable.BindingContext as RecentActivityItem;

    //    if (item is null)
    //        return;

    //    _recentReportCts?.Cancel();
    //    _recentReportCts?.Dispose();
    //    var cts = new CancellationTokenSource();
    //    _recentReportCts = cts;

    //    string targetDocNo = item.DocNo?.Trim() ?? string.Empty;

    //    _recentPreviewZoom = 1.0;
    //    RecentPreviewWebView.Scale = 1.0;
    //    RecentPreviewTitleLabel.Text = $"{item.Doctype.ToUpperInvariant()} • {targetDocNo} ({item.ActionStatus})";
    //    RecentPreviewOverlay.IsVisible = true;

    //    RecentPreviewWebView.Source = new HtmlWebViewSource
    //    {
    //        Html = $"<html><body style='font-family:sans-serif;padding:24px;color:#555;'>Loading report for <b>{WebUtility.HtmlEncode(targetDocNo)}</b>...</body></html>"
    //    };

    //    ConfigureRecentPreviewWebViewZoom();

    //    try
    //    {
    //        string html = await Task.Run(
    //            () => BuildRecentActivityReportHtmlAsync(item, cts.Token),
    //            cts.Token).ConfigureAwait(true);

    //        if (cts.IsCancellationRequested || !RecentPreviewOverlay.IsVisible)
    //            return;

    //        RecentPreviewWebView.Source = new HtmlWebViewSource
    //        {
    //            Html = html,
    //            BaseUrl = "https://app.local/"
    //        };

    //        ConfigureRecentPreviewWebViewZoom();
    //    }
    //    catch (OperationCanceledException)
    //    {
    //        // Superseded by newer tap or close
    //    }
    //    catch (Exception ex)
    //    {
    //        System.Diagnostics.Debug.WriteLine($"[HomePage.OnRecentActivityDetailTapped] {ex}");
    //        if (!RecentPreviewOverlay.IsVisible)
    //            return;

    //        RecentPreviewWebView.Source = new HtmlWebViewSource
    //        {
    //            Html = $"<html><body style='font-family:sans-serif;padding:24px;color:#B91C1C;'>Unable to load report for <b>{WebUtility.HtmlEncode(targetDocNo)}</b>.</body></html>"
    //        };
    //    }
    //}

    private async void OnRecentActivityDetailTapped(object? sender, TappedEventArgs e)
    {
        RecentActivityItem? item = e.Parameter as RecentActivityItem;
        if (item is null && sender is BindableObject bindable)
            item = bindable.BindingContext as RecentActivityItem;

        if (item is null)
            return;

        _recentReportCts?.Cancel();
        _recentReportCts?.Dispose();
        var cts = new CancellationTokenSource();
        _recentReportCts = cts;

        string targetDocNo = item.DocNo?.Trim() ?? string.Empty;

        _recentPreviewZoom = 1.0;
        RecentPreviewWebView.Scale = 1.0;
        RecentPreviewWebView.Source = null;
        RecentPreviewTitleLabel.Text = $"{item.Doctype.ToUpperInvariant()} • {targetDocNo} ({item.ActionStatus})";
        RecentPreviewOverlay.IsVisible = true;
        SetRecentReportLoading(true, $"Loading report for {targetDocNo}...");

        try
        {
            string html = await BuildRecentActivityReportHtmlAsync(item, cts.Token).ConfigureAwait(true);

            if (cts.IsCancellationRequested || !RecentPreviewOverlay.IsVisible)
            {
                SetRecentReportLoading(false);
                return;
            }

            RecentPreviewWebView.Source = new HtmlWebViewSource
            {
                Html = html,
                BaseUrl = "https://app.local/"
            };

            ConfigureRecentPreviewWebViewZoom();
            SetRecentReportLoading(false);
        }
        catch (OperationCanceledException)
        {
            SetRecentReportLoading(false);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[HomePage.OnRecentActivityDetailTapped] {ex}");
            if (!RecentPreviewOverlay.IsVisible)
            {
                SetRecentReportLoading(false);
                return;
            }

            RecentPreviewWebView.Source = new HtmlWebViewSource
            {
                Html = $"<html><body style='font-family:sans-serif;padding:24px;color:#B91C1C;'>Unable to load report for <b>{WebUtility.HtmlEncode(targetDocNo)}</b>.</body></html>"
            };
            SetRecentReportLoading(false);
        }
    }

    private void ConfigureRecentPreviewWebViewZoom()
    {
#if ANDROID
        Dispatcher.Dispatch(() =>
        {
            if (RecentPreviewWebView.Handler?.PlatformView is Android.Webkit.WebView droidWebView)
            {
                droidWebView.Settings.BuiltInZoomControls = true;
                droidWebView.Settings.DisplayZoomControls = false;
                droidWebView.Settings.SetSupportZoom(true);
                droidWebView.Settings.UseWideViewPort = true;
                droidWebView.Settings.LoadWithOverviewMode = true;
                droidWebView.NestedScrollingEnabled = true;
                droidWebView.OverScrollMode = Android.Views.OverScrollMode.Never;

                droidWebView.Touch -= OnDroidPreviewWebViewTouch;
                droidWebView.Touch += OnDroidPreviewWebViewTouch;
            }
        });
#endif
    }

#if ANDROID
    private void OnDroidPreviewWebViewTouch(object? sender, Android.Views.View.TouchEventArgs e)
    {
        if (sender is Android.Views.View view)
        {
            view.Parent?.RequestDisallowInterceptTouchEvent(true);
        }

        e.Handled = false;
    }
#endif

    private void CloseRecentPreview()
    {
        _recentReportCts?.Cancel();
        _recentReportCts?.Dispose();
        _recentReportCts = null;

#if ANDROID
        if (RecentPreviewWebView.Handler?.PlatformView is Android.Webkit.WebView droidWebView)
        {
            droidWebView.Touch -= OnDroidPreviewWebViewTouch;
        }
#endif

        SetRecentReportLoading(false);
        RecentPreviewOverlay.IsVisible = false;
        RecentPreviewWebView.Source = null;
        _recentPreviewZoom = 1.0;
        RecentPreviewWebView.Scale = 1.0;
    }

    private async Task<string> BuildRecentActivityReportHtmlAsync(RecentActivityItem item, CancellationToken ct = default)
    {
        string html = string.Empty;
        string docType = item.Doctype?.Trim() ?? string.Empty;
        string docNo = item.DocNo?.Trim() ?? string.Empty;

        bool isRop = string.Equals(docType, "ROP", StringComparison.OrdinalIgnoreCase)
                  || string.Equals(docType, "RELEASEOFPAYMENT", StringComparison.OrdinalIgnoreCase);
        bool isPo = string.Equals(docType, "PO", StringComparison.OrdinalIgnoreCase);
        bool isPr = string.Equals(docType, "PR", StringComparison.OrdinalIgnoreCase)
                 || string.Equals(docType, "PURCHREQ", StringComparison.OrdinalIgnoreCase);
        bool isTravel = string.Equals(docType, "TRAVEL", StringComparison.OrdinalIgnoreCase)
                     || string.Equals(docType, "TRAVELREQUEST", StringComparison.OrdinalIgnoreCase)
                     || string.Equals(docType, "TRAVEL REQUEST", StringComparison.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(docNo))
        {
            try
            {
                if (isRop && _ropReportService is not null)
                {
                    var report = await _ropReportService.LoadRopReportAsync(docNo, ct);
                    html = report?.HtmlPreview ?? string.Empty;
                }
                else if (isPo && _poReportService is not null)
                {
                    var report = await _poReportService.LoadPoReportAsync(docNo, ct);
                    html = report?.HtmlPreview ?? string.Empty;
                }
                else if (isPr && _prReportService is not null)
                {
                    var report = await _prReportService.LoadPrReportAsync(docNo, ct);
                    html = report?.HtmlPreview ?? string.Empty;
                }
                else if (isTravel && _travelReportService is not null)
                {
                    var report = await _travelReportService.LoadTravelReportAsync(docNo, ct);
                    html = report?.HtmlPreview ?? string.Empty;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[HomePage.BuildRecentActivityReportHtmlAsync] {ex}");
            }
        }

        if (!string.IsNullOrWhiteSpace(html))
            return html;

        string docTypeLabel = string.IsNullOrWhiteSpace(item.Doctype) ? "Approval" : item.Doctype.Trim().ToUpperInvariant();
        string encodedTitle = WebUtility.HtmlEncode(item.Title);
        string encodedDoc = WebUtility.HtmlEncode(item.DocNo);
        string encodedStatus = WebUtility.HtmlEncode(item.ActionStatus);
        string encodedRemarks = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(item.Remarks) ? "N/A" : item.Remarks);
        string encodedLink = WebUtility.HtmlEncode(item.AccessFolder);

        string folderSection = string.IsNullOrWhiteSpace(item.AccessFolder)
            ? string.Empty
            : $"<p><b>Document / Folder Link:</b> <a href='{encodedLink}'>{encodedLink}</a></p>";

        return $@"
        <html><body style='font-family:sans-serif;padding:24px;color:#111827;'>
            <h2 style='color:#9C1D1F;margin-bottom:4px;'>Orient Energy Systems</h2>
            <p style='color:#4B5563;margin-top:0;'>{WebUtility.HtmlEncode(docTypeLabel)} Document — <b>{encodedDoc}</b> ({encodedStatus})</p>
            <hr style='border:1px solid #9C1D1F;'/>
            <h3>{encodedTitle}</h3>
            <p><b>Date &amp; Time:</b> {WebUtility.HtmlEncode(item.FormattedDateTime)}</p>
            <p><b>Remarks:</b> {encodedRemarks}</p>
            {folderSection}
        </body></html>";
    }

    private void OnCloseRecentPreviewTapped(object? sender, TappedEventArgs e) => CloseRecentPreview();
    private void OnCloseRecentPreviewClicked(object? sender, EventArgs e) => CloseRecentPreview();

    private async void OnRecentZoomInClicked(object? sender, EventArgs e)
    {
        _recentPreviewZoom = Math.Min(3.0, Math.Round(_recentPreviewZoom + 0.2, 2));
        await ApplyRecentPreviewZoomAsync();
    }

    private async void OnRecentZoomOutClicked(object? sender, EventArgs e)
    {
        _recentPreviewZoom = Math.Max(0.6, Math.Round(_recentPreviewZoom - 0.2, 2));
        await ApplyRecentPreviewZoomAsync();
    }

    private async void OnRecentZoomResetClicked(object? sender, EventArgs e)
    {
        _recentPreviewZoom = 1.0;
        await ApplyRecentPreviewZoomAsync();
    }

    private async Task ApplyRecentPreviewZoomAsync()
    {
        string zoomValue = _recentPreviewZoom.ToString("0.0#", CultureInfo.InvariantCulture);
        string js = $@"
            (function() {{
                document.body.style.zoom = '{zoomValue}';
                document.body.style.transformOrigin = 'top left';
            }})();";

        try
        {
            await RecentPreviewWebView.EvaluateJavaScriptAsync(js);
        }
        catch
        {
            RecentPreviewWebView.Scale = _recentPreviewZoom;
        }
    }

    private void SetRecentReportLoading(bool isLoading, string? message = null)
    {
        if (!string.IsNullOrWhiteSpace(message))
            RecentReportLoaderLabel.Text = message;

        RecentReportLoaderOverlay.IsVisible = isLoading;
        RecentReportLoader.IsRunning = isLoading;
    }


    public async Task OpenPendingFirebaseDetailAsync()
    {
        string docType = ApprovalNotificationState.PendingDetailDoctype?.Trim() ?? string.Empty;
        string docNo = ApprovalNotificationState.PendingDetailDocNo?.Trim() ?? string.Empty;
        string actionStatus = ApprovalNotificationState.PendingDetailActionStatus?.Trim() ?? "Pending";

        ApprovalNotificationState.PendingDetailDoctype = null;
        ApprovalNotificationState.PendingDetailDocNo = null;
        ApprovalNotificationState.PendingDetailActionStatus = null;

        if (string.IsNullOrWhiteSpace(docType) && string.IsNullOrWhiteSpace(docNo))
            return;

        var item = new RecentActivityItem
        {
            Doctype = docType,
            DocNo = docNo,
            Title = $"{docType.ToUpperInvariant()} {docNo}".Trim(),
            ActionStatus = actionStatus
        };

        _recentReportCts?.Cancel();
        _recentReportCts?.Dispose();
        var cts = new CancellationTokenSource();
        _recentReportCts = cts;

        _recentPreviewZoom = 1.0;
        RecentPreviewWebView.Scale = 1.0;
        RecentPreviewWebView.Source = null;
        RecentPreviewTitleLabel.Text = $"{item.Doctype.ToUpperInvariant()} • {docNo} ({item.ActionStatus})";
        RecentPreviewOverlay.IsVisible = true;
        SetRecentReportLoading(true, $"Loading report for {docNo}...");

        try
        {
            string html = await BuildRecentActivityReportHtmlAsync(item, cts.Token).ConfigureAwait(true);

            if (cts.IsCancellationRequested || !RecentPreviewOverlay.IsVisible)
            {
                SetRecentReportLoading(false);
                return;
            }

            RecentPreviewWebView.Source = new HtmlWebViewSource
            {
                Html = html,
                BaseUrl = "https://app.local/"
            };

            ConfigureRecentPreviewWebViewZoom();
            SetRecentReportLoading(false);
        }
        catch (OperationCanceledException)
        {
            SetRecentReportLoading(false);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[HomePage.OpenPendingFirebaseDetailAsync] {ex}");
            if (!RecentPreviewOverlay.IsVisible)
            {
                SetRecentReportLoading(false);
                return;
            }

            RecentPreviewWebView.Source = new HtmlWebViewSource
            {
                Html = $"<html><body style='font-family:sans-serif;padding:24px;color:#B91C1C;'>Unable to load report for <b>{WebUtility.HtmlEncode(docNo)}</b>.</body></html>"
            };
            SetRecentReportLoading(false);
        }
    }
}