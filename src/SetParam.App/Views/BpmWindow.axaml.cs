using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace SetParam.App.Views;

/// <summary>
/// 旧版 setBPMWindow 的 .bpmWindow（proc-setParam.tcl:2720-2796）。
/// OK / Apply 把 bpmTmp / bpmOffsetTmp 校验后写回 bpm / bpmOffset，并请求重画时间轴；
/// Cancel 只把两个 tmp 恢复到已提交值；Escape / 标题栏 X 只关窗，什么都不恢复。
/// </summary>
public partial class BpmWindow : Window
{
    private readonly Dictionary<TextBox, string> _lastValidText = [];
    private bool _loading;

    /// <summary>v(timeUnit)："Sec." 或 "Bar"，默认 "Sec."；radio 点击即写，Cancel 不还原。</summary>
    public string TimeUnit { get; set; } = "Sec.";

    /// <summary>v(bpm)（已提交值），默认 "120"。</summary>
    public string Bpm { get; set; } = "120";

    /// <summary>v(bpmOffset)（已提交值，秒），默认 "0"。</summary>
    public string BpmOffset { get; set; } = "0";

    /// <summary>v(bpmTmp)：输入框里的值；旧版跨窗口保留，所以调用方应持久化。</summary>
    public string BpmTmp { get; set; } = "120";

    /// <summary>v(bpmOffsetTmp)：输入框里的值；旧版跨窗口保留。</summary>
    public string BpmOffsetTmp { get; set; } = "0";

    /// <summary>OK / Apply 成功后触发（旧版 Redraw scale）；生成期间界面不自己重画主窗口。</summary>
    public event EventHandler? RedrawScaleRequested;

    public BpmWindow()
    {
        InitializeComponent();
        SetParam.App.Localization.LocalizationService.Apply(this);
        WireEvents();
        ApplyPropertiesToUi();
        Opened += (_, _) => ApplyPropertiesToUi();
    }

    public BpmWindow(
        string? timeUnit,
        string? bpm,
        string? bpmOffset,
        string? bpmTmp,
        string? bpmOffsetTmp)
        : this()
    {
        TimeUnit = NormalizeTimeUnit(timeUnit);
        Bpm = NormalizeDouble(bpm, Bpm);
        BpmOffset = NormalizeDouble(bpmOffset, BpmOffset);
        BpmTmp = NormalizeDouble(bpmTmp, Bpm);
        BpmOffsetTmp = NormalizeDouble(bpmOffsetTmp, BpmOffset);
        ApplyPropertiesToUi();
    }

    /// <summary>把当前 public 属性重新灌入界面（属性在构造后修改时可在 ShowDialog 前调用）。</summary>
    public void ApplyPropertiesToUi()
    {
        _loading = true;
        try
        {
            SecondRadio.IsChecked = TimeUnit == "Sec.";
            BarRadio.IsChecked = TimeUnit == "Bar";

            SetEntry(BpmBox, BpmTmp);
            SetEntry(OffsetBox, BpmOffsetTmp);
        }
        finally
        {
            _loading = false;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        // 旧版：bind $bpmWindow <Escape> "destroy $bpmWindow" —— 不回滚 tmp、不还原 timeUnit。
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close(false);
            return;
        }

        base.OnKeyDown(e);
    }

    // ---- 事件 ----
    private void OnOk(object? sender, RoutedEventArgs e)
    {
        Commit();
        Close(true);
    }

    private void OnApply(object? sender, RoutedEventArgs e) => Commit();

    private void OnCancel(object? sender, RoutedEventArgs e)
    {
        RestoreTmp();
        Close(false);
    }

    private void WireEvents()
    {
        SecondRadio.Click += (_, _) => TimeUnit = "Sec.";
        BarRadio.Click += (_, _) => TimeUnit = "Bar";

        AttachDoubleText(BpmBox, text => BpmTmp = text);
        AttachDoubleText(OffsetBox, text => BpmOffsetTmp = text);
    }

