using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace Convy.App.Views;

internal static class Theme
{
    public static readonly FontFamily Inter = new("Segoe UI Variable Text, Segoe UI");

    public static readonly Color Lilac = Color.FromRgb(0x86, 0xDD, 0xCC);
    public static readonly Color LilacDeep = Color.FromRgb(0x2C, 0x82, 0x7A);
    public static readonly Color LilacBorder = Color.FromRgb(0xC2, 0xED, 0xE2);
    public static readonly Color EstimateText = Color.FromRgb(0xEF, 0xF6, 0xF4);
    public static readonly Color TagText = Color.FromRgb(0xC2, 0xED, 0xE2);
    public static readonly Color SelectionFill = Color.FromArgb(0x55, 0x44, 0xAD, 0x9C);
    public static readonly Color SelectionBorder = Color.FromRgb(0x86, 0xDD, 0xCC);

    public static readonly Brush LilacBrush = new SolidColorBrush(Lilac);
    public static readonly Brush LilacBorderBrush = new SolidColorBrush(LilacBorder);
    public static readonly Brush EstimateBrush = new SolidColorBrush(EstimateText);
    public static readonly Brush TagBrush = new SolidColorBrush(TagText);
    public static readonly Brush WhiteBrush = Brushes.White;
    public static readonly Brush MuteBrush = new SolidColorBrush(Color.FromRgb(0xA8, 0xBA, 0xB8));

    public static readonly Brush InactiveBorder = new SolidColorBrush(Color.FromArgb(0xA6, 0xEA, 0xF7, 0xFF));
    public static readonly Brush SubtleBorder = new SolidColorBrush(Color.FromArgb(0x28, 0xFF, 0xFF, 0xFF));

    static Theme()
    {
        foreach (var b in new Brush[] { LilacBrush, LilacBorderBrush, EstimateBrush, TagBrush, MuteBrush, InactiveBorder, SubtleBorder })
            b.Freeze();
    }

    /// <summary>Kante wie bei echtem Glas: oben links hell, unten rechts schwach.</summary>
    public static Brush Rim(bool active)
    {
        var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
        b.GradientStops.Add(new GradientStop(Color.FromArgb(active ? (byte)0xFF : (byte)0xE8, 0xFF, 0xFF, 0xFF), 0));
        b.GradientStops.Add(new GradientStop(Color.FromArgb(0x55, 0xBE, 0xE8, 0xDE), 0.5));
        b.GradientStops.Add(new GradientStop(Color.FromArgb(active ? (byte)0xB0 : (byte)0x90, 0xC2, 0xED, 0xE2), 1));
        b.Freeze();
        return b;
    }

