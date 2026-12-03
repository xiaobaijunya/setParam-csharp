using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace SetParam.App.Views;

/// <summary>
/// mergeParamFile（proc-setParam.tcl:6636-6831）在旧版里**没有自己的 toplevel**，因此这里不造窗口：
/// 它只有三个原生对话框——tk_getOpenFile 选 oto.ini、两次 tk_messageBox 报 "File I/O Error"，
/// 以及共用的 .progress 进度窗（见 <see cref="ProgressWindow"/>）。本类把这几个原生对话框按 1:1 文案封装。
/// </summary>
public static class MergeParamFileDialog
{
    /// <summary>tk_getOpenFile 的标题 $t(mergeParamFile,selMsg) = "Select oto.ini"。</summary>
    public const string SelectTitle = "Select oto.ini";

    /// <summary>两次 tk_messageBox 的标题 $t(.confm.fioErr) = "File I/O Error"。</summary>
    public const string FileIoErrorTitle = "File I/O Error";

    /// <summary>initProgressWindow "now merging..."（硬编码字面量，不走文案表）。</summary>
    public const string ProgressTitle = ProgressWindow.MergingTitle;

    /// <summary>tk_messageBox 正文：字面量 "error: can not open $fn"（不是文案表的 key）。</summary>
    public static string FileIoErrorMessage(string path) => SetParam.App.Localization.LocalizationService.T("error: can not open ") + path;

    /// <summary>
    /// tk_getOpenFile -initialfile $v(paramFile) -title "Select oto.ini" -defaultextension "ini"
    /// -filetypes {{UTAU param file} {.ini}} {{All Files} {*}}（:6645-6652）。
    /// 用户取消时返回 null（旧版返回空串后直接 return）。
    /// </summary>
    public static async Task<string?> PickFileAsync(Window owner, string? initialFile)
    {
        var options = new FilePickerOpenOptions
        {
            Title = SetParam.App.Localization.LocalizationService.T(SelectTitle),
            AllowMultiple = false,
            SuggestedFileName = SafeFileName(initialFile),
            FileTypeFilter =
            [
                new FilePickerFileType(SetParam.App.Localization.LocalizationService.T("UTAU param file")) { Patterns = ["*.ini"] },
                new FilePickerFileType(SetParam.App.Localization.LocalizationService.T("All Files")) { Patterns = ["*"] },
            ],
        };

        var folder = await TryGetFolderAsync(owner, Path.GetDirectoryName(initialFile ?? string.Empty));
        if (folder is not null)
        {
            options.SuggestedStartLocation = folder;
        }

        var files = await owner.StorageProvider.OpenFilePickerAsync(options);
        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    /// <summary>
    /// tk_messageBox -message "error: can not open $fn" -title "File I/O Error" -icon warning。
    /// 计数阶段（:6656-6660）和正式打开阶段（:6668-6672）各弹一次，正文完全相同。
    /// </summary>
    public static Task ShowFileIoErrorAsync(Window owner, string path)
        => TkMessageBox.ShowAsync(owner, FileIoErrorMessage(path), FileIoErrorTitle, "OK");

    private static async Task<IStorageFolder?> TryGetFolderAsync(Window owner, string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
        {
            return null;
        }

        try
        {
            return await owner.StorageProvider.TryGetFolderFromPathAsync(directory);
        }
        catch
        {
            return null;
        }
    }

    private static string? SafeFileName(string? path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        try
        {
            return Path.GetFileName(path);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}

// INTEGRATION: 没有构造签名（静态类，不产生窗口）。
// mergeParamFile 的完整调用顺序（供主窗口照抄）：
//   1) 参数为空 → await MergeParamFileDialog.PickFileAsync(this, v(paramFile))；返回 null → 直接 return
//      （菜单/向导传了文件名时跳过这一步）。
//   2) 先数行数得 dataMax；打不开 → await MergeParamFileDialog.ShowFileIoErrorAsync(this, fn) → return。
//   3) 正式打开，再打不开 → 同一个 ShowFileIoErrorAsync（源码两次提示正文相同）。
//   4) ProgressWindow.Show(this, MergeParamFileDialog.ProgressTitle)  → 标题 "now merging..."
//      pushUndo whl "" "Merge Another oto.ini"。
//   5) 逐行 split "=,"，llength==7 才处理；命中 (fid, alias) 时把 p2..p6 的空串换 0 并按
//      paramU(r,1)=S、4=C、5=E、3=P、2=O 的错位映射写回；未命中的行收集到 appendParam。
//      进度：ProgressWindow.Update(100.0 * cnt / dataMax, "Merge start ($paramUsize / $dataMax)")
//      （分子写的是总行数 paramUsize，源码 bug，别修正）。
//   6) 第二段再开进度窗（默认标题 "now processing..."），按 wav 是否存在插入/跳过，
//      进度：ProgressWindow.Update(100.0 * i / appendParam.Count)（不换文案）。
//   7) ProgressWindow.Hide()；v(paramChanged)=1；setEPWTitle；v(msg)="Merge completed"；pushUndo agn。
// 需要主窗口提供的数据：v(paramFile)（initialfile）、v(saveDir)/v(ext)（第 2/5/6 步）、
// v(paramChanged)、paramU/paramUsize/paramS/v(recList) 等数据层（不在本类范围）。
