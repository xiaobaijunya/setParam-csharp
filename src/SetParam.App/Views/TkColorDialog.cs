using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SetParam.App.Localization;

namespace SetParam.App.Views;

/// <summary>
/// 旧版 Tk <c>tk_chooseColor</c> 的最小替代：标准色块 + 十六进制输入 + 预览。
/// 返回 "#RRGGBB" 或 null（取消）。
/// </summary>
public static class TkColorDialog
{
    private static readonly string[] Palette =
    [
        "#000000", "#FFFFFF", "#FF0000", "#00FF00", "#0000FF", "#FFFF00", "#00FFFF", "#FF00FF",
        "#808080", "#C0C0C0", "#800000", "#808000", "#000080", "#800080", "#008080", "#00FF80",
        "#FF8000", "#804000", "#FF0080", "#400080", "#0080FF", "#80FF00", "#FFC0C0", "#C0FFC0",
    ];

    public static async Task<string?> ShowAsync(Window owner, string current)
    {
        var window = new Window
        {
            Title = "Colour Setting",
            Width = 360,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Background = new SolidColorBrush(Color.FromRgb(0xF0, 0xF0, 0xF0)),
            FontFamily = new FontFamily("Tahoma"),
            FontSize = 12,
        };

        var result = current;
        var root = new StackPanel { Margin = new Thickness(8), Spacing = 6 };
        var swatches = new WrapPanel { Orientation = Orientation.Horizontal };
        var preview = new Border
        {
            Width = 48,
            Height = 22,
            BorderBrush = Brushes.Black,
            BorderThickness = new Thickness(1),
            Background = ParseBrush(current),
        };
        var hex = new TextBox { Text = current, Width = 120 };

        foreach (var value in Palette)
        {
            var button = new Button
            {
                Width = 32,
                Height = 24,
                Padding = new Thickness(0),
                Margin = new Thickness(1),
                Background = ParseBrush(value),
                BorderBrush = Brushes.Black,
                BorderThickness = new Thickness(1),
            };
            var captured = value;
            button.Click += (_, _) =>
            {
                result = captured;
                hex.Text = captured;
                preview.Background = ParseBrush(captured);
            };
            swatches.Children.Add(button);
        }

        root.Children.Add(swatches);

        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        line.Children.Add(new TextBlock { Text = "Colour:", VerticalAlignment = VerticalAlignment.Center });
        line.Children.Add(hex);
        line.Children.Add(preview);
        root.Children.Add(line);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 8,
            Margin = new Thickness(0, 6, 0, 0),
        };
        var ok = new Button { Content = "OK", Width = 72 };
        var cancel = new Button { Content = "Cancel", Width = 72 };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);
        root.Children.Add(buttons);

        var accepted = false;
        ok.Click += (_, _) =>
        {
            var text = hex.Text?.Trim() ?? string.Empty;
            if (Color.TryParse(text, out var color))
            {
                result = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
                accepted = true;
                window.Close();
            }
        };
        cancel.Click += (_, _) => window.Close();

        window.Content = root;
        LocalizationService.Apply(window);
        await window.ShowDialog(owner);
        return accepted ? result : null;
    }

    private static IBrush ParseBrush(string value)
        => Color.TryParse(value, out var color) ? new SolidColorBrush(color) : Brushes.Gray;
}
