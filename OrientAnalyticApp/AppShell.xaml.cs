using OrientAnalyticApp.Services;
using OrientAnalyticApp.Views;

namespace OrientAnalyticApp
{
    public partial class AppShell : Shell
    {
        private readonly ISessionService _sessionService;

        public AppShell(ISessionService sessionService)
        {
            InitializeComponent();
            _sessionService = sessionService;

            Routing.RegisterRoute(nameof(PRListPage), typeof(PRListPage));
            Routing.RegisterRoute(nameof(ApprovalListPage), typeof(ApprovalListPage));

            // If user already has an active session, skip LoginPage on startup
            if (_sessionService.IsLoggedIn)
            {
                CurrentItem = Items[1]; // HomePage
            }
        }

        protected override void OnNavigating(ShellNavigatingEventArgs args)
        {
            base.OnNavigating(args);

            if (_sessionService is null)
                return;

            string target = args.Target.Location.OriginalString;

            // Block all routes except LoginPage when user is not logged in
            if (!_sessionService.IsLoggedIn &&
                !target.Contains("LoginPage", StringComparison.OrdinalIgnoreCase))
            {
                args.Cancel();
            }
        }
    }
}