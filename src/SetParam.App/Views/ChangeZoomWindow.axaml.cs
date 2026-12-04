using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace SetParam.App.Views;

/// <summary>
/// 旧版 changeZoomX 的 .changeZoomWindow（proc-setParam.tcl:4323-4349）。
/// 没有 OK/Apply/Cancel：Change 与 &lt;Return&gt; 先钳制 v(zoomRate) 到 100..10000，再 zoomX 并以 x=0 为锚点，随后关窗。
/// Escape 只 destroy（不钳制、不写回），但旧版 entry 用 -textvar，输入过程已实时改写 v(zoomRate)。
/// </summary>
public partial class ChangeZoomWindow : Window
{
    private const double MinZoomRate = 100;
    private const double MaxZoomRate = 10000;
    private const double DefaultZoomRate = 100;

    private string _lastValidText = "100";
    private bool _loading = true;

    public ChangeZoomWindow()
        : this(DefaultZoomRate)
    {
    }

    public ChangeZoomWindow(double zoomRate)
    {
        InitializeComponent();
        SetParam.App.Localization.LocalizationService.Apply(this);

        SetRateText(FormatRate(double.IsFinite(zoomRate) ? zoomRate : DefaultZoomRate));
        ZoomRate = double.Parse(_lastValidText, NumberStyles.Float, CultureInfo.InvariantCulture);

        RateEntry.TextChanged += OnRateTextChanged;
        _loading = false;
    }

    /// <summary>当前缩放率（v(zoomRate)，%）：打开时为 100，返回 true 时已钳制到 100..10000。</summary>
    public double ZoomRate { get; private set; } = DefaultZoomRate;

    // SRC:4331 entry -validate key -vcmd {isDouble %P}：空串也不通过，无法清空输入框。
    private void OnRateTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        var text = RateEntry.Text ?? string.Empty;
        if (!IsDoubleText(text))
        {
            RevertToLastValid();
            return;
        }

        _lastValidText = text;
        ZoomRate = double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    private void RevertToLastValid()
    {
        if ((RateEntry.Text ?? string.Empty) == _lastValidText)
        {
            return;
        }

        _loading = true;
        try
        {
            RateEntry.Text = _lastValidText;
            RateEntry.CaretIndex = _lastValidText.Length;
        }
        finally
        {
            _loading = false;
        }
    }

    private void OnChange(object? sender, RoutedEventArgs e)
    {
        // SRC:4334-4335 / SRC:4340-4341：提交时才钳制。
        var rate = ZoomRate;
        if (rate < MinZoomRate)
        {
            rate = MinZoomRate;
        }
        else if (rate > MaxZoomRate)
        {
            rate = MaxZoomRate;
        }

        ZoomRate = rate;
        SetRateText(FormatRate(rate));

        // SRC:4336-4337 zoomX $v(zoomRate) 0 ; destroy $changeZoomWindow
        Close(true);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        // SRC:4339-4344 <Return>：与 Change 按钮逐字相同的四步。
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            OnChange(this, new RoutedEventArgs());
            return;
        }

        // SRC:4329 <Escape>：只 destroy，不钳制、不写回。
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close(false);
            return;
        }

        base.OnKeyDown(e);
    }

    private void SetRateText(string text)
    {
        _loading = true;
        try
        {
            RateEntry.Text = text;
            RateEntry.CaretIndex = text.Length;
            _lastValidText = text;
        }
        finally
        {
            _loading = false;
        }
    }

    private static bool IsDoubleText(string? text)
    {
        // isDouble（SRC:5701-5707）= string is double 且不含空格；空串不通过。
        if (string.IsNullOrEmpty(text) || text.Trim().Length != text.Length)
        {
            return false;
        }

        // "NaN" / "Infinity" / 溢出的 "1e999" 都能被 TryParse 接受，但不是可用数值。
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            && double.IsFinite(value);
    }

    private static string FormatRate(double value)
        => value.ToString("0.##########", CultureInfo.InvariantCulture);
}

// INTEGRATION: 构造函数签名
//   ChangeZoomWindow()
//   ChangeZoomWindow(double zoomRate)
// 需要主窗口提供的数据: v(zoomRate)（GV:52 初值 100；再次打开时显示的是当前 wavepps 对应的等效百分比）。
// 返回 true = Change 或 Return：ZoomRate 已钳制到 100..10000，调用方执行 zoomX(ZoomRate, 0)（x=0 为缩放锚点）。
// 返回 false = Escape / 窗口关闭：按旧版 textvar 语义，ZoomRate 保留输入框里最后合法的值（未钳制），
// 调用方可选择写回 v(zoomRate) 以复刻“取消不回滚”的源码行为。
