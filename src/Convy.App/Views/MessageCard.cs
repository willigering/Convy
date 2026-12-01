using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Convy.App.Views;

internal sealed class MessageCard : GlassWindowBase
{
    public bool Confirmed { get; private set; }

    public MessageCard(string title, string message, string button = "Schließen", string? secondary = null) : base(title, 460, 270)
    {
        var text = new TextBlock
        {
            Text = message,
            FontFamily = Theme.Inter,
            FontSize = 14.5,
            Foreground = Theme.EstimateBrush,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 18)
        };
        var ok = new Button { Content = button, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(8, 0, 0, 0) };
        Theme.StyleFlatButton(ok, accent: true);
        ok.Click += (_, _) => { Confirmed = true; Close(); };
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        if (secondary is not null)
        {
            var no = new Button { Content = secondary };
            Theme.StyleFlatButton(no, accent: false);
            no.Click += (_, _) => Close();
            row.Children.Add(no);
        }
        row.Children.Add(ok);
        var stack = new StackPanel();
        stack.Children.Add(text);
        stack.Children.Add(row);
        Body.Children.Add(stack);
    }

    public static void Show(string title, string message, Window? owner = null)
    {
        var card = new MessageCard(title, message);
        if (owner is not null) card.Owner = owner;
        card.ShowDialog();
    }

    /// <summary>Zwei Schaltflächen; Rückgabe true bei der Hauptaktion.</summary>
    public static bool Ask(string title, string message, string yes, string no)
    {
        var card = new MessageCard(title, message, yes, no);
        card.ShowDialog();
        return card.Confirmed;
    }
}
