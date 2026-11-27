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

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.IsBusy = false;
        _viewModel.LoadUserProfile();
        _viewModel.StartClock();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _viewModel.StopClock();
    }
}