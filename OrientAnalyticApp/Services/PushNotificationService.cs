using Plugin.Firebase.CloudMessaging;

namespace OrientAnalyticApp.Services;

public class PushNotificationService
{
    public async Task<string?> GetFcmTokenAsync()
    {
#if ANDROID
        await CrossFirebaseCloudMessaging.Current.CheckIfValidAsync();
        return await CrossFirebaseCloudMessaging.Current.GetTokenAsync();
#else
        return await Task.FromResult<string?>(null);
#endif
    }
}