#if ANDROID
using Android.Graphics.Pdf;
using Android.Webkit;
using OrientAnalyticApp.Platforms.Android;
using AGraphics = global::Android.Graphics;
using IOPath = System.IO.Path;

namespace OrientAnalyticApp.Services;

public static class AndroidHtmlPdfExporter
{
    public static async Task<List<string>> ExportHtmlToPdfPageImagesAsync(string html, string documentName)
    {
        var tcs = new TaskCompletionSource<List<string>>(TaskCreationOptions.RunContinuationsAsynchronously);

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        await using var reg = cts.Token.Register(() => tcs.TrySetResult(new List<string>()));

        MainThread.BeginInvokeOnMainThread(() =>
        {
            try
            {
                var context = Platform.CurrentActivity ?? global::Android.App.Application.Context;

                const int pdfPageWidth = 1200;
                const int pdfPageHeight = 1697;

                var webView = new global::Android.Webkit.WebView(context)
                {
                    Settings =
                    {
                        JavaScriptEnabled = true,
                        LoadWithOverviewMode = true,
                        UseWideViewPort = true
                    }
                };

                int widthMeasureSpec = global::Android.Views.View.MeasureSpec.MakeMeasureSpec(
                    pdfPageWidth, global::Android.Views.MeasureSpecMode.Exactly);
                int heightMeasureSpec = global::Android.Views.View.MeasureSpec.MakeMeasureSpec(
                    0, global::Android.Views.MeasureSpecMode.Unspecified);

                webView.Measure(widthMeasureSpec, heightMeasureSpec);
                webView.Layout(0, 0, pdfPageWidth, pdfPageHeight);

                string safeName = SanitizeFileName(documentName);
                string pdfPath = IOPath.Combine(FileSystem.CacheDirectory, $"{safeName}.pdf");

                if (File.Exists(pdfPath))
                {
                    File.Delete(pdfPath);
                }

                webView.SetWebViewClient(new HtmlToPdfClient(webView, pdfPath, pdfPageWidth, pdfPageHeight, tcs));
                webView.LoadDataWithBaseURL(null, html, "text/html", "UTF-8", null);
            }
            catch (Exception ex)
            {
                tcs.TrySetException(ex);
            }
        });

        return await tcs.Task;
    }

    // Keep SanitizeFileName and HtmlToPdfClient below unchanged

    private static string SanitizeFileName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "Report";

        foreach (char c in IOPath.GetInvalidFileNameChars())
        {
            name = name.Replace(c, '_');
        }

        return name;
    }

    private sealed class HtmlToPdfClient : WebViewClient
    {
        private readonly global::Android.Webkit.WebView _webView;
        private readonly string _pdfPath;
        private readonly int _pageWidth;
        private readonly int _pageHeight;
        private readonly TaskCompletionSource<List<string>> _tcs;
        private bool _rendered;

        public HtmlToPdfClient(
            global::Android.Webkit.WebView webView,
            string pdfPath,
            int pageWidth,
            int pageHeight,
            TaskCompletionSource<List<string>> tcs)
        {
            _webView = webView;
            _pdfPath = pdfPath;
            _pageWidth = pageWidth;
            _pageHeight = pageHeight;
            _tcs = tcs;
        }

        public override void OnPageFinished(global::Android.Webkit.WebView? view, string? url)
        {
            base.OnPageFinished(view, url);
            if (_rendered)
                return;

            _rendered = true;

            _webView.PostDelayed(() =>
            {
                PdfDocument? pdfDoc = null;
                AGraphics.Bitmap? fullBitmap = null;

                try
                {
                    int contentHeight = Math.Max(
                        _pageHeight,
                        (int)(_webView.ContentHeight * (_webView.Resources?.DisplayMetrics?.Density ?? 1f)));

                    contentHeight = Math.Min(contentHeight, 12000);
int wSpec = global::Android.Views.View.MeasureSpec.MakeMeasureSpec(
    _pageWidth, global::Android.Views.MeasureSpecMode.Exactly);
int hSpec = global::Android.Views.View.MeasureSpec.MakeMeasureSpec(
    contentHeight, global::Android.Views.MeasureSpecMode.Exactly);

                    _webView.Measure(wSpec, hSpec);
                    _webView.Layout(0, 0, _pageWidth, contentHeight);

                    fullBitmap = AGraphics.Bitmap.CreateBitmap(
                        _pageWidth, contentHeight, AGraphics.Bitmap.Config.Argb8888!);

                    if (fullBitmap is null)
                    {
                        _tcs.TrySetResult(new List<string>());
                        return;
                    }

                    using var fullCanvas = new AGraphics.Canvas(fullBitmap);
                    fullCanvas.DrawColor(AGraphics.Color.White);
                    _webView.Draw(fullCanvas);

                    pdfDoc = new PdfDocument();
                    int totalPages = Math.Max(1, (int)Math.Ceiling((double)contentHeight / _pageHeight));

                    for (int pageIndex = 0; pageIndex < totalPages; pageIndex++)
                    {
                        var pageInfo = new PdfDocument.PageInfo.Builder(_pageWidth, _pageHeight, pageIndex + 1).Create();
                        PdfDocument.Page? page = pdfDoc.StartPage(pageInfo);
                        if (page is null)
                            continue;

                        int topOffset = -(pageIndex * _pageHeight);
                        page.Canvas?.DrawBitmap(fullBitmap, 0f, topOffset, null);
                        pdfDoc.FinishPage(page);
                    }

                    using var outStream = new FileStream(_pdfPath, FileMode.Create, FileAccess.Write);
                    pdfDoc.WriteTo(outStream);
                    outStream.Flush();

                    pdfDoc.Close();
                    pdfDoc = null;

                    var pageImagePaths = PdfPageRenderer.RenderPdfPagesToPngs(_pdfPath, targetWidthPx: 1400);
                    _tcs.TrySetResult(pageImagePaths);
                }
                catch (Exception ex)
                {
                    _tcs.TrySetException(ex);
                }
                finally
                {
                    pdfDoc?.Close();
                    fullBitmap?.Recycle();
                    fullBitmap?.Dispose();

                    try
                    {
                        _webView.StopLoading();
                        _webView.Destroy();
                    }
                    catch
                    {
                        // Ignore cleanup errors
                    }
                }
            }, 500);
        }
    }
}
#endif