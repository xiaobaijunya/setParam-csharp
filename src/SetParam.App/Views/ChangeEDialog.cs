using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using SetParam.App.Localization;

namespace SetParam.App.Views;

/// <summary>
/// 旧版 <c>changeE</c> 的三选一确认框：切换右空白的正/负记法时，
/// 询问已有反号值要怎么处理。返回 0 = 只改写法（保持绝对位置），
/// 1 = 只变符号（位置跟着变），2 = 不转换。
/// </summary>
public sealed class ChangeEDialog : Window
{
    private ChangeEDialog(bool positive)
    {
        Title = "Adjust Existing Right Blank";
        SizeToContent = SizeToContent.WidthAndHeight;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.FromRgb(0xF0, 0xF0, 0xF0));
        FontFamily = new FontFamily("Tahoma");
        FontSize = 12;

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
            Text = "?",
            FontFamily = new FontFamily("Arial"),
            FontSize = 32,
            FontWeight = FontWeight.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(0x00, 0x00, 0xC0)),
            Margin = new Thickness(0, 0, 16, 0),
            VerticalAlignment = VerticalAlignment.Top,
        };
        root.Children.Add(icon);

        var message = positive
            ? "Minus value is exist in right blank. Do you want to change this?"
            : "There is plus value in the right blank fields. Do you want to change?";
        var text = new TextBlock
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 560,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(text, 1);
        root.Children.Add(text);

        var choices = new StackPanel
        {
            Orientation = Orientation.Vertical,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Spacing = 8,
            Margin = new Thickness(0, 16, 0, 0),
        };
        Grid.SetRow(choices, 1);
        Grid.SetColumn(choices, 0);
        Grid.SetColumnSpan(choices, 2);
        root.Children.Add(choices);

        AddChoice(choices, 0, positive
            ? "Converting to time from the end of the file. (Not shift the current position. Change the value)"
            : "Converting to time from the left blank. (Not shift the current position. Change the value)");
        AddChoice(choices, 1, positive
            ? "Giving the '+' sign. (Shift the current position)"
            : "Giving the '-' sign. (Shift the current position)");
        AddChoice(choices, 2, "Not Change");

        Content = root;
        LocalizationService.Apply(this);
    }

    /// <summary>0 = 改写法保持位置，1 = 只变符号，2 = 不转换。</summary>
    public int Result { get; private set; } = 2;

    public static async Task<int> ShowAsync(Window owner, bool positive)
    {
        var dialog = new ChangeEDialog(positive);
        await dialog.ShowDialog(owner);
        return dialog.Result;
    }

    private void AddChoice(Panel panel, int result, string text)
    {
        var button = new Button
        {
            Content = text,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(10, 6, 10, 6),
        };
        button.Click += (_, _) =>
        {
            Result = result;
            Close();
        };
        panel.Children.Add(button);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        // Escape / 关闭窗口都按 “Not Change” 处理，避免误改数据。
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Result = 2;
            Close();
            return;
        }

        base.OnKeyDown(e);
    }
}
