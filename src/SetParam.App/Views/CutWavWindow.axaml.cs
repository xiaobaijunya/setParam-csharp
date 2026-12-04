using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace SetParam.App.Views;

/// <summary>
/// 旧版 cutWav 的 .cutWindow（proc-setParam.tcl:2136-2176）。
/// 窗口无内边距；Go / Cancel 都关窗（Go 在旧版里先销毁窗口再执行 doCutWav）。
/// </summary>
public partial class CutWavWindow : Window
{
    private const string DefaultNumberText = "0";

    private string _lastValidL = DefaultNumberText;
    private string _lastValidR = DefaultNumberText;

    private string _snapshotL = DefaultNumberText;
    private string _snapshotR = DefaultNumberText;
    private bool _snapshotAdjustSE = true;

    private bool _resultAssigned;

    public CutWavWindow()
        : this(DefaultNumberText, DefaultNumberText, true)
    {
    }

    public CutWavWindow(string? l, string? r, bool adjustSE)
    {
        InitializeComponent();
        SetParam.App.Localization.LocalizationService.Apply(this);

        var left = IsDoubleText(l) ? l! : DefaultNumberText;
        var right = IsDoubleText(r) ? r! : DefaultNumberText;

        ApplyState(left, right, adjustSE);

        _snapshotL = left;
        _snapshotR = right;
        _snapshotAdjustSE = adjustSE;
    }

    /// <summary>头部裁剪秒数原始文本（ctWav(L)）。</summary>
    public string L => LEntry.Text ?? DefaultNumberText;

    /// <summary>尾部裁剪秒数原始文本（ctWav(R)）。</summary>
    public string R => REntry.Text ?? DefaultNumberText;

    /// <summary>裁剪后是否修正 S/E 参数（ctWav(adjSE)），默认 true。</summary>
    public bool AdjustSE => AdjSeCheck.IsChecked == true;

    // Tk: -validate all -validatecommand {isDouble %P}
    private void OnHeadCutoffChanged(object? sender, TextChangedEventArgs e) => RevertIfInvalid(LEntry, ref _lastValidL);

    private void OnTailCutoffChanged(object? sender, TextChangedEventArgs e) => RevertIfInvalid(REntry, ref _lastValidR);

    private static void RevertIfInvalid(TextBox box, ref string lastValid)
    {
        var text = box.Text ?? string.Empty;
        if (IsDoubleText(text))
        {
            lastValid = text;
            return;
        }

        // 已经回退到合法值时不再重设，避免 TextChanged 递归；也绝不把空串/0 静默留作结果。
        if (text == lastValid || lastValid.Length == 0)
        {
            return;
        }

        box.Text = lastValid;
        box.CaretIndex = lastValid.Length;
    }

    private void OnGo(object? sender, RoutedEventArgs e)
    {
        _resultAssigned = true;
        Close(true);
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => CancelAndClose();

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CancelAndClose();
            return;
        }

        base.OnKeyDown(e);
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (!_resultAssigned)
        {
            ApplyState(_snapshotL, _snapshotR, _snapshotAdjustSE);
        }

        base.OnClosing(e);
    }

    private void CancelAndClose()
    {
        ApplyState(_snapshotL, _snapshotR, _snapshotAdjustSE);
        _resultAssigned = true;
        Close(false);
    }

    private void ApplyState(string l, string r, bool adjustSE)
    {
        LEntry.Text = l;
        REntry.Text = r;
        AdjSeCheck.IsChecked = adjustSE;

        _lastValidL = l;
        _lastValidR = r;
    }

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
//   CutWavWindow()
//   CutWavWindow(string? l, string? r, bool adjustSE)
// 需要主窗口提供的数据: ctWav(L)="0"、ctWav(R)="0"、ctWav(adjSE)=1（globalVar.tcl:284-289；不重置，重开沿用上次输入）。
// 返回 true 表示点了 Go，读取 L / R / AdjustSE 交给 doCutWav；负数校验、确认框、进度窗、清 undo 等由调用方实现。
