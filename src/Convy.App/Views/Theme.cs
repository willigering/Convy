using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace Convy.App.Views;

internal static class Theme
{
    public static readonly FontFamily Inter = new(new Uri("pack://application:,,,/"), "./Fonts/#Inter");

    public static readonly Color Lilac = Color.FromRgb(0xA7, 0x8B, 0xFA);
    public static readonly Color LilacDeep = Color.FromRgb(0x8B, 0x5C, 0xF6);
    public static readonly Color LilacBorder = Color.FromRgb(0xC4, 0xB5, 0xFD);
    public static readonly Color EstimateText = Color.FromRgb(0xC9, 0xC4, 0xD8);
    public static readonly Color TagText = Color.FromRgb(0xC4, 0xB5, 0xFD);
    public static readonly Color SelectionFill = Color.FromArgb(0x55, 0x4C, 0xC2, 0xFF);
    public static readonly Color SelectionBorder = Color.FromRgb(0x7D, 0xC8, 0xF5);

    public static readonly Brush LilacBrush = new SolidColorBrush(Lilac);
    public static readonly Brush LilacBorderBrush = new SolidColorBrush(LilacBorder);
    public static readonly Brush EstimateBrush = new SolidColorBrush(EstimateText);
    public static readonly Brush TagBrush = new SolidColorBrush(TagText);
    public static readonly Brush WhiteBrush = Brushes.White;
    public static readonly Brush MuteBrush = new SolidColorBrush(Color.FromRgb(0x9A, 0x96, 0xB0));

    public static readonly Brush InactiveBorder = new SolidColorBrush(Color.FromArgb(0x38, 0xFF, 0xFF, 0xFF));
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
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0xE8, 0x3A, 0x3F, 0x52), 0));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0xD1, 0x2A, 0x2E, 0x3F), 0.45));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0xE0, 0x1C, 0x1F, 0x2C), 1));
        brush.Freeze();
        return brush;
    }

    public static Brush ActiveFill()
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0.5, 0),
            EndPoint = new Point(0.5, 1)
        };
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0xD8, 0x6B, 0x55, 0xA8), 0));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0xBF, 0x4C, 0x3A, 0x7A), 0.5));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0xCC, 0x3A, 0x2C, 0x64), 1));
        brush.Freeze();
        return brush;
    }

    public static DropShadowEffect IdleShadow() => new()
    {
        Color = Colors.Black,
        BlurRadius = 16,
        ShadowDepth = 3,
        Direction = 270,
        Opacity = 0.42,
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
