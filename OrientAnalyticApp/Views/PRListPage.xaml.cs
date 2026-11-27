using System.Diagnostics;
using OrientAnalyticApp.ViewModels;

namespace OrientAnalyticApp.Views;

public partial class PRListPage : ContentPage
{
    private readonly PRListViewModel _viewModel;
    private readonly Stopwatch _sw = Stopwatch.StartNew();
    private bool _modalInflated;
    private bool _docPreviewInflated;

#if ANDROID
    private Android.Webkit.WebView? _activePrintWebView;
#endif

    public PRListPage(PRListViewModel viewModel)
    {
        Debug.WriteLine($"[NAV-DEBUG] 4. PRListPage Ctor START at {_sw.ElapsedMilliseconds}ms");
        InitializeComponent();
        Debug.WriteLine($"[NAV-DEBUG] 5. PRListPage XAML Parse DONE at {_sw.ElapsedMilliseconds}ms");

        _viewModel = viewModel;
        BindingContext = viewModel;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        Debug.WriteLine($"[NAV-DEBUG] 6. PRListPage OnAppearing at {_sw.ElapsedMilliseconds}ms");

        _viewModel.IsDetailsModalVisible = false;
        _viewModel.IsDocumentPreviewVisible = false;
        await _viewModel.InitializeAsync();
        Debug.WriteLine($"[NAV-DEBUG] 7. PRListPage Rows Ready at {_sw.ElapsedMilliseconds}ms");
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PRListViewModel.IsDetailsModalVisible) &&
            _viewModel.IsDetailsModalVisible &&
            !_modalInflated)
        {
            ModalHost.ControlTemplate = (ControlTemplate)Resources["DetailsModalTemplate"];
            _modalInflated = true;
        }
        else if (e.PropertyName == nameof(PRListViewModel.IsDocumentPreviewVisible) &&
                 _viewModel.IsDocumentPreviewVisible &&
                 !_docPreviewInflated)
        {
            DocumentHost.ControlTemplate = (ControlTemplate)Resources["DocumentPreviewTemplate"];
            _docPreviewInflated = true;
        }
    }

    private void OnPrintDocumentClicked(object? sender, EventArgs e)
    {
        var pr = _viewModel.SelectedRequisition;
        if (pr is null)
            return;

#if ANDROID
        var context = Platform.CurrentActivity ?? Android.App.Application.Context;
        _activePrintWebView = new Android.Webkit.WebView(context);

        string html = $@"
            <html><body style='font-family:sans-serif;padding:24px;'>
                <h2 style='color:#9C1D1F;margin-bottom:4px;'>Orient Energy Systems</h2>
                <p style='color:#555;margin-top:0;'>Purchase Requisition — {System.Net.WebUtility.HtmlEncode(pr.PrNumber)} ({System.Net.WebUtility.HtmlEncode(pr.Status)})</p>
                <hr style='border:1px solid #9C1D1F;'/>
                <h3>{System.Net.WebUtility.HtmlEncode(pr.Title)}</h3>
                <table border='1' cellpadding='8' cellspacing='0' style='width:100%;border-collapse:collapse;font-size:13px;'>
                    <tr><td><b>Requested By</b></td><td>{System.Net.WebUtility.HtmlEncode(pr.RequestedBy)}</td></tr>
                    <tr><td><b>Department</b></td><td>{System.Net.WebUtility.HtmlEncode(pr.Department)}</td></tr>
                    <tr><td><b>Date</b></td><td>{System.Net.WebUtility.HtmlEncode(pr.Date)}</td></tr>
                    <tr><td><b>Cost Center</b></td><td>{System.Net.WebUtility.HtmlEncode(pr.CostCenter)}</td></tr>
                    <tr><td><b>Supplier</b></td><td>{System.Net.WebUtility.HtmlEncode(pr.Supplier)}</td></tr>
                    <tr><td><b>Estimated Amount</b></td><td><b>{System.Net.WebUtility.HtmlEncode(pr.EstimatedAmount)}</b></td></tr>
                </table>
                <h4>Items Summary</h4>
                <p>{System.Net.WebUtility.HtmlEncode(pr.ItemsSummary)}</p>
                <h4>Remarks</h4>
                <p>{System.Net.WebUtility.HtmlEncode(pr.Remarks)}</p>
            </body></html>";

        _activePrintWebView.SetWebViewClient(new PrintWebViewClient(context, pr.PrNumber, () => _activePrintWebView = null));
        _activePrintWebView.LoadDataWithBaseURL(null, html, "text/html", "UTF-8", null);
#endif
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