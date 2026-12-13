using CommunityToolkit.Maui;
using Microsoft.Extensions.Logging;
using OrientAnalyticApp.Services;
using OrientAnalyticApp.ViewModels;
using OrientAnalyticApp.Views;
using Microsoft.Maui.Handlers;
#if ANDROID
using Android.Content.Res;
#endif

namespace OrientAnalyticApp;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

#if DEBUG
        builder.Logging.AddDebug();
#endif
        // Services
        builder.Services.AddSingleton<ISessionService, SessionService>();
        builder.Services.AddSingleton<IThemeService, ThemeService>();
        builder.Services.AddSingleton(_ => new HttpClient());
        builder.Services.AddTransient<IPoReportService, PoReportService>();
        builder.Services.AddTransient<IPrReportService, PrReportService>();
        builder.Services.AddTransient<IRopReportService, RopReportService>();
        builder.Services.AddSingleton<NetworkStatusService>();
        builder.Services.AddSingleton<ITravelReportService, TravelReportService>();
        builder.Services.AddSingleton<PushTokenManager>();
        builder.Services.AddSingleton<AppShell>();

        // ViewModels & Views
        builder.Services.AddTransient<LoginViewModel>();
        builder.Services.AddTransient<LoginPage>();
        builder.Services.AddSingleton<HomeViewModel>();
        builder.Services.AddSingleton<HomePage>();
        builder.Services.AddTransient<ApprovalListViewModel>();
        builder.Services.AddTransient<ApprovalListPage>();

        Microsoft.Maui.Handlers.WebViewHandler.Mapper.AppendToMapping("EnablePinchZoom", (handler, view) =>
        {
#if ANDROID
    var settings = handler.PlatformView.Settings;
    settings.BuiltInZoomControls = true;
    settings.DisplayZoomControls = false;
    settings.SetSupportZoom(true);
    settings.UseWideViewPort = true;
    settings.LoadWithOverviewMode = true;
#endif
        });

#if ANDROID
        builder.Services.AddSingleton<IApprovalNotificationService, OrientAnalyticApp.Platforms.Android.AndroidApprovalNotificationService>();
#endif
        builder.Services.AddSingleton<PRListViewModel>();
        builder.Services.AddSingleton<PRListPage>();

        builder.Services.AddSingleton<HttpClient>(_ =>
        {
#if ANDROID
            var handler = new Xamarin.Android.Net.AndroidMessageHandler
            {
                AutomaticDecompression = System.Net.DecompressionMethods.All,
                ConnectTimeout = TimeSpan.FromSeconds(30),
                ReadTimeout = TimeSpan.FromSeconds(45)
            };
#else
            var handler = new HttpClientHandler
            {
                AutomaticDecompression = System.Net.DecompressionMethods.All
            };
#endif
            return new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(60)
            };
        });

        builder.Services.AddSingleton<OrientAnalyticApp.Services.ApiServices>();
                        

        // Remove default Android underline from all Entry controls
        EntryHandler.Mapper.AppendToMapping("NoUnderline", (handler, view) =>
        {
#if ANDROID
            handler.PlatformView.BackgroundTintList = ColorStateList.ValueOf(Android.Graphics.Color.Transparent);
#endif
        });
        return builder.Build();
    }
}