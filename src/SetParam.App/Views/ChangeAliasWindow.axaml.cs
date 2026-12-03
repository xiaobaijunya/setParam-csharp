using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace SetParam.App.Views;

/// <summary>changeAlias 的执行范围（对应 doTransAlias 的 mode 参数 col / sel）。</summary>
public enum ChangeAliasScope
{
    None = 0,
    AllWavFiles = 1,
    SelectedWavFiles = 2,
}

/// <summary>
/// 旧版 changeAlias 的 .traWindow（proc-setParam.tcl:1848-1931）。
/// 三个按钮都关窗：Run for All Wav Files / Run for Selected Wav Files / Cancel。
/// </summary>
public partial class ChangeAliasWindow : Window
{
    private const string DefaultNumberText = "0";

    private string _lastValidDelPre = DefaultNumberText;
    private string _lastValidDelPost = DefaultNumberText;
    private string _lastValidAliasMax = DefaultNumberText;

    private string _snapshotTransRule = string.Empty;
    private string _snapshotDelPre = DefaultNumberText;
    private string _snapshotDelPost = DefaultNumberText;
    private string _snapshotAliasMax = DefaultNumberText;

    private bool _resultAssigned;

    public ChangeAliasWindow()
        : this(string.Empty, DefaultNumberText, DefaultNumberText, DefaultNumberText)
    {
    }

    public ChangeAliasWindow(string? transRule, string? delPreNum, string? delPostNum, string? aliasMax)
    {
        InitializeComponent();
        SetParam.App.Localization.LocalizationService.Apply(this);

        var rule = transRule ?? string.Empty;
        var pre = IsDoubleText(delPreNum) ? delPreNum! : DefaultNumberText;
        var post = IsDoubleText(delPostNum) ? delPostNum! : DefaultNumberText;
        var max = IsDoubleText(aliasMax) ? aliasMax! : DefaultNumberText;

        ApplyState(rule, pre, post, max);

        _snapshotTransRule = rule;
        _snapshotDelPre = pre;
        _snapshotDelPost = post;
        _snapshotAliasMax = max;

        // proc-setParam.tcl:1930 的 focus $f.e0。
        Opened += (_, _) => TransRuleEntry.Focus();
    }

    /// <summary>重命名规则（chAlias(transRule)），无验证，可为空。</summary>
    public string TransRule => TransRuleEntry.Text ?? string.Empty;

    /// <summary>从头删除的字符数原始文本（chAlias(delPreNum)）。</summary>
    public string DelPreNum => DelPreEntry.Text ?? DefaultNumberText;

    /// <summary>从尾删除的字符数原始文本（chAlias(delPostNum)）。</summary>
    public string DelPostNum => DelPostEntry.Text ?? DefaultNumberText;

    /// <summary>%r 上限原始文本（chAlias(aliasMax)），0=无限。</summary>
    public string AliasMax => AliasMaxEntry.Text ?? DefaultNumberText;

    /// <summary>用户点了哪个执行按钮；Cancel / 关闭窗口时为 None。</summary>
    public ChangeAliasScope Scope { get; private set; } = ChangeAliasScope.None;

    // Tk: -validate all -validatecommand {isDouble %P}
    private void OnDelPreChanged(object? sender, TextChangedEventArgs e) => RevertIfInvalid(DelPreEntry, ref _lastValidDelPre);

    private void OnDelPostChanged(object? sender, TextChangedEventArgs e) => RevertIfInvalid(DelPostEntry, ref _lastValidDelPost);

    private void OnAliasMaxChanged(object? sender, TextChangedEventArgs e) => RevertIfInvalid(AliasMaxEntry, ref _lastValidAliasMax);

    private static void RevertIfInvalid(TextBox box, ref string lastValid)
    {
        var text = box.Text ?? string.Empty;
        if (IsDoubleText(text))
        {
            lastValid = text;
            return;
        }

        box.Text = lastValid;
        box.CaretIndex = lastValid.Length;
    }

    private void OnRunAll(object? sender, RoutedEventArgs e)
    {
        Scope = ChangeAliasScope.AllWavFiles;
        _resultAssigned = true;
        Close(true);
    }

    private void OnRunSelected(object? sender, RoutedEventArgs e)
    {
        Scope = ChangeAliasScope.SelectedWavFiles;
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
            ApplyState(_snapshotTransRule, _snapshotDelPre, _snapshotDelPost, _snapshotAliasMax);
        }

        base.OnClosing(e);
    }

    private void CancelAndClose()
    {
        ApplyState(_snapshotTransRule, _snapshotDelPre, _snapshotDelPost, _snapshotAliasMax);
        Scope = ChangeAliasScope.None;
        _resultAssigned = true;
        Close(false);
    }

    private void ApplyState(string transRule, string delPreNum, string delPostNum, string aliasMax)
    {
        TransRuleEntry.Text = transRule;
        DelPreEntry.Text = delPreNum;
        DelPostEntry.Text = delPostNum;
        AliasMaxEntry.Text = aliasMax;

        _lastValidDelPre = delPreNum;
        _lastValidDelPost = delPostNum;
        _lastValidAliasMax = aliasMax;
    }

    private static bool IsDoubleText(string? text)
    {
        if (string.IsNullOrEmpty(text) || text.Trim().Length != text.Length)
        {
            return false;
        }

        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out _);
    }
}

// INTEGRATION: 构造函数签名
//   ChangeAliasWindow()
//   ChangeAliasWindow(string? transRule, string? delPreNum, string? delPostNum, string? aliasMax)
// 需要主窗口提供的数据: chAlias(transRule)=""、chAlias(delPreNum)="0"、chAlias(delPostNum)="0"、chAlias(aliasMax)="0"
// （globalVar.tcl:276-282；源码不重置这些值，重开窗口沿用上次输入，所以调用方应长期保存它们）。
// 返回 true 时读取 Scope + TransRule / DelPreNum / DelPostNum / AliasMax 调 doTransAlias(mode: All→"col", Selected→"sel")；
// 三个按钮在旧版里都直接销毁窗口，本窗口对应返回 true/true/false。
