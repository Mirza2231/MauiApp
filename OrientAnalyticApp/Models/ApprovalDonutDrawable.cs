using System.Linq;
using Microsoft.Maui.Graphics;

namespace OrientAnalyticApp.Models;

public sealed class ApprovalDonutDrawable : IDrawable
{
    // ===== Public API: unchanged =====
    public int PendingCount { get; set; } = 8;
    public int ApprovedCount { get; set; } = 14;
    public int RejectedCount { get; set; } = 2;
    public double FillProgress { get; set; } = 1.0;

    public Color PendingColor { get; set; } = Color.FromArgb("#F59E0B");
    public Color ApprovedColor { get; set; } = Color.FromArgb("#16A34A");
    public Color RejectedColor { get; set; } = Color.FromArgb("#EF4444");
    public Color TrackColor { get; set; } = Color.FromArgb("#E2E8F0");
    public Color CenterHoleColor { get; set; } = Colors.White;
    public Color PrimaryTextColor { get; set; } = Color.FromArgb("#0F172A");
    public Color SecondaryTextColor { get; set; } = Color.FromArgb("#64748B");

    private const float SegmentGapDegrees = 5f;
    private const int TickCount = 48;

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        canvas.SaveState();

        int total = Math.Max(0, PendingCount) + Math.Max(0, ApprovedCount) + Math.Max(0, RejectedCount);
        float progress = (float)Math.Clamp(FillProgress, 0.0, 1.0);
        float size = Math.Min(dirtyRect.Width, dirtyRect.Height);

        float cx = dirtyRect.Center.X;
        float cy = dirtyRect.Center.Y;

        // Layout: [ticks] -> gap -> [ring] -> gap -> [centre disc]
        float tickLength = Math.Max(3f, size * 0.035f);
        float outerTickRadius = size / 2f - 2f;
        float innerTickRadius = outerTickRadius - tickLength;

        float strokeWidth = Math.Max(10f, size * 0.12f);
        float radius = innerTickRadius - 4f - strokeWidth / 2f;
        if (radius < 12f) radius = 12f;

        float left = cx - radius;
        float top = cy - radius;
        float diameter = radius * 2f;

        // ---------- 1. Outer tick marks (dial look) ----------
        canvas.StrokeLineCap = LineCap.Round;
        for (int i = 0; i < TickCount; i++)
        {
            double a = i * (2 * Math.PI / TickCount);
            bool major = i % 4 == 0;
            float r1 = major ? innerTickRadius - 1f : innerTickRadius + tickLength * 0.35f;

            canvas.StrokeSize = major ? 1.4f : 1f;
            canvas.StrokeColor = TrackColor.WithAlpha(major ? 0.95f : 0.6f);
            canvas.DrawLine(
                cx + r1 * (float)Math.Cos(a), cy + r1 * (float)Math.Sin(a),
                cx + outerTickRadius * (float)Math.Cos(a), cy + outerTickRadius * (float)Math.Sin(a));
        }

        // ---------- 2. Track ring ----------
        canvas.StrokeSize = strokeWidth;
        canvas.StrokeColor = TrackColor.WithAlpha(0.5f);
        canvas.DrawCircle(cx, cy, radius);

        // ---------- 3. Coloured segments ----------
        if (total > 0 && progress > 0f)
        {
            var segments = new[]
            {
                (Count: Math.Max(0, ApprovedCount), Color: ApprovedColor),
                (Count: Math.Max(0, PendingCount),  Color: PendingColor),
                (Count: Math.Max(0, RejectedCount), Color: RejectedColor)
            };

            int nonZero = segments.Count(s => s.Count > 0);
            float capDegrees = (float)((strokeWidth / 2f) / radius * 180.0 / Math.PI);
            float trim = nonZero > 1 ? capDegrees + SegmentGapDegrees / 2f : 0f;

            float currentAngle = -90f;

            foreach (var seg in segments)
            {
                if (seg.Count <= 0)
                    continue;

                float sweep = (seg.Count / (float)total) * 360f * progress;
                if (sweep <= 0.5f)
                    continue;

                float start = currentAngle + trim;
                float end = currentAngle + sweep - trim;

                if (nonZero == 1 && progress >= 0.999f)
                {
                    DrawGlowStroke(canvas, seg.Color, strokeWidth, () => canvas.DrawCircle(cx, cy, radius));
                    DrawInnerShade(canvas, seg.Color, strokeWidth, () => canvas.DrawCircle(cx, cy, radius - strokeWidth * 0.28f));
                    DrawHighlight(canvas, strokeWidth, () => canvas.DrawCircle(cx, cy, radius + strokeWidth * 0.24f));
                }
                else if (end - start > 0.5f)
                {
                    DrawGlowStroke(canvas, seg.Color, strokeWidth,
                        () => canvas.DrawArc(left, top, diameter, diameter, start, end, false, false));

                    float sr = radius - strokeWidth * 0.28f;
                    DrawInnerShade(canvas, seg.Color, strokeWidth,
                        () => canvas.DrawArc(cx - sr, cy - sr, sr * 2f, sr * 2f, start, end, false, false));

                    float hr = radius + strokeWidth * 0.24f;
                    DrawHighlight(canvas, strokeWidth,
                        () => canvas.DrawArc(cx - hr, cy - hr, hr * 2f, hr * 2f, start, end, false, false));
                }
                else
                {
                    // Very small share: neat dot in the middle of its slice
                    float mid = (float)((currentAngle + sweep / 2f) * Math.PI / 180.0);
                    float dx = cx + radius * (float)Math.Cos(mid);
                    float dy = cy - radius * (float)Math.Sin(mid);

                    canvas.SetShadow(new SizeF(0, 2), 6, seg.Color.WithAlpha(0.5f));
                    canvas.FillColor = seg.Color;
                    canvas.FillCircle(dx, dy, strokeWidth / 2f);
                    canvas.SetShadow(SizeF.Zero, 0, null);
                }

                currentAngle += sweep;
            }
        }

