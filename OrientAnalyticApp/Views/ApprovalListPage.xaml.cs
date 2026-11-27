using System.ComponentModel;
using System.Net;
using OrientAnalyticApp.ViewModels;

namespace OrientAnalyticApp.Views;

public partial class ApprovalListPage : ContentPage
{
    private readonly ApprovalListViewModel _viewModel;
    private bool _modalInflated;
    private bool _docPreviewInflated;

#if ANDROID
    private Android.Webkit.WebView? _activePrintWebView;
#endif

    public ApprovalListPage(ApprovalListViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();

        _viewModel.IsDetailsModalVisible = false;
        _viewModel.IsDocumentPreviewVisible = false;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ApprovalListViewModel.IsDetailsModalVisible) &&
            _viewModel.IsDetailsModalVisible &&
            !_modalInflated)
        {
            ModalHost.ControlTemplate = (ControlTemplate)Resources["DetailsModalTemplate"];
            _modalInflated = true;
        }
        else if (e.PropertyName == nameof(ApprovalListViewModel.IsDocumentPreviewVisible) &&
                 _viewModel.IsDocumentPreviewVisible &&
                 !_docPreviewInflated)
        {
            DocumentHost.ControlTemplate = (ControlTemplate)Resources["DocumentPreviewTemplate"];
            _docPreviewInflated = true;
        }
    }

    private void OnPrintDocumentClicked(object? sender, EventArgs e)
    {
        var item = _viewModel.SelectedItem;
        if (item is null)
            return;

#if ANDROID
        var context = Platform.CurrentActivity ?? Android.App.Application.Context;
        _activePrintWebView = new Android.Webkit.WebView(context);

        string docTypeLabel = string.IsNullOrWhiteSpace(item.Doctype) ? "Approval" : item.Doctype;
        string summaryHtml = WebUtility.HtmlEncode(item.LineItemsDisplay).Replace("\n", "<br/>");

        string html = $@"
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

        _activePrintWebView.SetWebViewClient(new PrintWebViewClient(context, item.DocNo, () => _activePrintWebView = null));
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