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
        "PR", "PO", "ROP", "TRAVEL", "GATEPASS", "LEAVEREQUEST", "PAYMENT"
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
            string userId = Preferences.Default.Get("UserId", string.Empty)?.Trim() ?? string.Empty;

            if (!isLoggedIn || string.IsNullOrWhiteSpace(userId))
                return Result.InvokeSuccess();

            var apiService = IPlatformApplication.Current?.Services.GetService<ApiServices>()
                  ?? new ApiServices(new HttpClient());

            var latestItems = new List<ApprovalWorkFlowItem>();

            foreach (var dt in ActiveDoctypes)
            {
                try
                {
                    var items = apiService
                        .GetApprovalWorkFlowDataAsync(userId, dt, forceRefresh: true)
                        .GetAwaiter()
                        .GetResult();

                    if (items is { Count: > 0 })
                    {
                        foreach (var item in items)
                        {
                            if (string.IsNullOrWhiteSpace(item.Doctype) ||
                                item.Doctype.Equals("N/A", StringComparison.OrdinalIgnoreCase))
                            {
                                item.Doctype = dt;
                            }
                        }

                        latestItems.AddRange(items);
                    }
                }
                catch (Exception ex)
                {
                    global::Android.Util.Log.Error("ApprovalWorker", $"User={userId}, Doctype={dt} failed: {ex.Message}");
                }
            }

            if (latestItems.Count == 0)
                return Result.InvokeSuccess();

            var knownKeys = ApprovalNotificationState.GetKnownDocNos(userId);

            // Is User ID ka pehla sync: baseline save karein, notification na bhejein
            if (knownKeys.Count == 0)
            {
                ApprovalNotificationState.SaveKnownDocNos(userId, latestItems);
                return Result.InvokeSuccess();
            }

            var newItems = latestItems
                .Where(x =>
                {
                    if (string.IsNullOrWhiteSpace(x.DocNo))
                        return false;

                    string key = $"{(x.Doctype ?? "DOC").Trim().ToUpperInvariant()}:{x.DocNo.Trim()}";
                    return !knownKeys.Contains(key);
                })
                .ToList();

            if (newItems.Count > 0)
            {
                ApprovalNotificationState.SaveKnownDocNos(userId, latestItems);

                foreach (var item in newItems)
                {
                    string docNo = item.DocNo.Trim();
                    string category = string.IsNullOrWhiteSpace(item.Doctype) ? "Approval" : item.Doctype.Trim();
                    string title = $"New {category} Request";
                    string body = $"New request came in {category} ({docNo} - {item.SubmitByName})";
                    int notifId = HashCode.Combine(userId, category, docNo);

                    ShowNotification(ApplicationContext, title, body, category, docNo, notifId);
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
    }
}