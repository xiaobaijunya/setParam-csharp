using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace SetParam.App.Views;

/// <summary>
/// 旧版 changeCell 的 .chaWindow（proc-setParam.tcl:1714-1786）。
/// 窗口本身非模态、无 OK/Apply/Cancel 三段式：Go 执行、Cancel 取消；本重写统一按 ShowDialog&lt;bool&gt; 呈现。
/// </summary>
public partial class ChangeCellWindow : Window
{
    private const int DefaultMode = 1;
    private const int DefaultRestrictMode = 1;
    private const string DefaultNumberText = "0";

    private string _lastValidCcVal = DefaultNumberText;
    private string _lastValidRVal = DefaultNumberText;

    private int _snapshotMode = DefaultMode;
    private string _snapshotCcVal = DefaultNumberText;
    private int _snapshotRestrictMode = DefaultRestrictMode;
    private string _snapshotRVal = DefaultNumberText;

    private bool _resultAssigned;

    public ChangeCellWindow()
        : this(DefaultMode, DefaultNumberText, DefaultRestrictMode, DefaultNumberText)
    {
    }

    public ChangeCellWindow(int ccMode, string? ccVal, int restrictMode, string? rVal)
    {
        InitializeComponent();
        SetParam.App.Localization.LocalizationService.Apply(this);

        var mode = NormalizeMode(ccMode);
        var restrict = NormalizeRestrictMode(restrictMode);
        var value = IsAcceptableValue(ccVal) ? ccVal! : DefaultNumberText;
        var restrictValue = IsAcceptableValue(rVal) ? rVal! : DefaultNumberText;

        ApplyState(mode, value, restrict, restrictValue);

        _snapshotMode = mode;
        _snapshotCcVal = value;
        _snapshotRestrictMode = restrict;
        _snapshotRVal = restrictValue;

        // proc-setParam.tcl:1742 的 focus $f1.e：初始焦点给 Value 输入框。
        Opened += (_, _) => CcValEntry.Focus();
    }

    /// <summary>变更模式：1=Addition / -1=Subtraction / 0=Set to / 2=Convert to Integer（chCell(ccMode)）。</summary>
    public int CcMode => AdditionRadio.IsChecked == true
        ? 1
        : SubtractionRadio.IsChecked == true
            ? -1
            : SetToRadio.IsChecked == true
                ? 0
                : ConvertToIntegerRadio.IsChecked == true ? 2 : DefaultMode;

    /// <summary>「Value: 」输入框的原始文本（chCell(ccVal)），"-" 的归一化由调用方处理。</summary>
    public string CcVal => CcValEntry.Text ?? DefaultNumberText;

    /// <summary>范围限制模式：1=Unrestricted / 2=equal / 3=Greater than or Equal / 4=Less than of Equal（chCell(restrictMode)）。</summary>
    public int RestrictMode => RestrictUnrestrictedRadio.IsChecked == true
        ? 1
        : RestrictEqualRadio.IsChecked == true
            ? 2
            : RestrictGreaterEqualRadio.IsChecked == true
                ? 3
                : RestrictLessEqualRadio.IsChecked == true ? 4 : DefaultRestrictMode;

    /// <summary>「Restiction Value: 」输入框的原始文本（chCell(rVal)）。</summary>
    public string RVal => RValEntry.Text ?? DefaultNumberText;

    // Tk: -validate all -validatecommand { if {[isDouble %P] || [regexp {^-$} %P]} ... }
    private void OnCcValChanged(object? sender, TextChangedEventArgs e) => RevertIfInvalid(CcValEntry, ref _lastValidCcVal);

    private void OnRValChanged(object? sender, TextChangedEventArgs e) => RevertIfInvalid(RValEntry, ref _lastValidRVal);

    private static void RevertIfInvalid(TextBox box, ref string lastValid)
    {
        var text = box.Text ?? string.Empty;
        if (IsAcceptableValue(text))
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
        // 窗口关闭按钮 = Tk 的 destroy：按 Cancel 处理，恢复进入窗口时的值。
        if (!_resultAssigned)
        {
            ApplyState(_snapshotMode, _snapshotCcVal, _snapshotRestrictMode, _snapshotRVal);
        }

        base.OnClosing(e);
    }

    private void CancelAndClose()
    {
        ApplyState(_snapshotMode, _snapshotCcVal, _snapshotRestrictMode, _snapshotRVal);
        _resultAssigned = true;
        Close(false);
    }

    private void ApplyState(int ccMode, string ccVal, int restrictMode, string rVal)
    {
        AdditionRadio.IsChecked = ccMode == 1;
        SubtractionRadio.IsChecked = ccMode == -1;
        SetToRadio.IsChecked = ccMode == 0;
        ConvertToIntegerRadio.IsChecked = ccMode == 2;

        RestrictUnrestrictedRadio.IsChecked = restrictMode == 1;
        RestrictEqualRadio.IsChecked = restrictMode == 2;
        RestrictGreaterEqualRadio.IsChecked = restrictMode == 3;
        RestrictLessEqualRadio.IsChecked = restrictMode == 4;

        CcValEntry.Text = ccVal;
        RValEntry.Text = rVal;
        _lastValidCcVal = ccVal;
        _lastValidRVal = rVal;
    }

    private static int NormalizeMode(int ccMode) => ccMode is 1 or -1 or 0 or 2 ? ccMode : DefaultMode;

    private static int NormalizeRestrictMode(int restrictMode) => restrictMode is >= 1 and <= 4 ? restrictMode : DefaultRestrictMode;

    private static bool IsAcceptableValue(string? text) => text is not null && (text == "-" || IsDoubleText(text));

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
//   ChangeCellWindow()
//   ChangeCellWindow(int ccMode, string? ccVal, int restrictMode, string? rVal)
// 需要主窗口提供的数据: chCell(ccMode)=1、chCell(ccVal)="0"、chCell(restrictMode)=1、chCell(rVal)="0"
// （globalVar.tcl:266-274；源码不重置这些值，重开窗口沿用上次输入，所以调用方应长期保存它们）。
// 返回 true 表示用户点了 Go，此时读取 CcMode / CcVal / RestrictMode / RVal 交给 doChangeCell；
// doChangeCell 的 "-"→0、cut3、getCurSelection、undo 等业务逻辑全部由调用方实现。
