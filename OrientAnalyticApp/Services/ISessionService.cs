using OrientAnalyticApp.Models;

namespace OrientAnalyticApp.Services;

public interface ISessionService
{
    string UserId { get; }
    string CurrentUserName { get; }
    string Designation { get; }
    string Dept { get; }
    string DepartmentName { get; }
    bool IsLoggedIn { get; }

    void SetUser(LoginResponse user);
    void Clear();
}