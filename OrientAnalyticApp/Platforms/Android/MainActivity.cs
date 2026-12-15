using Android;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using AndroidX.Core.App;
using AndroidX.Core.Content;
using OrientAnalyticApp.Platforms.Android;
using OrientAnalyticApp.Services;
#if ANDROID
using Plugin.Firebase;
using Plugin.Firebase.Core.Platforms.Android;
#endif

namespace OrientAnalyticApp
{
    [Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
    public class MainActivity : MauiAppCompatActivity
    {
        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);

#if ANDROID
            CrossFirebase.Initialize(this, () => Platform.CurrentActivity);
#endif

            RequestNotificationPermissionIfNeeded();
            HandleNotificationIntent(Intent);
        }

        protected override void OnNewIntent(Intent? intent)
        {
            base.OnNewIntent(intent);
            HandleNotificationIntent(intent);
        }

        private void RequestNotificationPermissionIfNeeded()
        {
            if (Build.VERSION.SdkInt >= BuildVersionCodes.Tiramisu &&
                ContextCompat.CheckSelfPermission(this, Manifest.Permission.PostNotifications) != Permission.Granted)
            {
                ActivityCompat.RequestPermissions(this, new[] { Manifest.Permission.PostNotifications }, 1001);
            }
        }

        private static void HandleNotificationIntent(Intent? intent)
        {
            if (intent is null)
                return;

            string? doctype = intent.GetStringExtra(ApprovalCheckWorker.ExtraDoctype)?.Trim()
                ?? intent.Extras?.GetString("doctype")?.Trim()
                ?? intent.Extras?.GetString("Doctype")?.Trim()
                ?? intent.Extras?.GetString("docType")?.Trim()
                ?? intent.Extras?.GetString("doc_type")?.Trim();

            string? docNo = intent.GetStringExtra(ApprovalCheckWorker.ExtraDocNo)?.Trim()
                ?? intent.Extras?.GetString("documentNo")?.Trim()
                ?? intent.Extras?.GetString("DocumentNo")?.Trim()
                ?? intent.Extras?.GetString("docno")?.Trim()
                ?? intent.Extras?.GetString("DocNo")?.Trim()
                ?? intent.Extras?.GetString("docNo")?.Trim()
                ?? intent.Extras?.GetString("doc_no")?.Trim();

            // Fallback: FCM notification title/body extras agar custom data keys na aayin
            string title = intent.Extras?.GetString("gcm.notification.title")
                ?? intent.Extras?.GetString("google.c.a.c_l")
                ?? string.Empty;
            string body = intent.Extras?.GetString("gcm.notification.body")
                ?? string.Empty;

            if (string.IsNullOrWhiteSpace(doctype) && !string.IsNullOrWhiteSpace(title))
            {
                doctype = ExtractDoctypeFromText(title);
            }

            if (string.IsNullOrWhiteSpace(docNo) && !string.IsNullOrWhiteSpace(body))
            {
                var match = System.Text.RegularExpressions.Regex.Match(body, @"#([A-Za-z0-9\-_]+)");
                if (match.Success)
                    docNo = match.Groups[1].Value;
            }

            if (string.IsNullOrWhiteSpace(doctype) && string.IsNullOrWhiteSpace(docNo))
                return;

            ApprovalNotificationState.PendingNavigationDoctype = doctype?.ToUpperInvariant();
            ApprovalNotificationState.PendingNavigationDocNo = docNo;

            MainThread.BeginInvokeOnMainThread(async () =>
            {
                if (Shell.Current is null)
                    return;

                string targetDoctype = ApprovalNotificationState.PendingNavigationDoctype ?? string.Empty;
                string targetDocNo = ApprovalNotificationState.PendingNavigationDocNo ?? string.Empty;

                ApprovalNotificationState.PendingNavigationDoctype = null;
                ApprovalNotificationState.PendingNavigationDocNo = null;

                if (!string.IsNullOrWhiteSpace(targetDoctype))
                {
                    string route = string.IsNullOrWhiteSpace(targetDocNo)
                        ? $"ApprovalListPage?doctype={Uri.EscapeDataString(targetDoctype)}"
                        : $"ApprovalListPage?doctype={Uri.EscapeDataString(targetDoctype)}&docno={Uri.EscapeDataString(targetDocNo)}";

                    await Shell.Current.GoToAsync(route);
                }
            });
        }

        private static string? ExtractDoctypeFromText(string text)
        {
            if (text.Contains("Travel", StringComparison.OrdinalIgnoreCase)) return "TRAVEL";
            if (text.Contains("Purchase Order", StringComparison.OrdinalIgnoreCase) || text.Contains("PO", StringComparison.OrdinalIgnoreCase)) return "PO";
            if (text.Contains("Purchase Requisition", StringComparison.OrdinalIgnoreCase) || text.Contains("PR", StringComparison.OrdinalIgnoreCase)) return "PR";
            if (text.Contains("ROP", StringComparison.OrdinalIgnoreCase) || text.Contains("Payment", StringComparison.OrdinalIgnoreCase)) return "ROP";
            if (text.Contains("Gate Pass", StringComparison.OrdinalIgnoreCase) || text.Contains("Gatepass", StringComparison.OrdinalIgnoreCase)) return "GATEPASS";
            if (text.Contains("Leave", StringComparison.OrdinalIgnoreCase)) return "LEAVEREQUEST";
            return null;
        }
    }
}