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
    private const string KnownDocsKeyPrefix = "KnownApprovalDocNos_";

    private static string GetKeyForUser(string userId)
    {
        string cleanId = string.Concat((userId ?? string.Empty).Where(char.IsLetterOrDigit));
        return $"{KnownDocsKeyPrefix}{cleanId}";
    }

    public static HashSet<string> GetKnownDocNos(string userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        string json = Preferences.Default.Get(GetKeyForUser(userId), string.Empty);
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

    public static void SaveKnownDocNos(string userId, IEnumerable<ApprovalWorkFlowItem> items)
    {
        if (string.IsNullOrWhiteSpace(userId))
            return;

        var docNos = items
            .Where(x => !string.IsNullOrWhiteSpace(x.DocNo))
            .Select(x => $"{(x.Doctype ?? "DOC").Trim().ToUpperInvariant()}:{x.DocNo.Trim()}")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        Preferences.Default.Set(GetKeyForUser(userId), JsonSerializer.Serialize(docNos));
    }

    public static void ClearKnownDocNos(string? userId = null)
    {
        if (!string.IsNullOrWhiteSpace(userId))
        {
            Preferences.Default.Remove(GetKeyForUser(userId));
        }
    }

    public static string? PendingNavigationDoctype { get; set; }
    public static string? PendingNavigationDocNo { get; set; }

    public static string? PendingDetailDoctype { get; set; }
    public static string? PendingDetailDocNo { get; set; }
    public static string? PendingDetailActionStatus { get; set; }

}