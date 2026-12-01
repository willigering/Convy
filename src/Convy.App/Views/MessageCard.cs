using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Convy.App.Views;

internal sealed class MessageCard : GlassWindowBase
{
    public MessageCard(string title, string message, string button = "Schließen") : base(title, 440, 260)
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
        var ok = new Button { Content = button, HorizontalAlignment = HorizontalAlignment.Right };
        Theme.StyleFlatButton(ok, accent: true);
        ok.Click += (_, _) => Close();
        var stack = new StackPanel();
        stack.Children.Add(text);
        stack.Children.Add(ok);
        Body.Children.Add(stack);
    }

    public static void Show(string title, string message, Window? owner = null)
    {
        var card = new MessageCard(title, message);
        if (owner is not null) card.Owner = owner;
        card.ShowDialog();
    }
}
