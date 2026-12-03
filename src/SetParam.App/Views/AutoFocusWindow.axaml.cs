using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace SetParam.App.Views;

/// <summary>
/// 旧版 autoFocusSettings 的 .afwindow（proc-setParam.tcl:2348-2370）。
/// 没有任何按钮：点击 radio 即生效（旧版直接写 v(autoFocus)），只能用 Escape / 关闭按钮关窗。
/// 因此本窗口关闭时返回「选中值是否与进入时不同」，供调用方决定是否落盘。
/// </summary>
public partial class AutoFocusWindow : Window
{
    private const string DefaultValue = "P";

    private string _initialValue = DefaultValue;
    private bool _closingWithResult;

    public AutoFocusWindow()
        : this(DefaultValue)
    {
    }

    public AutoFocusWindow(string? autoFocus)
    {
        InitializeComponent();
        SetParam.App.Localization.LocalizationService.Apply(this);

        _initialValue = Normalize(autoFocus);
        ApplyState(_initialValue);
    }

    /// <summary>选中的目标参数种类：S / O / P / C / E / none（v(autoFocus)，默认 "P"）。</summary>
    public string AutoFocus
    {
        get
        {
            if (RadioLeftBlank.IsChecked == true)
            {
                return "S";
            }

            if (RadioOverlap.IsChecked == true)
            {
                return "O";
            }

            if (RadioPreUtterance.IsChecked == true)
            {
                return "P";
            }

            if (RadioConsonant.IsChecked == true)
            {
                return "C";
            }

            if (RadioRightBlank.IsChecked == true)
            {
                return "E";
            }

            return RadioNone.IsChecked == true ? "none" : _initialValue;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            _closingWithResult = true;
            Close(AutoFocus != _initialValue);
            return;
        }

        base.OnKeyDown(e);
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        // 应用退出 / 宿主窗口关闭时不要拦截，否则会挡住关闭流程。
        if (_closingWithResult ||
            e.CloseReason is WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown or WindowCloseReason.OwnerWindowClosing)
        {
            base.OnClosing(e);
            return;
        }

        // 关闭按钮：Tk 直接 destroy，不回滚。先取消这次关闭，再用明确的结果关闭。
        _closingWithResult = true;
        e.Cancel = true;
        var changed = AutoFocus != _initialValue;
        Dispatcher.UIThread.Post(() => Close(changed));
        base.OnClosing(e);
    }

    private void ApplyState(string value)
    {
        RadioLeftBlank.IsChecked = value == "S";
        RadioOverlap.IsChecked = value == "O";
        RadioPreUtterance.IsChecked = value == "P";
        RadioConsonant.IsChecked = value == "C";
        RadioRightBlank.IsChecked = value == "E";
        RadioNone.IsChecked = value == "none";
    }

    private static string Normalize(string? value)
    {
        return value is "S" or "O" or "P" or "C" or "E" or "none" ? value! : DefaultValue;
    }
}

// INTEGRATION: 构造函数签名
//   AutoFocusWindow()
//   AutoFocusWindow(string? autoFocus)
// 需要主窗口提供的数据: v(autoFocus)="P"（globalVar.tcl:74；取值 S/C/E/P/O/none）。
// 无按钮；关闭时返回 bool：true = 选中值与进入时不同（调用方应写回 v(autoFocus)），false = 未变。
// 无论返回值如何，都应在关闭后读取 AutoFocus 作为当前选择（旧版选中即生效，Escape 也不回滚）。
