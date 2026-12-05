using OrientAnalyticApp.Services;

namespace OrientAnalyticApp.Views;

public partial class NetworkStatusBanner : ContentView
{
    public NetworkStatusBanner()
    {
        InitializeComponent();
        BindingContext = ResolveNetworkService();
    }

    private static NetworkStatusService? ResolveNetworkService()
    {
        return Application.Current?.Handler?.MauiContext?.Services.GetService<NetworkStatusService>();
    }
}