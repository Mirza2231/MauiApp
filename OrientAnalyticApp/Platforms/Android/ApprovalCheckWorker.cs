using Android.App;
using Android.Content;
using Android.OS;
using AndroidX.Core.App;
using AndroidX.Work;
using Java.Util.Concurrent;
using OrientAnalyticApp.Models;
using OrientAnalyticApp.Services;

namespace OrientAnalyticApp.Platforms.Android;

public class ApprovalCheckWorker : Worker
{
    public const string ChannelId = "orient_approval_channel";
    public const string ExtraDoctype = "notification_doctype";
    public const string ExtraDocNo = "notification_docno";

    private static readonly string[] ActiveDoctypes =
    {
        "PR", "PO", "ROP", "Travel", "Gate Pass", "Leave Request", "Payment"
    };

    public ApprovalCheckWorker(Context context, WorkerParameters workerParams)
        : base(context, workerParams)
    {
    }

    public override Result DoWork()
    {
        try
        {
            bool isLoggedIn = Preferences.Default.Get("IsLoggedIn", false);
            string userId = Preferences.Default.Get("UserId", string.Empty);

            if (!isLoggedIn || string.IsNullOrWhiteSpace(userId))
                return Result.InvokeSuccess();

            var apiService = IPlatformApplication.Current?.Services.GetService<ApiServices>()
                  ?? new ApiServices(new HttpClient());

            var tasks = ActiveDoctypes.Select(dt =>
                apiService.GetApprovalWorkFlowDataAsync(userId, dt, forceRefresh: true));

            var results = Task.WhenAll(tasks).GetAwaiter().GetResult();

            var latestItems = results
                .Where(list => list is not null)
                .SelectMany(list => list)
                .ToList();

            if (latestItems is null || latestItems.Count == 0)
                return Result.InvokeSuccess();

            var knownDocNos = ApprovalNotificationState.GetKnownDocNos();

            if (knownDocNos.Count == 0)
            {
                ApprovalNotificationState.SaveKnownDocNos(latestItems);
                return Result.InvokeSuccess();
            }

            var newItems = latestItems
                .Where(x => !string.IsNullOrWhiteSpace(x.DocNo) && !knownDocNos.Contains(x.DocNo.Trim()))
                .ToList();

            if (newItems.Count > 0)
            {
                ApprovalNotificationState.SaveKnownDocNos(latestItems);

                foreach (var item in newItems)
                {
                    string docNo = item.DocNo.Trim();
                    string category = string.IsNullOrWhiteSpace(item.Doctype) ? "Approval" : item.Doctype.Trim();
                    string title = $"New {category} Request";
                    string body = $"New request came in {category} ({docNo} - {item.SubmitByName})";

                    ShowNotification(ApplicationContext, title, body, category, docNo, docNo.GetHashCode());
                }
            }

            return Result.InvokeSuccess();
        }
        catch
        {
            return Result.InvokeRetry();
        }
    }

    public static void ShowNotification(
        Context context,
        string title,
        string message,
        string doctype,
        string docNo,
        int notificationId)
    {
        var manager = (NotificationManager?)context.GetSystemService(Context.NotificationService);
        if (manager is null)
            return;

        if (Build.VERSION.SdkInt >= BuildVersionCodes.O)
        {
            var channel = new NotificationChannel(ChannelId, "Approval Requests", NotificationImportance.High)
            {
                Description = "Notifications for new approval requests"
            };
            manager.CreateNotificationChannel(channel);
        }

        var intent = new Intent(context, typeof(MainActivity));
        intent.SetFlags(ActivityFlags.SingleTop | ActivityFlags.ClearTop);
        intent.PutExtra(ExtraDoctype, doctype);
        intent.PutExtra(ExtraDocNo, docNo);

        var pendingFlags = PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable;
        var pendingIntent = PendingIntent.GetActivity(context, notificationId, intent, pendingFlags);

        var builder = new NotificationCompat.Builder(context, ChannelId)
            .SetSmallIcon(Resource.Mipmap.appicom)
            .SetContentTitle(title)
            .SetContentText(message)
            .SetStyle(new NotificationCompat.BigTextStyle().BigText(message))
            .SetPriority(NotificationCompat.PriorityHigh)
            .SetAutoCancel(true)
            .SetContentIntent(pendingIntent);

        manager.Notify(notificationId, builder.Build());
    }
}

public class AndroidApprovalNotificationService : IApprovalNotificationService
{
    private const string UniqueWorkName = "OrientApprovalPeriodicSync";

    public void StartBackgroundSync()
    {
        var context = global::Android.App.Application.Context;

        var constraints = new Constraints.Builder()
            .SetRequiredNetworkType(NetworkType.Connected)
            .Build();

        var workRequest = new PeriodicWorkRequest.Builder(typeof(ApprovalCheckWorker), 15, TimeUnit.Minutes)
            .SetConstraints(constraints)
            .Build();

        WorkManager.GetInstance(context).EnqueueUniquePeriodicWork(
            UniqueWorkName,
            ExistingPeriodicWorkPolicy.Keep,
            workRequest);
    }

    public void StopBackgroundSync()
    {
        var context = global::Android.App.Application.Context;
        WorkManager.GetInstance(context).CancelUniqueWork(UniqueWorkName);
        ApprovalNotificationState.ClearKnownDocNos();
    }
}