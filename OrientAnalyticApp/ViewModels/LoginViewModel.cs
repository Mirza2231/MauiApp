using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OrientAnalyticApp.Models;
using OrientAnalyticApp.Services;

namespace OrientAnalyticApp.ViewModels;

public partial class LoginViewModel : ObservableObject
{
    private readonly ApiServices _apiServices;
    private readonly ISessionService _sessionService;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    [ObservableProperty]
    private string _username = string.Empty;

    [ObservableProperty]
    private string _password = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PasswordEyeIcon))]
    private bool _isPasswordHidden = true;



    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    private bool _isBusy;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string _errorMessage = string.Empty;

    public bool IsNotBusy => !IsBusy;
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public LoginViewModel(ApiServices apiServices, ISessionService sessionService)
    {
        _apiServices = apiServices;
        _sessionService = sessionService;
    }


    public string PasswordEyeIcon => IsPasswordHidden ? "ic_eye.png" : "ic_eye_off.png";

    [RelayCommand]
    private void TogglePasswordVisibility()
    {
        IsPasswordHidden = !IsPasswordHidden;
    }

    [RelayCommand]
    private async Task LoginAsync()
    {
        if (IsBusy)
            return;

        ErrorMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(this.Username) || string.IsNullOrWhiteSpace(this.Password))
        {
            ErrorMessage = "Please enter both email/username and password.";
            return;
        }

        try
        {
            IsBusy = true;

            string trimmedEmail = this.Username.Trim();
            string rawResponse = await _apiServices.LoginAsync(trimmedEmail, this.Password);
            var result = JsonSerializer.Deserialize<LoginResponse>(rawResponse, JsonOptions);

            if (result is null || !result.Success)
            {
                ErrorMessage = !string.IsNullOrWhiteSpace(result?.Message)
                    ? result.Message
                    : "Invalid email or password.";
                return;
            }

            // Save full user profile (UserId, UserName, Designation, Dept, DepartmentName)
            _sessionService.SetUser(result);

            // Clear fields before leaving LoginPage
            this.Password = string.Empty;
            ErrorMessage = string.Empty;

            // Navigate to HomePage and clear LoginPage from back stack
            await Shell.Current.GoToAsync("//HomePage");
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }
}