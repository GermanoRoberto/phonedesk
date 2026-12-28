namespace PhoneBox.Agent;

/// <summary>
/// Themes that left the app because they looked too much like others. A settings file that still names one becomes
/// "custom" with the same colours, so the phone keeps the look instead of falling back to the default theme.
/// </summary>
internal static class RetiredThemes
{
    private static readonly Dictionary<string, CustomThemeConfig> Calm = new(StringComparer.OrdinalIgnoreCase)
    {
        ["cyber-violet"] = new() { BgStart = "#0e0b14", BgEnd = "#17121f", BgAngle = 135, Text = "#faf5ff", Muted = "#c4b5fd", Clock = "#c4b5fd", Accent = "#c4b5fd", CardBg = "#2a2338", CardOpacity = 55, CardBorder = "#3b3350", CardRadius = 18 },
        ["espresso-gold"] = new() { BgStart = "#0f0b08", BgEnd = "#241911", BgAngle = 135, Text = "#fefce8", Muted = "#d6bc98", Clock = "#facc15", Accent = "#eab308", CardBg = "#713f12", CardOpacity = 22, CardBorder = "#facc15", CardRadius = 18 },
        ["ocean-mint"] = new() { BgStart = "#06121f", BgEnd = "#0b1d2e", BgAngle = 135, Text = "#f0f9ff", Muted = "#94b8cc", Clock = "#5eead4", Accent = "#5eead4", CardBg = "#0f2a3f", CardOpacity = 55, CardBorder = "#1e3a52", CardRadius = 18 },
        ["solar-coral"] = new() { BgStart = "#140c0a", BgEnd = "#1f1310", BgAngle = 135, Text = "#fff7ed", Muted = "#d6b8a3", Clock = "#fb923c", Accent = "#fb923c", CardBg = "#2a1a14", CardOpacity = 60, CardBorder = "#4a2c22", CardRadius = 18 },
        ["matcha-cream"] = new() { BgStart = "#f5f3ec", BgEnd = "#e7e4d8", BgAngle = 135, Text = "#1c241b", Muted = "#52634f", Clock = "#15803d", Accent = "#16a34a", CardBg = "#ffffff", CardOpacity = 86, CardBorder = "#cbd5c0", CardRadius = 16 },
        ["apple-standby"] = new() { BgStart = "#000000", BgEnd = "#000000", BgAngle = 135, Text = "#ffffff", Muted = "#98989d", Clock = "#ff453a", Accent = "#ff9f0a", CardBg = "#1c1c1e", CardOpacity = 85, CardBorder = "#ffffff", CardRadius = 20 },
        ["nest-hub"] = new() { BgStart = "#171c22", BgEnd = "#232b35", BgAngle = 135, Text = "#e8eaed", Muted = "#9aa0a6", Clock = "#e8eaed", Accent = "#8ab4f8", CardBg = "#8ab4f8", CardOpacity = 14, CardBorder = "#8ab4f8", CardRadius = 20 },
        ["nothing-led"] = new() { BgStart = "#0a0a0a", BgEnd = "#0a0a0a", BgAngle = 135, Text = "#ffffff", Muted = "#737373", Clock = "#ffffff", Accent = "#ff2e2e", CardBg = "#ffffff", CardOpacity = 6, CardBorder = "#ffffff", CardRadius = 14 },
        ["gaming-hud"] = new() { BgStart = "#0b0d12", BgEnd = "#121620", BgAngle = 135, Text = "#f8fafc", Muted = "#94a3b8", Clock = "#e2e8f0", Accent = "#22d3ee", CardBg = "#1e293b", CardOpacity = 36, CardBorder = "#334155", CardRadius = 14 },
        ["malha-aurora"] = new() { BgStart = "#070a14", BgEnd = "#070a14", BgAngle = 135, Text = "#f8fafc", Muted = "#a5b4fc", Clock = "#f8fafc", Accent = "#34d399", CardBg = "#0f172a", CardOpacity = 45, CardBorder = "#ffffff", CardRadius = 20 },
    };

    /// <summary>The same themes with "Cores vibrantes" on (the others have no colourful version).</summary>
    private static readonly Dictionary<string, CustomThemeConfig> Vibrant = new(StringComparer.OrdinalIgnoreCase)
    {
        ["cyber-violet"] = new() { BgStart = "#0c0617", BgEnd = "#200f3d", BgAngle = 135, Text = "#faf5ff", Muted = "#c4b5fd", Clock = "#c084fc", Accent = "#a855f7", CardBg = "#6d28d9", CardOpacity = 22, CardBorder = "#c084fc", CardRadius = 18 },
        ["ocean-mint"] = new() { BgStart = "#041221", BgEnd = "#0a2940", BgAngle = 135, Text = "#f0f9ff", Muted = "#7dd3fc", Clock = "#5eead4", Accent = "#38bdf8", CardBg = "#0369a1", CardOpacity = 20, CardBorder = "#5eead4", CardRadius = 18 },
        ["solar-coral"] = new() { BgStart = "#170a09", BgEnd = "#301410", BgAngle = 135, Text = "#fff7ed", Muted = "#fdba74", Clock = "#fb7185", Accent = "#f97316", CardBg = "#9a3412", CardOpacity = 22, CardBorder = "#fb7185", CardRadius = 18 },
        ["gaming-hud"] = new() { BgStart = "#090514", BgEnd = "#1b0a2e", BgAngle = 135, Text = "#f8fafc", Muted = "#a78bfa", Clock = "#22d3ee", Accent = "#f43f5e", CardBg = "#1e1b4b", CardOpacity = 36, CardBorder = "#f43f5e", CardRadius = 14 },
        ["malha-aurora"] = new() { BgStart = "#070a14", BgEnd = "#070a14", BgAngle = 135, Text = "#f8fafc", Muted = "#c4b5fd", Clock = "#f8fafc", Accent = "#34d399", CardBg = "#0f172a", CardOpacity = 40, CardBorder = "#ffffff", CardRadius = 20 },
    };

    internal static void Migrate(DisplayConfig d)
    {
        if (d.Theme is not { } id || !Calm.TryGetValue(id.Trim(), out var calm)) return;
        id = id.Trim();
        var from = d.Vibrant && Vibrant.TryGetValue(id, out var colourful) ? colourful : calm;
        // same rule as the panel: a saved accent only counts when the user picked one that is not the theme's own
        var own = string.IsNullOrWhiteSpace(d.Accent) || Same(d.Accent, "#2dd4bf") || Same(d.Accent, calm.Accent)
            || (Vibrant.TryGetValue(id, out var v) && Same(d.Accent, v.Accent));
        d.CustomTheme = new()
        {
            BgStart = from.BgStart, BgEnd = from.BgEnd, BgAngle = from.BgAngle, Text = from.Text, Muted = from.Muted, Clock = from.Clock,
            Accent = own ? from.Accent : d.Accent, CardBg = from.CardBg, CardOpacity = from.CardOpacity, CardBorder = from.CardBorder,
            CardRadius = from.CardRadius, CustomCss = d.CustomTheme?.CustomCss,
        };
        d.Accent = d.CustomTheme.Accent;
        d.Theme = "custom";
    }

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
