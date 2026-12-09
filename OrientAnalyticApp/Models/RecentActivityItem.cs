namespace OrientAnalyticApp.Models;

public sealed class RecentActivityItem
{
    public string DocNo { get; init; } = string.Empty;
    public string Doctype { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string ActionStatus { get; init; } = string.Empty; // "Approved" or "Rejected"
    public DateTime ActionDateTime { get; init; }

    public bool IsApproved =>
        string.Equals(ActionStatus?.Trim(), "Approved", StringComparison.OrdinalIgnoreCase);

    public string BadgeBackgroundColor => IsApproved ? "#DCFCE7" : "#FEE2E2";
    public string BadgeTextColor => IsApproved ? "#15803D" : "#B91C1C";
    public string FormattedDateTime => ActionDateTime.ToString("dd MMM yyyy • hh:mm tt");
    public string SummaryLine => string.IsNullOrWhiteSpace(Title)
        ? $"{Doctype} • {DocNo}"
        : $"{Doctype} • {DocNo} — {Title}";
}