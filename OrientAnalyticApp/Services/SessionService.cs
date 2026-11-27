using OrientAnalyticApp.Models;

namespace OrientAnalyticApp.Services;

public class SessionService : ISessionService
{
    public string UserId { get; private set; }
    public string CurrentUserName { get; private set; }
    public string Designation { get; private set; }
    public string Dept { get; private set; }
    public string DepartmentName { get; private set; }

    public bool IsLoggedIn =>
        Preferences.Default.Get("IsLoggedIn", false) &&
        !string.IsNullOrWhiteSpace(CurrentUserName);

    public SessionService()
    {
        UserId = Preferences.Default.Get("UserId", string.Empty);
        CurrentUserName = Preferences.Default.Get("UserName", string.Empty);
        Designation = Preferences.Default.Get("Designation", string.Empty);
        Dept = Preferences.Default.Get("Dept", string.Empty);
        DepartmentName = Preferences.Default.Get("DepartmentName", string.Empty);
    }

    public void SetUser(LoginResponse user)
    {
        UserId = user.UserId ?? string.Empty;
        CurrentUserName = user.UserName ?? string.Empty;
        Designation = user.Designation ?? string.Empty;
        Dept = user.Dept ?? string.Empty;
        DepartmentName = user.DepartmentName ?? string.Empty;

        Preferences.Default.Set("IsLoggedIn", true);
        Preferences.Default.Set("UserId", UserId);
        Preferences.Default.Set("UserName", CurrentUserName);
        Preferences.Default.Set("Designation", Designation);
        Preferences.Default.Set("Dept", Dept);
        Preferences.Default.Set("DepartmentName", DepartmentName);
    }

    public void Clear()
    {
        UserId = string.Empty;
        CurrentUserName = string.Empty;
        Designation = string.Empty;
        Dept = string.Empty;
        DepartmentName = string.Empty;

        Preferences.Default.Remove("IsLoggedIn");
        Preferences.Default.Remove("UserId");
        Preferences.Default.Remove("UserName");
        Preferences.Default.Remove("Designation");
        Preferences.Default.Remove("Dept");
        Preferences.Default.Remove("DepartmentName");
    }
}