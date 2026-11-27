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
        builder.Services.AddSingleton<AppShell>();

        // ViewModels & Views
        builder.Services.AddTransient<LoginViewModel>();
        builder.Services.AddTransient<LoginPage>();
        builder.Services.AddSingleton<HomeViewModel>();
        builder.Services.AddSingleton<HomePage>();
        builder.Services.AddTransient<ApprovalListViewModel>();
        builder.Services.AddTransient<ApprovalListPage>();

        builder.Services.AddSingleton<PRListViewModel>();
        builder.Services.AddSingleton<PRListPage>();

        builder.Services.AddSingleton<HttpClient>();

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