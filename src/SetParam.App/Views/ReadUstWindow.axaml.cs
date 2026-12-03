using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace SetParam.App.Views;

/// <summary>readUstFile 的两个模式按钮（旧版 destroy 窗口后调用 doReadUstFile 0 / 1）。</summary>
public enum ReadUstAction
{
    None = 0,
    InsertComment = 1,
    DeleteEntries = 2,
}

/// <summary>
/// 旧版 readUstFile 的 .ruWindow（proc-setParam.tcl:6455-6481）。
/// 标题是 $t(.confm)="Confirmed"（复用了通用 key，照抄）；窗口置顶且 grab（模态）。
/// 三个按钮都只关闭窗口：b0 / b1 关闭后由调用方执行 doReadUstFile 0 / 1，bc 什么都不做。
/// </summary>
public partial class ReadUstWindow : Window
{
    /// <summary>v(readUstFileLimit)：默认 "0"（0 = 不限）。源码不做数字校验，保留原字符串。</summary>
    public string Limit { get; set; } = "0";

    /// <summary>v(readUstFileComment)：默认 ""。</summary>
    public string Comment { get; set; } = string.Empty;

    /// <summary>用户点了哪个按钮；只有 ShowDialog 返回 true 时才有意义。</summary>
    public ReadUstAction Action { get; private set; }

    /// <summary>doReadUstFile 的 mode：0 = 追记注释，1 = 删除不必要条目。</summary>
    public int Mode => Action == ReadUstAction.DeleteEntries ? 1 : 0;

    private string _snapshotLimit = "0";
    private string _snapshotComment = string.Empty;
    private bool _loading;
    private bool _resultAssigned;

    public ReadUstWindow()
        : this("0", string.Empty)
    {
    }

    public ReadUstWindow(string? limit, string? comment)
    {
        InitializeComponent();
        SetParam.App.Localization.LocalizationService.Apply(this);
        Limit = limit ?? "0";
        Comment = comment ?? string.Empty;
        WireEvents();
        ApplyPropertiesToUi();

        Opened += (_, _) =>
        {
            _snapshotLimit = Limit;
            _snapshotComment = Comment;
        };
    }

    /// <summary>把当前 public 属性重新灌入界面（属性在构造后修改时，在 ShowDialog 前调用）。</summary>
    public void ApplyPropertiesToUi()
    {
        _loading = true;
        try
        {
            LimitBox.Text = Limit;
            CommentBox.Text = Comment;
        }
        finally
        {
            _loading = false;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        // bind $ruWindow <Escape> "destroy $ruWindow"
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
        // 标题栏 X = Tk 的 destroy → 什么都不做；本重写统一按 Cancel 处理（恢复进入时值）。
        if (!_resultAssigned)
        {
            _resultAssigned = true;
            RestoreSnapshot();
        }

        base.OnClosing(e);
    }

    private void OnInsertComment(object? sender, RoutedEventArgs e) => Finish(ReadUstAction.InsertComment);

    private void OnDeleteEntries(object? sender, RoutedEventArgs e) => Finish(ReadUstAction.DeleteEntries);

    private void OnCancel(object? sender, RoutedEventArgs e) => CancelAndClose();

    private void Finish(ReadUstAction action)
    {
        Action = action;
        _resultAssigned = true;
        Close(true);
    }

    private void CancelAndClose()
    {
        RestoreSnapshot();
        Action = ReadUstAction.None;
        _resultAssigned = true;
        Close(false);
    }

    private void RestoreSnapshot()
    {
        Limit = _snapshotLimit;
        Comment = _snapshotComment;
        ApplyPropertiesToUi();
    }

    // 两个 entry 都没有 -validate（源码原样）：任意文本，直接写回 Tcl 变量。
    private void WireEvents()
    {
        LimitBox.TextChanged += (_, _) =>
        {
            if (!_loading)
            {
                Limit = LimitBox.Text ?? string.Empty;
            }
        };

        CommentBox.TextChanged += (_, _) =>
        {
            if (!_loading)
            {
                Comment = CommentBox.Text ?? string.Empty;
            }
        };
    }
}

// INTEGRATION: 构造函数签名
//   ReadUstWindow()
//   ReadUstWindow(string? limit, string? comment)
// 需要主窗口提供的数据（globalVar.tcl:343-344）：
//   v(readUstFileLimit)="0"（0=不限，字符串原样、无校验）、v(readUstFileComment)=""。
// 用法：ShowDialog<bool>；返回 true（点了 b0 或 b1）后读 Action（InsertComment / DeleteEntries）
// 与 Mode（0 = 追记注释 / 1 = 删除条目）、Limit、Comment，再执行 doReadUstFile 的业务：
//   1) 文件对话框标题用 "Voice Configuration Parameter Selection"（源码用错 key，照抄），
//      defaultextension "ust"，filter {UTAU ust file .ust} / {All Files *}；
//   2) 打开失败 → tk_messageBox "error: can not open $fn" / 标题 "File I/O Error"（TkMessageBox）；
//   3) pushUndo all "" "Load Ust File"；4) 解析 Lyric 去重；5) limit 截断；6) mode=0 追记注释，
//      mode=1 重建 paramU / paramS（空集合时 "Failed to construct the list.  Please run the operation
//      again from loading voice configuration file." + 标题 "Error"）；
//   7) 收尾 "Finished preparing the minimum set." + pushUndo agn。
// Cancel / Escape / X → false（旧版不还原，本重写恢复进入时的 Limit / Comment）。
