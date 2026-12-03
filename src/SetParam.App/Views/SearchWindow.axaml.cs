using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace SetParam.App.Views;

/// <summary>
/// 旧版 searchParam 的 .search（proc-setParam.tcl:4099-4135）。
/// 窗口没有 OK/Apply，只有 Find 与 Cancel；旧版是非模态，本重写按项目统一约定用 ShowDialog&lt;bool&gt; 呈现。
/// 默认值照 Tcl：v(sdirection)=1（Find Backward 选中）、v(sMatch)="full"（Whole Match 选中）。
/// </summary>
public partial class SearchWindow : Window
{
    private const string DefaultKeyword = "";
    private const int DefaultDirection = 1;
    private const string DefaultMatch = "full";

    private readonly string _initialKeyword;
    private readonly int _initialDirection;
    private readonly string _initialMatch;

    private bool _resultAssigned;

    public SearchWindow()
        : this(DefaultKeyword, DefaultDirection, DefaultMatch)
    {
    }

    public SearchWindow(string? keyword, int sdirection, string? sMatch)
    {
        InitializeComponent();
        SetParam.App.Localization.LocalizationService.Apply(this);

        _initialKeyword = keyword ?? DefaultKeyword;
        _initialDirection = sdirection == 0 ? 0 : 1;
        _initialMatch = string.Equals(sMatch, "sub", StringComparison.Ordinal) ? "sub" : "full";

        ApplyState(_initialKeyword, _initialDirection, _initialMatch);

        // SRC:4134 focus $f.e —— 打开后焦点落在搜索输入框。
        Opened += (_, _) =>
        {
            KeywordEntry.Focus();
            KeywordEntry.CaretIndex = KeywordEntry.Text?.Length ?? 0;
        };
    }

    /// <summary>搜索关键字（v(keyword)，默认 ""）。</summary>
    public string Keyword => KeywordEntry.Text ?? string.Empty;

    /// <summary>搜索方向（v(sdirection)）：0=Find Forward / 1=Find Backward，默认 1。</summary>
    public int SDirection => ForwardRadio.IsChecked == true
        ? 0
        : BackwardRadio.IsChecked == true ? 1 : _initialDirection;

    /// <summary>匹配方式（v(sMatch)）："full"=Whole Match / "sub"=Partial Match，默认 "full"。</summary>
    public string SMatch => WholeMatchRadio.IsChecked == true
        ? "full"
        : PartialMatchRadio.IsChecked == true ? "sub" : _initialMatch;

    // .search.f.bs / <Return>：两者代码相同，均为 doSearchParam $v(sdirection)。
    private void OnFind(object? sender, RoutedEventArgs e) => AcceptAndClose();

    private void OnCancel(object? sender, RoutedEventArgs e) => CancelAndClose();

    protected override void OnKeyDown(KeyEventArgs e)
    {
        // SRC:4132 bind $searchWindow <Return> {doSearchParam $v(sdirection)}
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            AcceptAndClose();
            return;
        }

        // SRC:4110 bind $searchWindow <Escape> "destroy $searchWindow"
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
        // 关闭按钮 = Tk destroy；按项目统一约定等同 Cancel（恢复进入窗口时的值）。
        if (!_resultAssigned)
        {
            ApplyState(_initialKeyword, _initialDirection, _initialMatch);
        }

        base.OnClosing(e);
    }

    private void AcceptAndClose()
    {
        _resultAssigned = true;
        Close(true);
    }

    private void CancelAndClose()
    {
        ApplyState(_initialKeyword, _initialDirection, _initialMatch);
        _resultAssigned = true;
        Close(false);
    }

    private void ApplyState(string keyword, int sdirection, string sMatch)
    {
        KeywordEntry.Text = keyword;
        KeywordEntry.CaretIndex = keyword.Length;

        ForwardRadio.IsChecked = sdirection == 0;
        BackwardRadio.IsChecked = sdirection == 1;

        WholeMatchRadio.IsChecked = string.Equals(sMatch, "full", StringComparison.Ordinal);
        PartialMatchRadio.IsChecked = string.Equals(sMatch, "sub", StringComparison.Ordinal);
    }
}

// INTEGRATION: 构造函数签名
//   SearchWindow()
//   SearchWindow(string? keyword, int sdirection, string? sMatch)
// 需要主窗口提供的数据: v(keyword)=""（MAIN:144）、v(sdirection)=1（MAIN:142）、v(sMatch)="full"（MAIN:143）。
// 返回 true = 点击 Find 或按 Return；此时读取 Keyword / SDirection / SMatch 交给 doSearchParam：
//   SDirection != 0 → doSearchParamNext（向行号增大方向），SDirection == 0 → doSearchParamPrev；
//   SMatch = "full"（Whole Match）或 "sub"（Partial Match）。
// 搜索未命中时由调用方显示: await TkMessageBox.ShowAsync(owner, "Not Found.", "Finished", "OK")
// （PROC:194-195，旧版 -icon warning、无 -parent）。
// 备注：旧版 Cancel / Escape 仅 destroy，不恢复 v(keyword)/v(sdirection)/v(sMatch)；本重写按项目统一约定
// 在 Cancel / Escape / 关闭时恢复进入值并返回 false，调用方只在返回 true 时使用这些属性。
