using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SetParam.App.Localization;

namespace SetParam.App.Views;

/// <summary>旧版 tk_messageBox 的 1:1 外观：问号/警告图标 + 文本 + 右对齐按钮。</summary>
public static class TkMessageBox
{
    public static async Task<bool> ShowAsync(
        Window? owner,
        string message,
        string title = "Confirmed",
        string buttons = "OK")
    {
        var dialog = new Window
        {
            Title = title,
            SizeToContent = SizeToContent.WidthAndHeight,
            CanResize = false,
            WindowStartupLocation = owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner,
            Background = new SolidColorBrush(Color.FromRgb(0xF0, 0xF0, 0xF0)),
            FontFamily = new FontFamily("Tahoma"),
            FontSize = 12,
        };

        var root = new Grid
        {
            Margin = new Thickness(16, 16, 16, 12),
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Auto),
            },
            ColumnDefinitions =
            {
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Auto),
            },
        };

        var icon = new TextBlock
        {
            Text = "!",
            FontFamily = new FontFamily("Arial"),
            FontSize = 32,
            FontWeight = FontWeight.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(0xC0, 0x00, 0x00)),
            Margin = new Thickness(0, 0, 16, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        root.Children.Add(icon);

        var text = new TextBlock
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 520,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(text, 1);
        root.Children.Add(text);

        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8,
            Margin = new Thickness(0, 16, 0, 0),
        };
        Grid.SetRow(panel, 1);
        Grid.SetColumn(panel, 0);
        Grid.SetColumnSpan(panel, 2);
        root.Children.Add(panel);

        var result = false;
        if (buttons.Contains("Yes", StringComparison.OrdinalIgnoreCase))
        {
            var yes = new Button { Content = "Yes", MinWidth = 72 };
            yes.Click += (_, _) => { result = true; dialog.Close(); };
            panel.Children.Add(yes);
            var no = new Button { Content = "No", MinWidth = 72 };
            no.Click += (_, _) => { result = false; dialog.Close(); };
            panel.Children.Add(no);
        }
        else
        {
            var ok = new Button { Content = "OK", MinWidth = 72 };
            ok.Click += (_, _) => { result = true; dialog.Close(); };
            panel.Children.Add(ok);
        }

        dialog.Content = root;
        LocalizationService.Apply(dialog);
        if (owner is null)
        {
            dialog.Show();
            return false;
        }

        await dialog.ShowDialog(owner);
        return result;
    }
}
