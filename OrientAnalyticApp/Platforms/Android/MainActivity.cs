using Android;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using AndroidX.Core.App;
using AndroidX.Core.Content;
using OrientAnalyticApp.Platforms.Android;
using OrientAnalyticApp.Services;

namespace OrientAnalyticApp
{
    [Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
    public class MainActivity : MauiAppCompatActivity
    {
        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);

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
            string? doctype = intent?.GetStringExtra(ApprovalCheckWorker.ExtraDoctype);
            if (string.IsNullOrWhiteSpace(doctype))
                return;

            ApprovalNotificationState.PendingNavigationDoctype = doctype;

            MainThread.BeginInvokeOnMainThread(async () =>
            {
                if (Shell.Current is not null)
                {
                    string target = ApprovalNotificationState.PendingNavigationDoctype ?? string.Empty;
                    ApprovalNotificationState.PendingNavigationDoctype = null;

                    if (!string.IsNullOrWhiteSpace(target))
                    {
                        await Shell.Current.GoToAsync($"ApprovalListPage?doctype={Uri.EscapeDataString(target)}");
                    }
                }
            });
        }
    }
}