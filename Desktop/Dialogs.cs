using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Npp;

internal static class Dialogs
{
    public static Window Message(string title, string text, WindowStartupLocation location, bool confirm = false)
    {
        var window = new Window
        {
            Title = title,
            Width = 480,
            MaxHeight = 600,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            WindowStartupLocation = location
        };
        var ok = new Button { Content = confirm ? "Да" : "Закрыть", IsDefault = !confirm };
        ok.Click += (_, _) => window.Close(true);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8 };
        buttons.Children.Add(ok);
        if (confirm)
        {
            var cancel = new Button { Content = "Нет", IsDefault = true, IsCancel = true };
            cancel.Click += (_, _) => window.Close(false);
            buttons.Children.Add(cancel);
        }
        window.Content = new StackPanel
        {
            Margin = new Thickness(16),
            Spacing = 14,
            Children =
            {
                new ScrollViewer { MaxHeight = 460, Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap } },
                buttons
            }
        };
        return window;
    }

    public static Task<bool> Show(Window owner, string title, string text, bool confirm = false) =>
        Message(title, text, WindowStartupLocation.CenterOwner, confirm).ShowDialog<bool>(owner);
}
