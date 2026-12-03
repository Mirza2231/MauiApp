using System.Text.Json;
using OrientAnalyticApp.Models;

namespace OrientAnalyticApp.Services;

public interface IApprovalNotificationService
{
    void StartBackgroundSync();
    void StopBackgroundSync();
}

public static class ApprovalNotificationState
{
    private const string KnownDocsKey = "KnownApprovalDocNos";

    public static HashSet<string> GetKnownDocNos()
    {
        string json = Preferences.Default.Get(KnownDocsKey, string.Empty);
        if (string.IsNullOrWhiteSpace(json))
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            var list = JsonSerializer.Deserialize<List<string>>(json);
            return list is not null
                ? new HashSet<string>(list, StringComparer.OrdinalIgnoreCase)
                : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    public static void SaveKnownDocNos(IEnumerable<ApprovalWorkFlowItem> items)
    {
        var docNos = items
            .Where(x => !string.IsNullOrWhiteSpace(x.DocNo))
            .Select(x => x.DocNo.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        Preferences.Default.Set(KnownDocsKey, JsonSerializer.Serialize(docNos));
    }

    public static void ClearKnownDocNos()
    {
        Preferences.Default.Remove(KnownDocsKey);
    }

    public static string? PendingNavigationDoctype { get; set; }
    public static string? PendingNavigationDocNo { get; set; }
}