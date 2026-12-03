using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace SetParam.App.Views;

/// <summary>zeroCross 的执行范围（对应 doZeroCross 的 mode 参数 all / sel）。</summary>
public enum ZeroCrossScope
{
    None = 0,
    AllWavFiles = 1,
    SelectedRegion = 2,
}

/// <summary>
/// 旧版 zeroCross 的 .zerocross（proc-setParam.tcl:2267-2343）。
/// 5 个 checkbutton 都没有文字，label 紧随其后；默认全部勾选。
/// 旧版「Apply selected region」执行后不关窗（destroy 被注释），本重写按 ShowDialog&lt;bool&gt; 约定统一关窗。
/// </summary>
public partial class ZeroCrossWindow : Window
{
    private bool _snapshotLeftBlank = true;
    private bool _snapshotConsonant = true;
    private bool _snapshotRightBlank = true;
    private bool _snapshotPreUtterance = true;
    private bool _snapshotOverlap = true;

    private bool _resultAssigned;

    public ZeroCrossWindow()
        : this(true, true, true, true, true)
    {
    }

    public ZeroCrossWindow(
        bool correctLeftBlank,
        bool correctConsonant,
        bool correctRightBlank,
        bool correctPreUtterance,
        bool correctOverlap)
    {
        InitializeComponent();
        SetParam.App.Localization.LocalizationService.Apply(this);

        ApplyState(correctLeftBlank, correctConsonant, correctRightBlank, correctPreUtterance, correctOverlap);

        _snapshotLeftBlank = correctLeftBlank;
        _snapshotConsonant = correctConsonant;
        _snapshotRightBlank = correctRightBlank;
        _snapshotPreUtterance = correctPreUtterance;
        _snapshotOverlap = correctOverlap;
    }

    /// <summary>是否校正 Left Blank（pZeroCross(S)），默认 true。</summary>
    public bool CorrectLeftBlank => CheckLeftBlank.IsChecked == true;

    /// <summary>是否校正 Consonant（pZeroCross(C)），默认 true。</summary>
    public bool CorrectConsonant => CheckConsonant.IsChecked == true;

    /// <summary>是否校正 Right Blank（pZeroCross(E)），默认 true。</summary>
    public bool CorrectRightBlank => CheckRightBlank.IsChecked == true;

    /// <summary>是否校正 Pre-Utterance（pZeroCross(P)），默认 true。</summary>
    public bool CorrectPreUtterance => CheckPreUtterance.IsChecked == true;

    /// <summary>是否校正 Overlap（pZeroCross(O)），默认 true。</summary>
    public bool CorrectOverlap => CheckOverlap.IsChecked == true;

    /// <summary>用户点了哪个执行按钮；Cancel / 关闭窗口时为 None。</summary>
    public ZeroCrossScope Scope { get; private set; } = ZeroCrossScope.None;

    private void OnApplyAll(object? sender, RoutedEventArgs e)
    {
        Scope = ZeroCrossScope.AllWavFiles;
        _resultAssigned = true;
        Close(true);
    }

    private void OnApplySelected(object? sender, RoutedEventArgs e)
    {
        Scope = ZeroCrossScope.SelectedRegion;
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
            ApplyState(
                _snapshotLeftBlank,
                _snapshotConsonant,
                _snapshotRightBlank,
                _snapshotPreUtterance,
                _snapshotOverlap);
        }

        base.OnClosing(e);
    }

    private void CancelAndClose()
    {
        ApplyState(
            _snapshotLeftBlank,
            _snapshotConsonant,
            _snapshotRightBlank,
            _snapshotPreUtterance,
            _snapshotOverlap);
        Scope = ZeroCrossScope.None;
        _resultAssigned = true;
        Close(false);
    }

    private void ApplyState(
        bool correctLeftBlank,
        bool correctConsonant,
        bool correctRightBlank,
        bool correctPreUtterance,
        bool correctOverlap)
    {
        CheckLeftBlank.IsChecked = correctLeftBlank;
        CheckConsonant.IsChecked = correctConsonant;
        CheckRightBlank.IsChecked = correctRightBlank;
        CheckPreUtterance.IsChecked = correctPreUtterance;
        CheckOverlap.IsChecked = correctOverlap;
    }
}

// INTEGRATION: 构造函数签名
//   ZeroCrossWindow()
//   ZeroCrossWindow(bool correctLeftBlank, bool correctConsonant, bool correctRightBlank, bool correctPreUtterance, bool correctOverlap)
// 需要主窗口提供的数据: pZeroCross(S/C/E/P/O)=1（globalVar.tcl:346-352）。
// 返回 true 时读取 Scope + CorrectLeftBlank/CorrectConsonant/CorrectRightBlank/CorrectPreUtterance/CorrectOverlap，
// 交给 doZeroCross(all/sel)；全不勾时旧版静默 return，这里由调用方判断。
// 备注：旧版「Apply selected region」执行完不关窗（A:2337 的 destroy 被注释），本窗口按 ShowDialog 约定关闭。
