using System.Windows;
using System.Windows.Media;

namespace DoItNow.Views
{
    /// <summary>
    /// Paleta fija y local del widget. No crea temas ni brushes globales: solo
    /// reemplaza claves <c>W*</c> en los recursos de la ventana, así que el resto
    /// de DoItNow conserva su tema intacto.
    /// </summary>
    public sealed class WidgetPalette
    {
        public string Base { get; init; } = "#17161F";
        public string Card { get; init; } = "#201E2B";
        public string Input { get; init; } = "#100F17";
        public string Text { get; init; } = "#F1F0FA";
        public string Muted { get; init; } = "#A39FB8";
        public string Dim { get; init; } = "#6A6680";
        public string Accent { get; init; } = "#A78BFA";
        public string Accent2 { get; init; } = "#7DD3FC";
        public string AccentInk { get; init; } = "#14121C";
        public string Line { get; init; } = "#0FFFFFFF";
        public string LineSoft { get; init; } = "#0BFFFFFF";
        public string Track { get; init; } = "#14FFFFFF";
        public string Empty { get; init; } = "#44475F";
        public string ButtonBackground { get; init; } = "#0FFFFFFF";
        public string ButtonHover { get; init; } = "#1AFFFFFF";
        public string ButtonForeground { get; init; } = "#73FFFFFF";
        public string Danger { get; init; } = "#FF8A94";
        public string DangerHover { get; init; } = "#22FF6B6B";
        public string DueOverdueBackground { get; init; } = "#22FF8A94";
        public string DueTodayBackground { get; init; } = "#26A78BFA";
        public string DueSoonBackground { get; init; } = "#267DD3FC";
        public string DueLaterBackground { get; init; } = "#14FFFFFF";
        public string Shadow { get; init; } = "#141428";
        public double ShadowOpacity { get; init; } = 0.5;

        public static WidgetPalette Dark { get; } = new();

        public static WidgetPalette Light { get; } = new()
        {
            Base = "#F5F3FC",
            Card = "#FFFFFF",
            Input = "#F6F4FE",
            Text = "#191724",
            Muted = "#5E5A72",
            Dim = "#8E8AA1",
            Accent = "#6D4AE0",
            Accent2 = "#0E8FB8",
            AccentInk = "#FFFFFF",
            Line = "#12000000",
            LineSoft = "#0D000000",
            Track = "#17000000",
            Empty = "#C9C5DA",
            ButtonBackground = "#0D000000",
            ButtonHover = "#14000000",
            ButtonForeground = "#6B000000",
            Danger = "#C2252C",
            DangerHover = "#18C2252C",
            DueOverdueBackground = "#17B3283A",
            DueTodayBackground = "#266D4AE0",
            DueSoonBackground = "#260E8FB8",
            DueLaterBackground = "#17000000",
            Shadow = "#1E1E46",
            ShadowOpacity = 0.26
        };

        /// <summary>Vuelca la paleta elegida en los recursos de la ventana.</summary>
        public static void Apply(ResourceDictionary resources, bool light)
        {
            var palette = light ? Light : Dark;

            resources["WBaseBrush"] = Brush(palette.Base);
            resources["WCardBrush"] = Brush(palette.Card);
            resources["WInputBrush"] = Brush(palette.Input);
            resources["WTextBrush"] = Brush(palette.Text);
            resources["WMutedBrush"] = Brush(palette.Muted);
            resources["WDimBrush"] = Brush(palette.Dim);
            resources["WAccentBrush"] = Brush(palette.Accent);
            resources["WAccent2Brush"] = Brush(palette.Accent2);
            resources["WAccentInkBrush"] = Brush(palette.AccentInk);
            resources["WLineBrush"] = Brush(palette.Line);
            resources["WLineSoftBrush"] = Brush(palette.LineSoft);
            resources["WTrackBrush"] = Brush(palette.Track);
            resources["WEmptyBrush"] = Brush(palette.Empty);
            resources["WBtnBgBrush"] = Brush(palette.ButtonBackground);
            resources["WBtnHoverBrush"] = Brush(palette.ButtonHover);
            resources["WBtnFgBrush"] = Brush(palette.ButtonForeground);
            resources["WDangerBrush"] = Brush(palette.Danger);
            resources["WDangerHoverBrush"] = Brush(palette.DangerHover);
            resources["WDueOverdueBgBrush"] = Brush(palette.DueOverdueBackground);
            resources["WDueTodayBgBrush"] = Brush(palette.DueTodayBackground);
            resources["WDueSoonBgBrush"] = Brush(palette.DueSoonBackground);
            resources["WDueLaterBgBrush"] = Brush(palette.DueLaterBackground);
        }

        public static Color ShadowColor(WidgetPalette palette) => ToColor(palette.Shadow);

        private static SolidColorBrush Brush(string hex)
        {
            var brush = new SolidColorBrush(ToColor(hex));
            brush.Freeze();
            return brush;
        }

        private static Color ToColor(string hex) =>
            (Color)ColorConverter.ConvertFromString(hex);
    }
}
