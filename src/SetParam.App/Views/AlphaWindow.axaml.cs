using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;

namespace SetParam.App.Views;

/// <summary>
/// 旧版 setAlphaWindow 的 .alphaWindow（proc-setParam.tcl:10409-10428）。
/// 只有 1 个水平 scale（0.1..1，步进 0.01，显示数值）；没有按钮，拖动即通过 _changeAlpha 实时改透明度。
/// Escape / 关闭只销毁窗口，透明度不回滚。
/// </summary>
public partial class AlphaWindow : Window
{
    private const double MinAlpha = 0.1;
    private const double MaxAlpha = 1.0;
    private const double DefaultAlpha = 1.0;

    private readonly double _initialAlpha;
    private bool _closingWithResult;
    private bool _loading;

    public AlphaWindow()
        : this(DefaultAlpha)
    {
    }

    public AlphaWindow(double alpha)
    {
        InitializeComponent();
        SetParam.App.Localization.LocalizationService.Apply(this);

        _initialAlpha = Normalize(alpha);

        _loading = true;
        try
        {
            AlphaSlider.Value = _initialAlpha;
        }
        finally
        {
            _loading = false;
        }

        UpdateValueText();
        AlphaSlider.ValueChanged += (_, _) =>
        {
            if (_loading)
            {
                return;
            }

            UpdateValueText();
            AlphaChanged?.Invoke(Alpha);
        };

        // SRC:10417-10420：显式计算位置（不是居中 API）。
        Opened += (_, _) => PositionLikeTk();
    }

    /// <summary>当前透明度（v(alpha)，0.1..1；1=完全不透明）。</summary>
    public double Alpha => Math.Clamp(AlphaSlider.Value, MinAlpha, MaxAlpha);

    /// <summary>scale -command _changeAlpha 的等价物：调用方应同时把主窗与参数表窗设为该透明度。</summary>
    public event Action<double>? AlphaChanged;

    private void UpdateValueText()
        => AlphaValueText.Text = Alpha.ToString("0.##", CultureInfo.InvariantCulture);

    private static double Normalize(double alpha)
    {
        if (!double.IsFinite(alpha))
        {
            return DefaultAlpha;
        }

        // Tk scale 会把超出 0.1..1 的变量值钳到区间内显示。
        return Math.Clamp(alpha, MinAlpha, MaxAlpha);
    }

    private void PositionLikeTk()
    {
        if (Owner is not { } owner)
        {
            return;
        }

        // [wm geometry .] -> "WxH+X+Y"；Tk 公式：x=(宽+左)/2, y=(高+上)/2。
        var width = owner.ClientSize.Width > 0 ? owner.ClientSize.Width : owner.Bounds.Width;
        var height = owner.ClientSize.Height > 0 ? owner.ClientSize.Height : owner.Bounds.Height;

        if (owner is not Window window)
        {
            return;
        }

        var x = ((int)width + window.Position.X) / 2;
        var y = ((int)height + window.Position.Y) / 2;
        Position = new PixelPoint(x, y);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        // SRC:10416 bind $alphaWindow <Escape> "destroy $alphaWindow"：透明度不回滚。
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CloseWithChangedResult();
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

        _closingWithResult = true;
        e.Cancel = true;
        var changed = Math.Abs(Alpha - _initialAlpha) > 1e-9;
        Dispatcher.UIThread.Post(() => Close(changed));
        base.OnClosing(e);
    }

    private void CloseWithChangedResult()
    {
        _closingWithResult = true;
        Close(Math.Abs(Alpha - _initialAlpha) > 1e-9);
    }
}

// INTEGRATION: 构造函数签名
//   AlphaWindow()
//   AlphaWindow(double alpha)
// 需要主窗口提供的数据: v(alpha)（GV:51 初值 1；1=完全不透明，0=完全透明）。
// AlphaChanged 事件 = 旧版 _changeAlpha(val)，调用方应执行等价操作:
//   owner.Opacity = value; parameterTableWindow.Opacity = value;
//   （旧版同时对主窗 "." 与参数表窗 ".entpwindow" 调用 wm attributes -alpha，未判存在性）
// 关闭/Escape 透明度不回滚；返回 true = 与进入时不同（可据此保存 v(alpha)），false = 未变。
// 位置：Opened 时把窗口放到 (ownerWidth + ownerX)/2, (ownerHeight + ownerY)/2（复刻 Tk 公式，覆盖 CenterOwner）。
// 外观：Topmost=True（-topmost 1）、ShowInTaskbar=False（-toolwindow 1）；scale 范围 0.1..1。
