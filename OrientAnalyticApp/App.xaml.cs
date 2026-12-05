using OrientAnalyticApp.Services;
using OrientAnalyticApp.Views;

namespace OrientAnalyticApp
{
    public partial class App : Application
    {
        private readonly IServiceProvider _services;

        public App(IServiceProvider services)
        {
            InitializeComponent();
            _services = services;

            _services.GetRequiredService<IThemeService>().ApplySavedTheme();
            this.PageAppearing += OnPageAppearing;
        }

        protected override Window CreateWindow(IActivationState? activationState)
        {
            return new Window(_services.GetRequiredService<AppShell>());
        }

        private void OnPageAppearing(object? sender, Page page)
        {
            if (page is not ContentPage contentPage)
                return;

            if (contentPage.Content is Grid rootGrid &&
                rootGrid.StyleId == "GlobalNetworkBannerWrapper")
            {
                return;
            }

            if (contentPage.Content is null)
                return;

            var originalContent = contentPage.Content;
            contentPage.Content = null;

            var networkService = _services.GetService<NetworkStatusService>();
            var banner = new NetworkStatusBanner();
            if (networkService is not null)
            {
                banner.BindingContext = networkService;
            }

            var wrapperGrid = new Grid
            {
                StyleId = "GlobalNetworkBannerWrapper"
            };

            banner.ZIndex = 99;
            wrapperGrid.Children.Add(originalContent);
            wrapperGrid.Children.Add(banner);

            contentPage.Content = wrapperGrid;
        }
    }
}