using OrientAnalyticApp.Services;
using OrientAnalyticApp.Views;
#if ANDROID
using Plugin.Firebase.CloudMessaging;
using Plugin.Firebase.CloudMessaging.EventArgs;
#endif

namespace OrientAnalyticApp
{
    public partial class App : Application
    {
        private readonly IServiceProvider _services;

        public App(IServiceProvider services)
        {
            InitializeComponent();
            _services = services;

            _services.GetRequiredService<IThemeService>().ApplySavedTheme();
            this.PageAppearing += OnPageAppearing;

#if ANDROID
            CrossFirebaseCloudMessaging.Current.NotificationTapped += OnFirebaseNotificationTapped;
#endif
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            return new Window(_services.GetRequiredService<AppShell>());
        }

        private void OnPageAppearing(object? sender, Page page)
        {
            if (page is not ContentPage contentPage)
                return;

            if (contentPage.Content is Grid rootGrid &&
                rootGrid.StyleId == "GlobalNetworkBannerWrapper")
            {
                return;
            }

            if (contentPage.Content is null)
                return;

            var originalContent = contentPage.Content;
            contentPage.Content = null;

            var networkService = _services.GetService<NetworkStatusService>();
            var banner = new NetworkStatusBanner();
            if (networkService is not null)
            {
                banner.BindingContext = networkService;
            }

            var wrapperGrid = new Grid
            {
                StyleId = "GlobalNetworkBannerWrapper"
            };

            banner.ZIndex = 99;
            wrapperGrid.Children.Add(originalContent);
            wrapperGrid.Children.Add(banner);

            contentPage.Content = wrapperGrid;
        }

#if ANDROID
#if ANDROID
        private void OnFirebaseNotificationTapped(object? sender, FCMNotificationTappedEventArgs e)
        {
            var data = e.Notification?.Data;

            string? doctype = data is not null ? GetPayloadValue(data, "doctype", "Doctype", "docType", "doc_type") : null;
            string? docNo = data is not null ? GetPayloadValue(data, "docno", "DocNo", "docNo", "doc_no") : null;

            string title = e.Notification?.Title ?? string.Empty;
            string body = e.Notification?.Body ?? string.Empty;

            if (string.IsNullOrWhiteSpace(doctype) && !string.IsNullOrWhiteSpace(title))
            {
                if (title.Contains("Travel", StringComparison.OrdinalIgnoreCase)) doctype = "TRAVEL";
                else if (title.Contains("Purchase Order", StringComparison.OrdinalIgnoreCase) || title.Contains("PO", StringComparison.OrdinalIgnoreCase)) doctype = "PO";
                else if (title.Contains("Purchase Requisition", StringComparison.OrdinalIgnoreCase) || title.Contains("PR", StringComparison.OrdinalIgnoreCase)) doctype = "PR";
                else if (title.Contains("ROP", StringComparison.OrdinalIgnoreCase) || title.Contains("Payment", StringComparison.OrdinalIgnoreCase)) doctype = "ROP";
                else if (title.Contains("Gate Pass", StringComparison.OrdinalIgnoreCase) || title.Contains("Gatepass", StringComparison.OrdinalIgnoreCase)) doctype = "GATEPASS";
                else if (title.Contains("Leave", StringComparison.OrdinalIgnoreCase)) doctype = "LEAVEREQUEST";
            }

            if (string.IsNullOrWhiteSpace(docNo) && !string.IsNullOrWhiteSpace(body))
            {
                var match = System.Text.RegularExpressions.Regex.Match(body, @"#([A-Za-z0-9\-_]+)");
                if (match.Success)
                    docNo = match.Groups[1].Value;
            }

            Console.WriteLine($"ORIENT_DBG FCM_TAP doctype='{doctype}', docNo='{docNo}', title='{title}', body='{body}'");

            if (string.IsNullOrWhiteSpace(doctype) && string.IsNullOrWhiteSpace(docNo))
                return;

            string normalizedDoctype = doctype?.Trim().ToUpperInvariant() ?? string.Empty;
            string? normalizedDocNo = docNo?.Trim();

            ApprovalNotificationState.PendingNavigationDoctype = normalizedDoctype;
            ApprovalNotificationState.PendingNavigationDocNo = normalizedDocNo;

            MainThread.BeginInvokeOnMainThread(async () =>
            {
                if (Shell.Current is null)
                    return;

                string targetDoctype = ApprovalNotificationState.PendingNavigationDoctype ?? string.Empty;
                string targetDocNo = ApprovalNotificationState.PendingNavigationDocNo ?? string.Empty;

                if (string.IsNullOrWhiteSpace(targetDoctype))
                    return;

                ApprovalNotificationState.PendingNavigationDoctype = null;
                ApprovalNotificationState.PendingNavigationDocNo = null;

                string route = string.IsNullOrWhiteSpace(targetDocNo)
                    ? $"ApprovalListPage?doctype={Uri.EscapeDataString(targetDoctype)}"
                    : $"ApprovalListPage?doctype={Uri.EscapeDataString(targetDoctype)}&docno={Uri.EscapeDataString(targetDocNo)}";

                Console.WriteLine($"ORIENT_DBG FCM_TAP navigating to '{route}'");
                await Shell.Current.GoToAsync(route);
            });
        }
#endif

        private static string? GetPayloadValue(IDictionary<string, string> data, params string[] keys)
        {
            foreach (var key in keys)
            {
                if (data.TryGetValue(key, out var val) && !string.IsNullOrWhiteSpace(val))
                    return val;

                var matched = data.FirstOrDefault(kv => string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase));
                if (!string.IsNullOrWhiteSpace(matched.Value))
                    return matched.Value;
            }

            return null;
        }
#endif
    }
}