using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;

namespace SetParam.App.Views;

/// <summary>
/// 旧版 setPlayRange 的 .playRangeWindow（proc-setParam.tcl:4574-4612）。
/// 5 个 "Ctrl+F1".."Ctrl+F5" labelframe，各含 Play Start Position / Play End Position 两个 optionMenu。
/// 没有按钮、没有 OK/Cancel：选择即写入 v(setPlayRange,$i,start/end)，Escape / 关闭只销毁窗口。
/// </summary>
public partial class PlayRangeWindow : Window
{
    // tk_optionMenu 的条目 value（纯数字串）；标签来自 t() 文案表。
    private static readonly string[] StartValues = ["0", "1", "2", "3", "4", "5"];
    private static readonly string[] EndValues = ["1", "2", "3", "4", "5", "6"];

    // globalVar.tcl:254-263 的初值首字符（原文是 "0 ファイル先頭" / "1 左ブランク" 等日文串）。
    private static readonly string[] DefaultStarts = ["0", "1", "1", "1", "1"];
    private static readonly string[] DefaultEnds = ["1", "2", "3", "4", "5"];

    private readonly string[] _start = new string[5];
    private readonly string[] _end = new string[5];
    private readonly string[] _initialStart = new string[5];
    private readonly string[] _initialEnd = new string[5];

    private readonly ComboBox[] _startCombos;
    private readonly ComboBox[] _endCombos;

    private bool _loading = true;
    private bool _closingWithResult;

    public PlayRangeWindow()
        : this(null, null)
    {
    }

    public PlayRangeWindow(IReadOnlyList<string?>? starts, IReadOnlyList<string?>? ends)
    {
        InitializeComponent();
        SetParam.App.Localization.LocalizationService.Apply(this);

        _startCombos = [Start1Combo, Start2Combo, Start3Combo, Start4Combo, Start5Combo];
        _endCombos = [End1Combo, End2Combo, End3Combo, End4Combo, End5Combo];

        for (var i = 0; i < 5; i++)
        {
            _start[i] = RawValue(starts, i, DefaultStarts[i]);
            _end[i] = RawValue(ends, i, DefaultEnds[i]);
            _initialStart[i] = _start[i];
            _initialEnd[i] = _end[i];

            // 旧版初值是 "数字 + 空格 + 日文标签"，与 optionMenu 的纯数字 value 不相等；
            // 这里按首字符选中对应条目（消费端 playRange 也只取 string range 0 0），
            // 但在用户真正改选之前保留原始字符串，避免丢失 v(...) 的原文。
            SelectByFirstCharacter(_startCombos[i], _start[i], StartValues);
            SelectByFirstCharacter(_endCombos[i], _end[i], EndValues);
        }

        for (var i = 0; i < 5; i++)
        {
            var index = i;
            _startCombos[i].SelectionChanged += (_, _) => OnStartChanged(index);
            _endCombos[i].SelectionChanged += (_, _) => OnEndChanged(index);
        }

        _loading = false;
    }

    /// <summary>.playRangeWindow.lf1.ss（v(setPlayRange,1,start)，取值 "0".."5"）。</summary>
    public string Start1 => _start[0];

    /// <summary>v(setPlayRange,1,end)，取值 "1".."6"。</summary>
    public string End1 => _end[0];

    /// <summary>v(setPlayRange,2,start)，取值 "0".."5"。</summary>
    public string Start2 => _start[1];

    /// <summary>v(setPlayRange,2,end)，取值 "1".."6"。</summary>
    public string End2 => _end[1];

    /// <summary>v(setPlayRange,3,start)，取值 "0".."5"。</summary>
    public string Start3 => _start[2];

    /// <summary>v(setPlayRange,3,end)，取值 "1".."6"。</summary>
    public string End3 => _end[2];

    /// <summary>v(setPlayRange,4,start)，取值 "0".."5"。</summary>
    public string Start4 => _start[3];

    /// <summary>v(setPlayRange,4,end)，取值 "1".."6"。</summary>
    public string End4 => _end[3];

    /// <summary>v(setPlayRange,5,start)，取值 "0".."5"。</summary>
    public string Start5 => _start[4];

    /// <summary>v(setPlayRange,5,end)，取值 "1".."6"。</summary>
    public string End5 => _end[4];

    private void OnStartChanged(int index)
    {
        if (_loading)
        {
            return;
        }

        var selected = _startCombos[index].SelectedIndex;
        if (selected >= 0 && selected < StartValues.Length)
        {
            _start[index] = StartValues[selected];
        }
    }

    private void OnEndChanged(int index)
    {
        if (_loading)
        {
            return;
        }

        var selected = _endCombos[index].SelectedIndex;
        if (selected >= 0 && selected < EndValues.Length)
        {
            _end[index] = EndValues[selected];
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        // SRC:4580 bind $playRangeWindow <Escape> "destroy $playRangeWindow"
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

        // 无按钮窗口：关闭时返回“是否有任何选项与进入时不同”，调用方据此决定是否落盘。
        _closingWithResult = true;
        e.Cancel = true;
        var changed = HasChanged();
        Dispatcher.UIThread.Post(() => Close(changed));
        base.OnClosing(e);
    }

    private void CloseWithChangedResult()
    {
        _closingWithResult = true;
        Close(HasChanged());
    }

    private bool HasChanged()
    {
        for (var i = 0; i < 5; i++)
        {
            if (!string.Equals(_start[i], _initialStart[i], StringComparison.Ordinal) ||
                !string.Equals(_end[i], _initialEnd[i], StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static string RawValue(IReadOnlyList<string?>? values, int index, string fallback)
    {
        if (values is null || index >= values.Count || string.IsNullOrEmpty(values[index]))
        {
            return fallback;
        }

        return values[index]!;
    }

    private static void SelectByFirstCharacter(ComboBox combo, string raw, string[] values)
    {
        if (string.IsNullOrEmpty(raw))
        {
            combo.SelectedIndex = -1;
            return;
        }

        combo.SelectedIndex = Array.IndexOf(values, raw[0].ToString());
    }
}

// INTEGRATION: 构造函数签名
//   PlayRangeWindow()
//   PlayRangeWindow(IReadOnlyList<string?>? starts, IReadOnlyList<string?>? ends)
//     starts[0..4] = v(setPlayRange,1..5,start)，ends[0..4] = v(setPlayRange,1..5,end)。
// 需要主窗口提供的数据（GV:254-263 原文为 "0 ファイル先頭" / "1 左ブランク" / ... 的整串；
// 消费端 playRange 只取 string range 0 0，因此传首字符数字串等效）:
//   start 默认 0,1,1,1,1；end 默认 1,2,3,4,5。
// 无按钮：选择即时写回窗口属性；关闭时返回 bool：true = 有选项与进入时不同（调用方应写回 v(setPlayRange,*)）。
// 无论返回值如何都应读取 Start1..Start5 / End1..End5 作为当前选择（Escape / 关闭都不回滚）。
// 注意：旧版没有 start=6、end=0；start 选项 0..5，end 选项 1..6；本窗口不做一致性校验。