        // ---------- 4. Centre disc (raised, soft radial shade) ----------
        float innerRadius = Math.Max(10f, radius - strokeWidth * 0.5f - 5f);

        canvas.SetShadow(new SizeF(0, 3), 10, Colors.Black.WithAlpha(0.14f));
        canvas.FillColor = CenterHoleColor;
        canvas.FillCircle(cx, cy, innerRadius);
        canvas.SetShadow(SizeF.Zero, 0, null);

        var radial = new RadialGradientPaint
        {
            StartColor = CenterHoleColor,
            EndColor = Blend(CenterHoleColor, TrackColor, 0.45f)
        };
        canvas.SetFillPaint(radial, new RectF(cx - innerRadius, cy - innerRadius, innerRadius * 2f, innerRadius * 2f));
        canvas.FillCircle(cx, cy, innerRadius);

        canvas.StrokeSize = 1f;
        canvas.StrokeColor = TrackColor.WithAlpha(0.8f);
        canvas.DrawCircle(cx, cy, innerRadius);

        // ---------- 5. Centre text ----------
        int animatedTotal = (int)Math.Round(total * progress);
        string formattedCount = FormatCenterCount(animatedTotal);

        float baseNumberFont = Math.Max(14f, size * 0.19f);
        float lengthScale = formattedCount.Length switch
        {
            <= 2 => 1.00f,
            3 => 0.80f,
            4 => 0.66f,
            5 => 0.56f,
            6 => 0.48f,
            _ => 0.42f
        };

        float numberFontSize = Math.Max(10.5f, baseNumberFont * lengthScale);
        float maxTextWidth = innerRadius * 1.76f;

        canvas.Font = Microsoft.Maui.Graphics.Font.DefaultBold;
        canvas.FontColor = PrimaryTextColor;
        canvas.FontSize = numberFontSize;
        canvas.DrawString(
            formattedCount,
            cx - maxTextWidth / 2f,
            cy - innerRadius * 0.64f,
            maxTextWidth,
            innerRadius * 0.72f,
            HorizontalAlignment.Center,
            VerticalAlignment.Center);

        canvas.Font = Microsoft.Maui.Graphics.Font.Default;
        canvas.FontColor = SecondaryTextColor;
        canvas.FontSize = Math.Max(7.5f, Math.Min(size * 0.068f, innerRadius * 0.24f));
        canvas.DrawString(
            "Total",
            cx - maxTextWidth / 2f,
            cy + innerRadius * 0.04f,
            maxTextWidth,
            innerRadius * 0.34f,
            HorizontalAlignment.Center,
            VerticalAlignment.Center);

        // Three status dots under the label
        float dotR = Math.Max(1.8f, innerRadius * 0.055f);
        float dotGap = dotR * 3.2f;
        float dotY = cy + innerRadius * 0.54f;
        canvas.FillColor = ApprovedColor; canvas.FillCircle(cx - dotGap, dotY, dotR);
        canvas.FillColor = PendingColor; canvas.FillCircle(cx, dotY, dotR);
        canvas.FillColor = RejectedColor; canvas.FillCircle(cx + dotGap, dotY, dotR);

        canvas.RestoreState();
    }

    /// <summary>Main coloured stroke with a soft coloured glow beneath it.</summary>
    private static void DrawGlowStroke(ICanvas canvas, Color color, float strokeWidth, Action draw)
    {
        canvas.SetShadow(new SizeF(0, 2), 8, color.WithAlpha(0.5f));
        canvas.StrokeLineCap = LineCap.Round;
        canvas.StrokeSize = strokeWidth;
        canvas.StrokeColor = color;
        draw();
        canvas.SetShadow(SizeF.Zero, 0, null);
    }

    /// <summary>Darker band on the inner edge, gives the ring a rounded, tube-like depth.</summary>
    private static void DrawInnerShade(ICanvas canvas, Color color, float strokeWidth, Action draw)
    {
        canvas.StrokeLineCap = LineCap.Round;
        canvas.StrokeSize = strokeWidth * 0.36f;
        canvas.StrokeColor = Blend(color, Colors.Black, 0.18f);
        draw();
    }

    /// <summary>Thin light band along the outer edge for a glossy look.</summary>
    private static void DrawHighlight(ICanvas canvas, float strokeWidth, Action draw)
    {
        canvas.StrokeLineCap = LineCap.Round;
        canvas.StrokeSize = strokeWidth * 0.2f;
        canvas.StrokeColor = Colors.White.WithAlpha(0.35f);
        draw();
    }

    private static Color Blend(Color a, Color b, float t)
    {
        return new Color(
            a.Red + (b.Red - a.Red) * t,
            a.Green + (b.Green - a.Green) * t,
            a.Blue + (b.Blue - a.Blue) * t,
            a.Alpha);
    }

    private static string FormatCenterCount(int value)
    {
        return Math.Max(0, value).ToString("N0");
    }
}