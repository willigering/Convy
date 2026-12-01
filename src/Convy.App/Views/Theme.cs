using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace Convy.App.Views;

internal static class Theme
{
    public static readonly FontFamily Inter = new(new Uri("pack://application:,,,/"), "./Fonts/#Inter");

    public static readonly Color Lilac = Color.FromRgb(0x8F, 0xD3, 0xFF);
    public static readonly Color LilacDeep = Color.FromRgb(0x4F, 0xA8, 0xF0);
    public static readonly Color LilacBorder = Color.FromRgb(0xD6, 0xEF, 0xFF);
    public static readonly Color EstimateText = Color.FromRgb(0xEA, 0xF6, 0xFF);
    public static readonly Color TagText = Color.FromRgb(0xD6, 0xEF, 0xFF);
    public static readonly Color SelectionFill = Color.FromArgb(0x55, 0x4C, 0xC2, 0xFF);
    public static readonly Color SelectionBorder = Color.FromRgb(0x7D, 0xC8, 0xF5);

    public static readonly Brush LilacBrush = new SolidColorBrush(Lilac);
    public static readonly Brush LilacBorderBrush = new SolidColorBrush(LilacBorder);
    public static readonly Brush EstimateBrush = new SolidColorBrush(EstimateText);
    public static readonly Brush TagBrush = new SolidColorBrush(TagText);
    public static readonly Brush WhiteBrush = Brushes.White;
    public static readonly Brush MuteBrush = new SolidColorBrush(Color.FromRgb(0xC2, 0xD6, 0xE6));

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
        b.GradientStops.Add(new GradientStop(Color.FromArgb(0x55, 0xBE, 0xE3, 0xFF), 0.5));
        b.GradientStops.Add(new GradientStop(Color.FromArgb(active ? (byte)0xB0 : (byte)0x90, 0xD6, 0xEF, 0xFF), 1));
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

        var shade = new LinearGradientBrush { StartPoint = new Point(0.5, 0), EndPoint = new Point(0.5, 1) };
        shade.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0x2A, 0x6A, 0xB0), 0));
        shade.GradientStops.Add(new GradientStop(Color.FromArgb(deep ? (byte)0x58 : (byte)0x3A, 0x2A, 0x6A, 0xB0), 1));
        shade.Freeze();
        group.Children.Add(new GeometryDrawing(shade, null, new RectangleGeometry(new Rect(0, h * 0.45, w, h * 0.55), radius, radius)));

        var shine = new LinearGradientBrush { StartPoint = new Point(0.5, 0), EndPoint = new Point(0.5, 1) };
        shine.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(0xFF * Math.Clamp(gloss, 0, 1) * 0.62), 0xFF, 0xFF, 0xFF), 0));
        shine.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(0xFF * Math.Clamp(gloss, 0, 1) * 0.04), 0xFF, 0xFF, 0xFF), 1));
        shine.Freeze();
        var inset = Math.Min(2.5, Math.Min(w, h) / 10);
        group.Children.Add(new GeometryDrawing(shine, null,
            new RectangleGeometry(new Rect(inset, inset, Math.Max(1, w - 2 * inset), Math.Max(1, h * 0.46)), Math.Max(1, radius - inset), Math.Max(1, radius - inset))));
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

    /// <summary>Glänzende, leicht erhabene Schaltfläche (harte Kante in der Mitte wie bei Aqua-Glas).</summary>
    public static Brush GlossyButtonFill(bool accent)
    {
        var b = new LinearGradientBrush { StartPoint = new Point(0.5, 0), EndPoint = new Point(0.5, 1) };
        if (accent)
        {
            b.GradientStops.Add(new GradientStop(Color.FromArgb(0xE0, 0xC4, 0xE6, 0xFF), 0));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(0xC8, 0x8C, 0xCB, 0xF8), 0.49));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(0xC8, 0x5A, 0xA6, 0xE8), 0.5));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(0xD0, 0x86, 0xC6, 0xF8), 1));
        }
        else
        {
            b.GradientStops.Add(new GradientStop(Color.FromArgb(0x78, 0xE2, 0xF3, 0xFF), 0));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(0x40, 0xB4, 0xDC, 0xFA), 0.49));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(0x38, 0x7C, 0xB8, 0xEA), 0.5));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(0x50, 0xA6, 0xD2, 0xF5), 1));
        }
        b.Freeze();
        return b;
    }

    public static DropShadowEffect WindowShadow() => new()
    {
        Color = Color.FromRgb(0x08, 0x1C, 0x36),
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
        // Klares Glas mit minimal hellblauem Hauch: oben etwas heller (Glanz), unten fast durchsichtig.
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0x52, 0xD8, 0xEF, 0xFF), 0));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0x26, 0xB4, 0xDC, 0xFA), 0.5));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0x30, 0xA6, 0xD2, 0xF5), 1));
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
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0x9C, 0xB4, 0xE2, 0xFF), 0));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0x70, 0x7C, 0xC4, 0xF5), 0.5));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0x80, 0x5C, 0xAE, 0xEE), 1));
        brush.Freeze();
        return brush;
    }

    public static DropShadowEffect IdleShadow() => new()
    {
        Color = Color.FromRgb(0x14, 0x34, 0x58),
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
        button.FontFamily = Inter;
        button.FontSize = 14.5;
        button.FontWeight = FontWeights.SemiBold;
        button.Foreground = Brushes.White;
        button.Background = GlossyButtonFill(accent);
        button.BorderBrush = Rim(accent);
        button.Effect = new DropShadowEffect { Color = Color.FromRgb(0x08, 0x1C, 0x36), BlurRadius = 8, ShadowDepth = 2, Direction = 270, Opacity = 0.4 };
        button.BorderThickness = new Thickness(1);
        button.Padding = new Thickness(18, 8, 18, 8);
        button.Cursor = Cursors.Hand;
        button.Template = FlatButtonTemplate();
    }

    public static void StyleCloseButton(Button button)
    {
        button.Width = 30;
        button.Height = 30;
        button.FontSize = 18;
        button.FontFamily = Inter;
        button.Foreground = Brushes.White;
        button.Background = Brushes.Transparent;
        button.BorderThickness = new Thickness(0);
        button.Cursor = Cursors.Hand;
        button.ToolTip = "Schließen";
        button.Template = CloseButtonTemplate();
    }

    static ControlTemplate FlatButtonTemplate()
    {
        var border = new FrameworkElementFactory(typeof(Border), "bd");
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        border.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        border.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        border.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        border.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent) });
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        content.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(content);
        return new ControlTemplate(typeof(Button)) { VisualTree = border };
    }

    static ControlTemplate CloseButtonTemplate()
    {
        var border = new FrameworkElementFactory(typeof(Border), "bd");
        border.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        border.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        content.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(content);
        return new ControlTemplate(typeof(Button)) { VisualTree = border };
    }
}
