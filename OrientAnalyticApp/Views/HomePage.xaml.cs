using OrientAnalyticApp.Services;
using OrientAnalyticApp.ViewModels;

namespace OrientAnalyticApp.Views;

public partial class HomePage : ContentPage
{
    private readonly HomeViewModel _viewModel;

    public HomePage(HomeViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.IsBusy = false;
        _viewModel.LoadUserProfile();
        _viewModel.LoadDummyRecentActivities();
        _viewModel.StartClock();

        if (!string.IsNullOrWhiteSpace(ApprovalNotificationState.PendingNavigationDoctype))
        {
            string doctype = ApprovalNotificationState.PendingNavigationDoctype;
            ApprovalNotificationState.PendingNavigationDoctype = null;

            await Shell.Current.GoToAsync($"{nameof(ApprovalListPage)}?doctype={Uri.EscapeDataString(doctype)}");
        }
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _viewModel.StopClock();
    }
}