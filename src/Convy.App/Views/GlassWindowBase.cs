using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Convy.App.Native;

namespace Convy.App.Views;

/// <summary>Rahmenloses Milchglas-Fenster mit eigener Schließen-Schaltfläche.</summary>
internal class GlassWindowBase : Window
{
    public GlassWindowBase(string title, double width, double height)
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Width = width;
        Height = height;
        Topmost = true;
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var card = new Border
        {
            CornerRadius = new CornerRadius(16),
            Background = Theme.GlassSurface(width - 32, height - 32, 16, Theme.PanelFill(), 0.55, deep: true),
            BorderBrush = Theme.Rim(false),
            BorderThickness = new Thickness(1.5),
            Effect = Theme.WindowShadow(),
            Margin = new Thickness(16)
        };

        var root = new DockPanel { Margin = new Thickness(18, 12, 18, 18) };
        var header = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var titleBlock = new TextBlock
        {
            Text = title,
            FontFamily = Theme.Inter,
            FontSize = 18,
            FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.White,
            VerticalAlignment = VerticalAlignment.Center
        };
        var close = new Button { Content = "×" };
        Theme.StyleCloseButton(close);
        close.Click += (_, _) => Close();
        header.Children.Add(titleBlock);
        Grid.SetColumn(close, 1);
        header.Children.Add(close);
        DockPanel.SetDock(header, Dock.Top);
        root.Children.Add(header);

        Body = new DockPanel();
        root.Children.Add(Body);
        card.Child = root;
        Content = card;

        header.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ButtonState == MouseButtonState.Pressed) try { DragMove(); } catch { }
        };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };

        Loaded += (_, _) =>
        {
            if (PresentationSource.FromVisual(this) is HwndSource src)
            {
                NativeMethods.RoundCorners(src.Handle);
                NativeMethods.UseDarkMode(src.Handle);
                // Getöntes Acryl, Fallback ist das gemalte Milchglas.
                NativeMethods.TryEnableAcrylic(src.Handle, 0x508C5A28);
            }
        };
    }

    protected DockPanel Body { get; }
}
