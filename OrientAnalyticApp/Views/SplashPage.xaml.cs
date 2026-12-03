namespace OrientAnalyticApp.Views;

public partial class SplashPage : ContentPage
{
    private readonly Page _loginPage;
    private bool _hasStarted;

    public SplashPage(Page loginPage)
    {
        InitializeComponent();
        _loginPage = loginPage;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        if (_hasStarted)
            return;

        _hasStarted = true;

        try
        {
            // Phase 1: Logo enters smoothly
            await Task.WhenAll(
                LogoImage.FadeTo(1, 550, Easing.CubicOut),
                LogoImage.ScaleTo(1.0, 650, Easing.CubicOut)
            );

            await Task.Delay(250);

            // Phase 2: "OrientAnalyticApp" reveals below the logo
            await Task.WhenAll(
                BrandTextGroup.FadeTo(1, 450, Easing.CubicOut),
                BrandTextGroup.TranslateTo(0, 0, 450, Easing.CubicOut)
            );

            // Hold so the user reads the full brand lockup
            await Task.Delay(750);

            // Phase 3: Smooth fade out before switching to login
            await SplashRoot.FadeTo(0, 300, Easing.CubicIn);
        }
        catch
        {
            // Proceed to login even if an animation is interrupted
        }

        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (Application.Current is not null)
                Application.Current.MainPage = _loginPage;
        });
    }
}