    /// <summary>
    /// Gewölbte Glasfläche: Grundfarbe, dunklere Unterkante (Tiefe) und ein Glanzlicht auf der oberen Hälfte.
    /// Die Maße sind fest, damit die Rundungen nicht verzerrt werden.
    /// </summary>
    public static Brush GlassSurface(double w, double h, double radius, Brush baseFill, double gloss = 0.5, bool deep = false)
    {
        var group = new DrawingGroup();
        var shape = new RectangleGeometry(new Rect(0, 0, w, h), radius, radius);
        group.Children.Add(new GeometryDrawing(baseFill, null, shape));

        // Continuous reflections avoid a hard horizontal seam through the glass.
        var shade = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
        shade.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0x10, 0x25, 0x24), 0));
        shade.GradientStops.Add(new GradientStop(Color.FromArgb(deep ? (byte)0x48 : (byte)0x30, 0x10, 0x25, 0x24), 1));
        group.Children.Add(new GeometryDrawing(shade, null, shape));

        var shine = new RadialGradientBrush
        {
            Center = new Point(0.18, 0),
            GradientOrigin = new Point(0.12, 0),
            RadiusX = 1.15,
            RadiusY = 0.85
        };
        shine.GradientStops.Add(new GradientStop(Color.FromArgb(
            (byte)(255 * Math.Clamp(gloss, 0, 1) * 0.42), 255, 255, 255), 0));
        shine.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 1));
        group.Children.Add(new GeometryDrawing(shine, null, shape));

        var inset = 2.5;
        var inner = new RectangleGeometry(
            new Rect(inset, inset, Math.Max(1, w - inset * 2), Math.Max(1, h - inset * 2)),
            Math.Max(1, radius - inset), Math.Max(1, radius - inset));
        group.Children.Add(new GeometryDrawing(null,
            new Pen(new SolidColorBrush(Color.FromArgb(0x28, 255, 255, 255)), 0.7), inner));
        group.Freeze();

        var brush = new DrawingBrush(group)
        {
            Stretch = Stretch.None,
            ViewboxUnits = BrushMappingMode.Absolute,
            Viewbox = new Rect(0, 0, w, h),
            ViewportUnits = BrushMappingMode.Absolute,
            Viewport = new Rect(0, 0, w, h)
        };
        brush.Freeze();
        return brush;
    }

    /// <summary>Ruhiger Glasverlauf ohne harte Mittelkante.</summary>
    public static Brush GlossyButtonFill(bool accent)
    {
        var b = new LinearGradientBrush { StartPoint = new Point(0.5, 0), EndPoint = new Point(0.5, 1) };
        b.GradientStops.Add(new GradientStop(
            Color.FromArgb(accent ? (byte)0xB0 : (byte)0x68, 0xB9, 0xD6, 0xED), 0));
        b.GradientStops.Add(new GradientStop(
            Color.FromArgb(accent ? (byte)0xB8 : (byte)0x78, 0x42, 0x67, 0x89), 1));
        b.Freeze();
        return b;
    }

    public static DropShadowEffect WindowShadow() => new()
    {
        Color = Color.FromRgb(0x08, 0x16, 0x17),
        BlurRadius = 26,
        ShadowDepth = 6,
        Direction = 270,
        Opacity = 0.55,
        RenderingBias = RenderingBias.Quality
    };

    public static Brush InactiveFill()
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0.5, 0),
            EndPoint = new Point(0.5, 1)
        };
        // Getöntes Graphitglas mit sanftem Petrolhauch: oben etwas heller (Glanz), unten fast durchsichtig.
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0xC0, 0x42, 0x61, 0x60), 0));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0xC0, 0x24, 0x30, 0x33), 0.5));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0xD0, 0x1C, 0x25, 0x27), 1));
        brush.Freeze();
        return brush;
    }

    /// <summary>Etwas dichteres Glas für Fenster mit viel Text (Einstellungen, Fortschritt).</summary>
    public static Brush PanelFill()
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0.5, 0),
            EndPoint = new Point(0.5, 1)
        };
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0x96, 0x4A, 0x86, 0xC4), 0));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0xAA, 0x1E, 0x4A, 0x7C), 1));
        brush.Freeze();
        return brush;
    }

    public static DropShadowEffect TextShadow() => new()
    {
        Color = Color.FromRgb(0x0B, 0x1C, 0x2E),
        BlurRadius = 5,
        ShadowDepth = 0,
        Opacity = 0.85
    };

    public static Brush ActiveFill()
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0.5, 0),
            EndPoint = new Point(0.5, 1)
        };
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0xD0, 0x86, 0xDD, 0xCC), 0));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0xD0, 0x32, 0x6F, 0x68), 0.5));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0xE0, 0x16, 0x3F, 0x3D), 1));
        brush.Freeze();
        return brush;
    }

    public static DropShadowEffect IdleShadow() => new()
    {
        Color = Color.FromRgb(0x14, 0x2A, 0x29),
        BlurRadius = 16,
        ShadowDepth = 3,
        Direction = 270,
        Opacity = 0.38,
        RenderingBias = RenderingBias.Quality
    };

    public static DropShadowEffect LilacGlow(double blur = 18, double opacity = 0.9) => new()
    {
        Color = Lilac,
        BlurRadius = blur,
        ShadowDepth = 0,
        Opacity = opacity,
        RenderingBias = RenderingBias.Quality
    };

    public static void StyleFlatButton(Button button, bool accent)
    {
        button.Style = (Style)Application.Current.FindResource(accent ? "PrimaryButton" : "SecondaryButton");
    }

    public static void StyleCloseButton(Button button)
    {
        button.Style = (Style)Application.Current.FindResource("IconButton");
        button.Content = "\uE8BB";
        button.ToolTip = "Schließen";
        button.Width = 32;
        button.Height = 32;
    }

}
