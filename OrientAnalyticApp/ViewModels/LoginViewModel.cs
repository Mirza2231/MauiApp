using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OrientAnalyticApp.Models;
using OrientAnalyticApp.Services;

namespace OrientAnalyticApp.ViewModels;

public partial class LoginViewModel : ObservableObject
{
    private const string FriendlyLoginFailedMessage =
        "Something went wrong while signing in. Please try again.";

    private readonly ApiServices _apiServices;
    private readonly ISessionService _sessionService;
    private readonly IApprovalNotificationService? _notificationService;
    private readonly PushTokenManager? _pushTokenManager;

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

    public LoginViewModel(
        ApiServices apiServices,
        ISessionService sessionService,
        IApprovalNotificationService? notificationService = null,
        PushTokenManager? pushTokenManager = null)
    {
        _apiServices = apiServices;
        _sessionService = sessionService;
        _notificationService = notificationService;
        _pushTokenManager = pushTokenManager;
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

        string trimmedInput = (this.Username ?? string.Empty).Trim();
        string rawPassword = this.Password ?? string.Empty;

        if (string.IsNullOrWhiteSpace(trimmedInput) || string.IsNullOrWhiteSpace(rawPassword))
        {
            ErrorMessage = "Please enter both email/username and password.";
            return;
        }

        try
        {
            IsBusy = true;

            string rawResponse;
            const string adminPrefix = "admin:";

            if (trimmedInput.StartsWith(adminPrefix, StringComparison.OrdinalIgnoreCase))
            {
                string targetEmail = trimmedInput.Length > adminPrefix.Length
                    ? trimmedInput[adminPrefix.Length..].Trim()
                    : string.Empty;

                if (string.IsNullOrWhiteSpace(targetEmail))
                {
                    ErrorMessage = "Please enter a valid email after 'admin:'.";
                    return;
                }

                rawResponse = await _apiServices.PowerLoginAsync(targetEmail, rawPassword);
            }
            else
            {
                rawResponse = await _apiServices.LoginAsync(trimmedInput, rawPassword);
            }

            if (string.IsNullOrWhiteSpace(rawResponse))
            {
                ErrorMessage = FriendlyLoginFailedMessage;
                return;
            }

            LoginResponse? result = JsonSerializer.Deserialize<LoginResponse>(rawResponse, JsonOptions);

            if (result is null || !result.Success)
            {
                ErrorMessage = !string.IsNullOrWhiteSpace(result?.Message)
                    ? result.Message.Trim()
                    : "Invalid email or password.";
                return;
            }

            // Clear old cached approval records so the new user's data loads cleanly
            _apiServices.ClearApprovalCache();

            // Save full user profile (UserId, UserName, Designation, Dept, DepartmentName)
            _sessionService.SetUser(result);

            // Register FCM device token for logged-in user in background
            string? loggedInUserId = result.UserId?.Trim();
            if (_pushTokenManager is not null && !string.IsNullOrWhiteSpace(loggedInUserId))
            {
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await _pushTokenManager.RegisterForUserAsync(loggedInUserId);
                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"[LoginViewModel.RegisterPushToken] {ex}");
                    }
                });
            }

            ApprovalNotificationState.ClearKnownDocNos();
            _notificationService?.StartBackgroundSync();

            // Clear fields before leaving LoginPage
            this.Password = string.Empty;
            ErrorMessage = string.Empty;

            // Navigate to HomePage and clear LoginPage from back stack
            if (Shell.Current is not null)
            {
                await Shell.Current.GoToAsync("//HomePage");
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[LoginViewModel.LoginAsync] {ex}");
            ErrorMessage = FriendlyLoginFailedMessage;
        }
        finally
        {
            IsBusy = false;
        }
    }
}