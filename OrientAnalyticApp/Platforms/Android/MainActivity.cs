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

            string? doctype = intent.GetStringExtra(ApprovalCheckWorker.ExtraDoctype)?.Trim();
            string? docNo = intent.GetStringExtra(ApprovalCheckWorker.ExtraDocNo)?.Trim();

            if (string.IsNullOrWhiteSpace(doctype) && string.IsNullOrWhiteSpace(docNo))
                return;

            ApprovalNotificationState.PendingNavigationDoctype = doctype;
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
    }
}