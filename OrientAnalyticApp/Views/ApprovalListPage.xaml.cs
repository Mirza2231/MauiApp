using System.ComponentModel;
using System.Globalization;
using System.Net;
using OrientAnalyticApp.Models;
using OrientAnalyticApp.Services;
using OrientAnalyticApp.ViewModels;

namespace OrientAnalyticApp.Views;

public partial class ApprovalListPage : ContentPage
{
    private const string FriendlyReportErrorMessage =
        "Something went wrong while loading the report. Please tap Reload to try again.";

    private readonly ApprovalListViewModel _viewModel;
    private readonly IPoReportService? _poReportService;
    private readonly IPrReportService? _prReportService;
    private readonly IRopReportService? _ropReportService;
    private readonly ITravelReportService? _travelReportService;
    private bool _modalInflated;
    private bool _docPreviewInflated;
    private double _previewZoom = 1.0;
    private string? _pendingPreviewHtml;
    private string? _pendingPreviewDocNo;
    private CancellationTokenSource? _reportLoadCts;

#if ANDROID
    private Android.Webkit.WebView? _activePrintWebView;
#endif

    public ApprovalListPage(
        ApprovalListViewModel viewModel,
        IPoReportService? poReportService = null,
        IPrReportService? prReportService = null,
        IRopReportService? ropReportService = null,
        ITravelReportService? travelReportService = null)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _poReportService = poReportService;
        _prReportService = prReportService;
        _ropReportService = ropReportService;
        _travelReportService = travelReportService;
        BindingContext = viewModel;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        ResetPreviewState();
        _viewModel.IsDocumentPreviewVisible = false;

        if (_viewModel.SelectedItem is null && !_viewModel.HasPendingTargetDoc)
        {
            _viewModel.IsDetailsModalVisible = false;
            ModalHost.IsVisible = false;
        }
        else if (_viewModel.IsDetailsModalVisible)
        {
            ShowDetailsModal();
        }