    private void Commit()
    {
        var bpmText = BpmBox.Text ?? string.Empty;

        // if {[string is double $v(bpmTmp)] && [string length $v(bpmTmp)] > 0 && $v(bpmTmp) > 0}
        if (IsDoubleText(bpmText) && ParseDouble(bpmText) > 0)
        {
            Bpm = bpmText;
        }
        else
        {
            BpmTmp = Bpm;
            SetText(BpmBox, Bpm);
            bpmText = Bpm;
        }

        BpmTmp = bpmText;

        var offsetText = OffsetBox.Text ?? string.Empty;
        if (offsetText.Length <= 0)
        {
            offsetText = "0";
            SetText(OffsetBox, offsetText);
        }

        if (IsDoubleText(offsetText))
        {
            BpmOffset = offsetText;
        }
        else
        {
            BpmOffsetTmp = BpmOffset;
            SetText(OffsetBox, BpmOffset);
            offsetText = BpmOffset;
        }

        BpmOffsetTmp = offsetText;
        RedrawScaleRequested?.Invoke(this, EventArgs.Empty);
    }

    private void RestoreTmp()
    {
        _loading = true;
        try
        {
            BpmTmp = Bpm;
            BpmOffsetTmp = BpmOffset;
            SetText(BpmBox, Bpm);
            SetText(OffsetBox, BpmOffset);
        }
        finally
        {
            _loading = false;
        }
    }

    private void AttachDoubleText(TextBox box, Action<string> apply)
    {
        box.TextChanged += (_, _) =>
        {
            if (_loading)
            {
                return;
            }

            var text = box.Text ?? string.Empty;
            if (!IsDoubleText(text))
            {
                var last = _lastValidText.TryGetValue(box, out var valid) && valid.Length > 0 ? valid : "0";
                if (text == last)
                {
                    return;
                }

                _loading = true;
                try
                {
                    box.Text = last;
                    box.CaretIndex = last.Length;
                }
                finally
                {
                    _loading = false;
                }

                return;
            }

            _lastValidText[box] = text;
            apply(text);
        };
    }

    private void SetEntry(TextBox box, string value)
    {
        box.Text = value;
        _lastValidText[box] = value;
    }

    private void SetText(TextBox box, string value)
    {
        box.Text = value;
        _lastValidText[box] = value;
    }

    private static string NormalizeTimeUnit(string? value)
        => value == "Bar" ? "Bar" : "Sec.";

    private static string NormalizeDouble(string? value, string fallback)
        => IsDoubleText(value) ? value! : fallback;

    private static double ParseDouble(string text)
        => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0;

    private static bool IsDoubleText(string? text)
    {
        if (string.IsNullOrEmpty(text) || text.Trim().Length != text.Length)
        {
            return false;
        }

        // "NaN" / "Infinity" / 溢出的 "1e999" 都能被 TryParse 接受，但不是可用数值。
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            && double.IsFinite(value);
    }
}

// INTEGRATION: 构造函数签名
//   BpmWindow()
//   BpmWindow(string? timeUnit, string? bpm, string? bpmOffset, string? bpmTmp, string? bpmOffsetTmp)
// 需要主窗口提供的数据（globalVar.tcl:183-187）：
//   v(timeUnit)="Sec."（枚举 "Sec." / "Bar"）、v(bpm)="120"、v(bpmOffset)="0"、
//   v(bpmTmp)="120"、v(bpmOffsetTmp)="0"。
// 注意：旧版打开时不重新同步 tmp（只有 globalVar 初始化一次），所以必须把上次窗口留下的
// BpmTmp / BpmOffsetTmp 原样传回；Escape / 标题栏 X 也会留下未提交的 tmp。
// OK → ShowDialog<bool> 返回 true；Apply → 窗口保持打开，并触发 RedrawScaleRequested（调用方重画时间轴）。
// Cancel → 把 tmp 恢复成 Bpm / BpmOffset（不是窗口打开时的 tmp，旧版只按已提交值回滚），返回 false。
// Cancel 不还原 TimeUnit；Escape / X 不还原 tmp、不还原 TimeUnit、不重画。
