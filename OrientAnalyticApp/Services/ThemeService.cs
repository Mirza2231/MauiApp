namespace OrientAnalyticApp.Services;

public sealed record AppThemeOption(
    string Key,
    string Name,
    string Subtitle,
    Color PreviewPrimary,
    Color PreviewSecondary);

public interface IThemeService
{
    IReadOnlyList<AppThemeOption> AvailableThemes { get; }
    string CurrentThemeKey { get; }
    void ApplySavedTheme();
    void ApplyTheme(string themeKey);
}

public sealed class ThemeService : IThemeService
{
    private const string ThemePrefKey = "SelectedAppTheme";

    public const string CrimsonKey = "OrientCrimson";
    public const string CharcoalKey = "ExecutiveCharcoal";
    public const string NavyKey = "CorporateNavy";
    public const string ObsidianDarkKey = "ObsidianDark";

    public IReadOnlyList<AppThemeOption> AvailableThemes { get; } = new List<AppThemeOption>
    {
        new(CrimsonKey, "Orient Crimson", "Signature Orient Red", Color.FromArgb("#9C1D1F"), Color.FromArgb("#4A090B")),
        new(CharcoalKey, "Executive Charcoal", "Graphite & Crimson Accent", Color.FromArgb("#1F242D"), Color.FromArgb("#9C1D1F")),
        new(NavyKey, "Corporate Navy", "Deep Navy & Crimson Accent", Color.FromArgb("#14284B"), Color.FromArgb("#9C1D1F")),
        new(ObsidianDarkKey, "Obsidian Dark", "Low-Light Dark Mode", Color.FromArgb("#121418"), Color.FromArgb("#C8282B"))
    };

    public string CurrentThemeKey => Preferences.Default.Get(ThemePrefKey, CrimsonKey);

    public void ApplySavedTheme()
    {
        ApplyTheme(CurrentThemeKey);
    }

    public void ApplyTheme(string themeKey)
    {
        if (Application.Current?.Resources is not ResourceDictionary res)
            return;

        string normalizedKey = AvailableThemes.Any(t => t.Key == themeKey)
            ? themeKey
            : CrimsonKey;

        Preferences.Default.Set(ThemePrefKey, normalizedKey);

        switch (normalizedKey)
        {
            case CharcoalKey:
                SetColor(res, "Primary", "#9C1D1F");
                SetColor(res, "PrimaryDark", "#7A1315");
                SetColor(res, "PrimaryLight", "#FDECEC");
                SetColor(res, "HeaderGradientStart", "#262C36");
                SetColor(res, "HeaderGradientEnd", "#12151B");
                SetColor(res, "HeaderSubtitleText", "#D1D5DB");
                SetColor(res, "PageBackground", "#F3F4F6");
                SetColor(res, "SheetBackground", "#FFFFFF");
                SetColor(res, "CardBackground", "#FFFFFF");
                SetColor(res, "TileBackground", "#F8F9FB");
                SetColor(res, "IconBoxBackground", "#FFFFFF");
                SetColor(res, "BorderSubtle", "#E5E7EB");
                SetColor(res, "TextPrimary", "#111827");
                SetColor(res, "TextSecondary", "#4B5563");
                SetColor(res, "TextOnPrimary", "#FFFFFF");
                break;

            case NavyKey:
                SetColor(res, "Primary", "#9C1D1F");
                SetColor(res, "PrimaryDark", "#7A1315");
                SetColor(res, "PrimaryLight", "#FBEAEA");
                SetColor(res, "HeaderGradientStart", "#17325E");
                SetColor(res, "HeaderGradientEnd", "#0B1933");
                SetColor(res, "HeaderSubtitleText", "#CBD5E1");
                SetColor(res, "PageBackground", "#F1F5F9");
                SetColor(res, "SheetBackground", "#FFFFFF");
                SetColor(res, "CardBackground", "#FFFFFF");
                SetColor(res, "TileBackground", "#F6F8FC");
                SetColor(res, "IconBoxBackground", "#FFFFFF");
                SetColor(res, "BorderSubtle", "#E2E8F0");
                SetColor(res, "TextPrimary", "#0F172A");
                SetColor(res, "TextSecondary", "#475569");
                SetColor(res, "TextOnPrimary", "#FFFFFF");
                break;

            case ObsidianDarkKey:
                SetColor(res, "Primary", "#C8282B");
                SetColor(res, "PrimaryDark", "#9C1D1F");
                SetColor(res, "PrimaryLight", "#3A181A");
                SetColor(res, "HeaderGradientStart", "#1E222B");
                SetColor(res, "HeaderGradientEnd", "#0F1115");
                SetColor(res, "HeaderSubtitleText", "#9CA3AF");
                SetColor(res, "PageBackground", "#121418");
                SetColor(res, "SheetBackground", "#181B22");
                SetColor(res, "CardBackground", "#1F242E");
                SetColor(res, "TileBackground", "#242A35");
                SetColor(res, "IconBoxBackground", "#FFFFFF");
                SetColor(res, "BorderSubtle", "#2F3746");
                SetColor(res, "TextPrimary", "#F3F4F6");
                SetColor(res, "TextSecondary", "#9CA3AF");
                SetColor(res, "TextOnPrimary", "#FFFFFF");
                break;

            case CrimsonKey:
            default:
                SetColor(res, "Primary", "#9C1D1F");
                SetColor(res, "PrimaryDark", "#7A1315");
                SetColor(res, "PrimaryLight", "#FBEAEA");
                SetColor(res, "HeaderGradientStart", "#9C1D1F");
                SetColor(res, "HeaderGradientEnd", "#4A090B");
                SetColor(res, "HeaderSubtitleText", "#F8D7D8");
                SetColor(res, "PageBackground", "#F1F3F9");
                SetColor(res, "SheetBackground", "#FFFFFF");
                SetColor(res, "CardBackground", "#FFFFFF");
                SetColor(res, "TileBackground", "#F6F8FC");
                SetColor(res, "IconBoxBackground", "#FFFFFF");
                SetColor(res, "BorderSubtle", "#E6EAF2");
                SetColor(res, "TextPrimary", "#1A1D26");
                SetColor(res, "TextSecondary", "#5E667A");
                SetColor(res, "TextOnPrimary", "#FFFFFF");
                break;
        }
    }

    private static void SetColor(ResourceDictionary res, string key, string hex)
    {
        var color = Color.FromArgb(hex);
        res[key] = color;
        res[$"{key}Brush"] = new SolidColorBrush(color);
    }
}