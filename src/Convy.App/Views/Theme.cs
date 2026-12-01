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
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0xB8, 0x2E, 0x4A, 0x68), 0));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0xA8, 0x22, 0x39, 0x55), 1));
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
        button.Background = accent ? ActiveFill() : InactiveFill();
        button.BorderBrush = accent ? LilacBorderBrush : InactiveBorder;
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
