using Microsoft.Maui.Storage;
using Plugin.Firebase.CloudMessaging;

namespace OrientAnalyticApp.Services
{
    public class PushTokenManager
    {
        private const string StoredTokenKey = "fcm_device_token";
        private readonly ApiServices _apiServices;

        public PushTokenManager(ApiServices apiServices)
        {
            _apiServices = apiServices;
        }

        public async Task<string?> GetAndCacheTokenAsync()
        {
            try
            {
#if ANDROID
                await CrossFirebaseCloudMessaging.Current.CheckIfValidAsync();
                string? token = await CrossFirebaseCloudMessaging.Current.GetTokenAsync();

                if (!string.IsNullOrWhiteSpace(token))
                {
                    Preferences.Default.Set(StoredTokenKey, token.Trim());
                    System.Diagnostics.Debug.WriteLine($"========== FCM TOKEN ==========\n{token.Trim()}\n===============================");
                    return token.Trim();
                }
#endif
                return Preferences.Default.Get<string?>(StoredTokenKey, null);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[PushTokenManager.GetAndCacheTokenAsync] {ex}");
                return Preferences.Default.Get<string?>(StoredTokenKey, null);
            }
        }

        public async Task RegisterForUserAsync(string empId, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(empId))
                return;

            string? token = await GetAndCacheTokenAsync();
            if (string.IsNullOrWhiteSpace(token))
                return;

            string platform = DeviceInfo.Current.Platform.ToString();
            await _apiServices.RegisterDeviceTokenAsync(empId, token, platform, ct);
        }

        public async Task UnregisterCurrentDeviceAsync(string? empId = null, CancellationToken ct = default)
        {
            string? token = Preferences.Default.Get<string?>(StoredTokenKey, null);
            if (string.IsNullOrWhiteSpace(token))
            {
                token = await GetAndCacheTokenAsync();
            }

            if (string.IsNullOrWhiteSpace(token))
                return;

            await _apiServices.UnregisterDeviceTokenAsync(token, empId, ct);
        }
    }
}