        if (ApprovalListViewModel.NeedsApprovalTabsRefresh)
        {
            ApprovalListViewModel.NeedsApprovalTabsRefresh = false;
            await Task.Delay(300);
            await _viewModel.LoadDataAsync(forceRefresh: true);
        }
    }

    private void ShowDetailsModal()
    {
        Dispatcher.Dispatch(() =>
        {
            if (!_modalInflated)
            {
                ModalHost.ControlTemplate = (ControlTemplate)Resources["DetailsModalTemplate"];
                _modalInflated = true;
            }

            ModalHost.IsVisible = true;
            ModalHost.InvalidateMeasure();
        });
    }

    private void ResetPreviewState()
    {
        _reportLoadCts?.Cancel();
        _reportLoadCts?.Dispose();
        _reportLoadCts = null;

        _pendingPreviewHtml = null;
        _pendingPreviewDocNo = null;
        _previewZoom = 1.0;

        var webView = GetPreviewWebView();
        if (webView is not null)
        {
            webView.Source = null;
            webView.Scale = 1.0;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ApprovalListViewModel.SelectedItem))
        {
            ResetPreviewState();
        }
        else if (e.PropertyName == nameof(ApprovalListViewModel.IsDetailsModalVisible))
        {
            if (_viewModel.IsDetailsModalVisible)
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    if (!_modalInflated)
                    {
                        ModalHost.ControlTemplate = (ControlTemplate)Resources["DetailsModalTemplate"];
                        _modalInflated = true;
                    }

                    ModalHost.IsVisible = true;
                    ModalHost.ZIndex = 20;
                    ModalHost.InvalidateMeasure();
                });
            }
            else
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    ModalHost.IsVisible = false;
                });
            }
        }
        else if (e.PropertyName == nameof(ApprovalListViewModel.IsDocumentPreviewVisible))
        {
            if (_viewModel.IsDocumentPreviewVisible)
            {
                EnsureDocumentPreviewInflated();

                string? currentDocNo = _viewModel.SelectedItem?.DocNo?.Trim();
                if (!string.IsNullOrEmpty(_pendingPreviewHtml) &&
                    string.Equals(_pendingPreviewDocNo, currentDocNo, StringComparison.OrdinalIgnoreCase))
                {
                    ApplyHtmlToPreview(_pendingPreviewHtml);
                }
                else
                {
                    _ = LoadAndShowSelectedItemReportAsync();
                }
            }
            else
            {
                ResetPreviewState();
            }
        }
    }

    private void EnsureDocumentPreviewInflated()
    {
        if (_docPreviewInflated)
            return;

        DocumentHost.ControlTemplate = (ControlTemplate)Resources["DocumentPreviewTemplate"];
        _docPreviewInflated = true;
    }

    private WebView? GetPreviewWebView()
    {
        if (!_docPreviewInflated)
            return null;

        if (DocumentHost.Content is Element contentRoot &&
            contentRoot.FindByName("ReportPreviewWebView") is WebView namedWebView)
        {
            return namedWebView;
        }

        return FindFirstChild<WebView>(DocumentHost);
    }

    private static T? FindFirstChild<T>(Element parent) where T : Element
    {
        if (parent is T match)
            return match;

        if (parent is IVisualTreeElement visualElement)
        {
            foreach (var child in visualElement.GetVisualChildren())
            {
                if (child is Element childElement)
                {
                    var found = FindFirstChild<T>(childElement);
                    if (found is not null)
                        return found;
                }
            }
        }

        return null;
    }

    private void SetReportHtmlInPreview(string html, string? docNo)
    {
        _previewZoom = 1.0;
        _pendingPreviewHtml = html;
        _pendingPreviewDocNo = docNo?.Trim();
        _viewModel.IsDocumentPreviewVisible = true;
        EnsureDocumentPreviewInflated();
        ApplyHtmlToPreview(html);
    }

    private void ApplyHtmlToPreview(string htmlToLoad)
    {
        Dispatcher.Dispatch(async () =>
        {
            var webView = GetPreviewWebView();
            if (webView is null)
            {
                await Task.Delay(80);
                webView = GetPreviewWebView();
            }

            if (webView is null)
                return;

            webView.Scale = 1.0;
            webView.Source = new HtmlWebViewSource
            {
                Html = htmlToLoad,
                BaseUrl = "https://app.local/"
            };

#if ANDROID
            Dispatcher.Dispatch(() =>
            {
                if (webView.Handler?.PlatformView is Android.Webkit.WebView droidWebView)
                {
                    droidWebView.Settings.BuiltInZoomControls = true;
                    droidWebView.Settings.DisplayZoomControls = false;
                    droidWebView.Settings.SetSupportZoom(true);
                    droidWebView.Settings.UseWideViewPort = true;
                    droidWebView.Settings.LoadWithOverviewMode = true;
                }
            });
#endif
        });
    }

    private async Task LoadAndShowSelectedItemReportAsync()
    {
        var item = _viewModel.SelectedItem;
        if (item is null)
            return;

        _reportLoadCts?.Cancel();
        _reportLoadCts?.Dispose();
        var cts = new CancellationTokenSource(Timeout.InfiniteTimeSpan);
        _reportLoadCts = cts;

        string targetDocNo = item.DocNo?.Trim() ?? string.Empty;

        try
        {
            _viewModel.IsOpeningDetails = true;
            _viewModel.IsDocumentPreviewVisible = true;
            EnsureDocumentPreviewInflated();

            _pendingPreviewHtml = null;
            _pendingPreviewDocNo = targetDocNo;

            var webView = GetPreviewWebView();
            if (webView is not null)
            {
                webView.Source = new HtmlWebViewSource
                {
                    Html = $"<html><body style='font-family:sans-serif;padding:24px;color:#555;'>Loading report for <b>{WebUtility.HtmlEncode(targetDocNo)}</b>...</body></html>"
                };
            }

            string html = await BuildReportHtmlAsync(item, cts.Token);

            if (cts.IsCancellationRequested ||
                !string.Equals(_viewModel.SelectedItem?.DocNo?.Trim(), targetDocNo, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            SetReportHtmlInPreview(html, targetDocNo);
        }
        catch (OperationCanceledException) when (
            cts.IsCancellationRequested &&
            (!_viewModel.IsDocumentPreviewVisible ||
             !string.Equals(_viewModel.SelectedItem?.DocNo?.Trim(), targetDocNo, StringComparison.OrdinalIgnoreCase)))
        {
            // Superseded by newer selection or preview closed
        }
        catch
        {
            if (!_viewModel.IsDocumentPreviewVisible)
                return;

            _viewModel.IsDocumentPreviewVisible = false;

            string failedDocType = _viewModel.SelectedItem?.Doctype?.Trim() ?? string.Empty;
            bool failedIsRop = string.Equals(failedDocType, "ROP", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(failedDocType, "RELEASEOFPAYMENT", StringComparison.OrdinalIgnoreCase);

            if (failedIsRop)
            {
                _viewModel.SetRopReportState(isRop: true, hasReport: false);
            }

            bool reload = await DisplayAlert(
                "Unable to Load Report",
                FriendlyReportErrorMessage,
                "Reload",
                "Close");

            if (reload &&
                _viewModel.SelectedItem is not null &&
                string.Equals(_viewModel.SelectedItem.DocNo?.Trim(), targetDocNo, StringComparison.OrdinalIgnoreCase))
            {
                await LoadAndShowSelectedItemReportAsync();
            }
        }
        finally
        {
            if (ReferenceEquals(_reportLoadCts, cts))
            {
                _viewModel.IsOpeningDetails = false;
                _reportLoadCts = null;
                cts.Dispose();
            }
        }
    }

    private async Task<string> BuildReportHtmlAsync(ApprovalWorkFlowItem item, CancellationToken ct = default)
    {
        string html = string.Empty;
        string docType = item.Doctype?.Trim() ?? string.Empty;
        bool isRop = string.Equals(docType, "ROP", StringComparison.OrdinalIgnoreCase)
                  || string.Equals(docType, "RELEASEOFPAYMENT", StringComparison.OrdinalIgnoreCase);
        bool isPo = string.Equals(docType, "PO", StringComparison.OrdinalIgnoreCase);
        bool isPr = string.Equals(docType, "PR", StringComparison.OrdinalIgnoreCase)
                 || string.Equals(docType, "PURCHREQ", StringComparison.OrdinalIgnoreCase);
        bool isTravel = string.Equals(docType, "TRAVEL", StringComparison.OrdinalIgnoreCase);

        if (isRop && _ropReportService is not null)
        {
            var report = await _ropReportService.LoadRopReportAsync(item.DocNo, ct);
            bool hasReport = report is not null && report.Rows is { Count: > 0 };
            await MainThread.InvokeOnMainThreadAsync(() =>
                _viewModel.SetRopReportState(isRop: true, hasReport: hasReport));
            html = report?.HtmlPreview ?? string.Empty;
        }
        else if (isPo && _poReportService is not null)
        {
            await MainThread.InvokeOnMainThreadAsync(() =>
                _viewModel.SetRopReportState(isRop: false, hasReport: true));
            var report = await _poReportService.LoadPoReportAsync(item.DocNo, ct);
            html = report?.HtmlPreview ?? string.Empty;
        }
        else if (isPr && _prReportService is not null)
        {
            await MainThread.InvokeOnMainThreadAsync(() =>
                _viewModel.SetRopReportState(isRop: false, hasReport: true));
            var report = await _prReportService.LoadPrReportAsync(item.DocNo, ct);
            html = report?.HtmlPreview ?? string.Empty;
        }
        else if (isTravel && _travelReportService is not null)
        {
            await MainThread.InvokeOnMainThreadAsync(() =>
                _viewModel.SetRopReportState(isRop: false, hasReport: true));
            var report = await _travelReportService.LoadTravelReportAsync(item.DocNo, ct);
            html = report?.HtmlPreview ?? string.Empty;
        }
        else
        {
            await MainThread.InvokeOnMainThreadAsync(() =>
                _viewModel.SetRopReportState(isRop: isRop, hasReport: !isRop));
        }

        if (!string.IsNullOrWhiteSpace(html))
            return html;

        string docTypeLabel = string.IsNullOrWhiteSpace(item.Doctype) ? "Approval" : item.Doctype;
        string summaryHtml = WebUtility.HtmlEncode(item.LineItemsDisplay ?? string.Empty).Replace("\n", "<br/>");

        return $@"
        <html><body style='font-family:sans-serif;padding:24px;'>
            <h2 style='color:#9C1D1F;margin-bottom:4px;'>Orient Energy Systems</h2>
            <p style='color:#555;margin-top:0;'>{WebUtility.HtmlEncode(docTypeLabel)} Document — {WebUtility.HtmlEncode(item.DocNo)} ({WebUtility.HtmlEncode(item.Status)})</p>
            <hr style='border:1px solid #9C1D1F;'/>
            <h3>{WebUtility.HtmlEncode(item.DisplayTitle)}</h3>
            <table border='1' cellpadding='8' cellspacing='0' style='width:100%;border-collapse:collapse;font-size:13px;'>
                <tr><td><b>Requested By</b></td><td>{WebUtility.HtmlEncode(item.SubmitByName)}</td></tr>
                <tr><td><b>Department</b></td><td>{WebUtility.HtmlEncode(item.DeptName)}</td></tr>
                <tr><td><b>Date</b></td><td>{WebUtility.HtmlEncode(item.FormattedDocDate)}</td></tr>
                <tr><td><b>Pool / Project</b></td><td>{WebUtility.HtmlEncode(item.CostCenterDisplay)}</td></tr>
                <tr><td><b>Vendor / Supplier</b></td><td>{WebUtility.HtmlEncode(item.SupplierDisplay)}</td></tr>
                <tr><td><b>Total Amount</b></td><td><b>{WebUtility.HtmlEncode(item.FormattedAmount)}</b></td></tr>
            </table>
            <h4>Workflow Summary</h4>
            <p>{summaryHtml}</p>
            <h4>Remarks</h4>
            <p>{WebUtility.HtmlEncode(item.RemarksDisplay)}</p>
        </body></html>";
    }

    private async void OnPrintDocumentClicked(object? sender, EventArgs e)
    {
        var item = _viewModel.SelectedItem;
        if (item is null)
            return;

        using var printCts = new CancellationTokenSource(Timeout.InfiniteTimeSpan);

        try
        {
            _viewModel.IsOpeningDetails = true;
            string html = await BuildReportHtmlAsync(item, printCts.Token);
            SetReportHtmlInPreview(html, item.DocNo);

#if ANDROID
            var context = Platform.CurrentActivity ?? Android.App.Application.Context;
            _activePrintWebView = new Android.Webkit.WebView(context);
            _activePrintWebView.Settings.JavaScriptEnabled = false;
            _activePrintWebView.Settings.LoadWithOverviewMode = true;
            _activePrintWebView.Settings.UseWideViewPort = true;
            _activePrintWebView.SetWebViewClient(new PrintWebViewClient(context, item.DocNo, () => _activePrintWebView = null));
            _activePrintWebView.LoadDataWithBaseURL("https://app.local/", html, "text/html", "UTF-8", null);
#endif
        }
        catch
        {
            await DisplayAlert(
                "Unable to Load Report",
                FriendlyReportErrorMessage,
                "OK");
        }
        finally
        {
            _viewModel.IsOpeningDetails = false;
        }
    }

    private async void OnOpenPdfClicked(object? sender, EventArgs e)
    {
        await LoadAndShowSelectedItemReportAsync();
    }

    private async void OnZoomInClicked(object? sender, EventArgs e)
    {
        _previewZoom = Math.Min(3.0, Math.Round(_previewZoom + 0.2, 2));
        await ApplyPreviewZoomAsync();
    }

    private async void OnZoomOutClicked(object? sender, EventArgs e)
    {
        _previewZoom = Math.Max(0.6, Math.Round(_previewZoom - 0.2, 2));
        await ApplyPreviewZoomAsync();
    }

    private async void OnZoomResetClicked(object? sender, EventArgs e)
    {
        _previewZoom = 1.0;
        await ApplyPreviewZoomAsync();
    }

    private async Task ApplyPreviewZoomAsync()
    {
        var webView = GetPreviewWebView();
        if (webView is null)
            return;

        string zoomValue = _previewZoom.ToString("0.0#", CultureInfo.InvariantCulture);
        string js = $@"
            (function() {{
                document.body.style.zoom = '{zoomValue}';
                document.body.style.transformOrigin = 'top left';
            }})();";

        try
        {
            await webView.EvaluateJavaScriptAsync(js);
        }
        catch
        {
            webView.Scale = _previewZoom;
        }
    }

#if ANDROID
    private sealed class PrintWebViewClient : Android.Webkit.WebViewClient
    {
        private readonly Android.Content.Context _context;
        private readonly string _docName;
        private readonly Action _onCompleted;

        public PrintWebViewClient(Android.Content.Context context, string docName, Action onCompleted)
        {
            _context = context;
            _docName = docName;
            _onCompleted = onCompleted;
        }

        public override void OnPageFinished(Android.Webkit.WebView? view, string? url)
        {
            base.OnPageFinished(view, url);
            if (view is null) return;

            var printManager = (Android.Print.PrintManager?)_context.GetSystemService(Android.Content.Context.PrintService);
            var printAdapter = view.CreatePrintDocumentAdapter(_docName);
            printManager?.Print(_docName, printAdapter, new Android.Print.PrintAttributes.Builder().Build());
            _onCompleted();
        }
    }
#endif
}
