namespace OrientAnalyticApp.Models;

public sealed class RecentActivityItem
{
    public string DocNo { get; init; } = string.Empty;
    public string Doctype { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string ActionStatus { get; init; } = string.Empty;
    public string Remarks { get; init; } = string.Empty;
    public string AccessFolder { get; init; } = string.Empty;
    public DateTime ActionDateTime { get; init; }

    public bool IsApproved
    {
        get
        {
            string status = ActionStatus?.Trim().ToUpperInvariant() ?? string.Empty;
            return status is "APPROVE" or "APPROVED";
        }
    }

    public bool IsRop =>
        string.Equals(Doctype?.Trim(), "ROP", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(Doctype?.Trim(), "RELEASEOFPAYMENT", StringComparison.OrdinalIgnoreCase);

    public string StatusIcon => IsApproved ? "✓" : "✕";

    public string BadgeBackgroundColor => IsApproved ? "#DCFCE7" : "#FEE2E2";

    public string BadgeTextColor => IsApproved ? "#15803D" : "#B91C1C";

    public string FormattedDateTime => ActionDateTime > DateTime.MinValue
        ? ActionDateTime.ToString("dd MMM yyyy • hh:mm tt")
        : "Recent";

    public string SummaryLine
    {
        get
        {
            string cleanType = string.IsNullOrWhiteSpace(Doctype) ? "DOC" : Doctype.Trim().ToUpperInvariant();
            string cleanDoc = string.IsNullOrWhiteSpace(DocNo) ? "N/A" : DocNo.Trim();

            if (!string.IsNullOrWhiteSpace(Title) && !Title.Equals("N/A", StringComparison.OrdinalIgnoreCase))
                return $"{cleanType} • {cleanDoc} — {Title.Trim()}";

            return $"{cleanType} • {cleanDoc}";
        }
    }
}