namespace OrientAnalyticApp.Models;

public class DashboardTile
{
    public string Title { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public string IconImage { get; set; } = string.Empty;
    public string RouteKey { get; set; } = string.Empty;
    public bool IsEnabled { get; set; } = true;
}