using CommunityToolkit.Mvvm.ComponentModel;

namespace OrientAnalyticApp.Services;

public enum NetworkSpeedState
{
    Normal,
    Slow,
    Offline
}

public partial class NetworkStatusService : ObservableObject
{
    private int _activeSlowRequests;

    [ObservableProperty]
    private NetworkSpeedState _state = NetworkSpeedState.Normal;

    [ObservableProperty]
    private bool _isBannerVisible = true;

    [ObservableProperty]
    private string _bannerText = "Stable Net";

    [ObservableProperty]
    private Color _bannerBackgroundColor = Color.FromArgb("#16A34A");

    public NetworkStatusService()
    {
        RefreshConnectivityState();
        Connectivity.Current.ConnectivityChanged += OnConnectivityChanged;
    }

    private void OnConnectivityChanged(object? sender, ConnectivityChangedEventArgs e)
    {
        MainThread.BeginInvokeOnMainThread(RefreshConnectivityState);
    }

    public void RefreshConnectivityState()
    {
        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
        {
            State = NetworkSpeedState.Offline;
            BannerText = "No Internet";
            BannerBackgroundColor = Color.FromArgb("#DC2626");
            IsBannerVisible = true;
            return;
        }

        if (_activeSlowRequests > 0)
        {
            SetSlowState();
        }
        else
        {
            SetNormalState();
        }
    }

    public void ReportSlowRequestStarted()
    {
        if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
            return;

        Interlocked.Increment(ref _activeSlowRequests);
        MainThread.BeginInvokeOnMainThread(SetSlowState);
    }

    public void ReportSlowRequestEnded()
    {
        int remaining = Math.Max(0, Interlocked.Decrement(ref _activeSlowRequests));
        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (Connectivity.Current.NetworkAccess != NetworkAccess.Internet)
            {
                RefreshConnectivityState();
                return;
            }

            if (remaining == 0)
            {
                SetNormalState();
            }
        });
    }

    private void SetSlowState()
    {
        State = NetworkSpeedState.Slow;
        BannerText = "Slow Internet";
        BannerBackgroundColor = Color.FromArgb("#D97706");
        IsBannerVisible = true;
    }

    private void SetNormalState()
    {
        State = NetworkSpeedState.Normal;
        BannerText = "Stable Net";
        BannerBackgroundColor = Color.FromArgb("#16A34A");
        IsBannerVisible = true;
    }
}