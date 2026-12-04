using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace SetParam.App.Views;

/// <summary>
/// 旧版 genParam 的 .genParam（proc-setParam.tcl:3058-3249）。
/// 所有输入 -textvar 实时写 genParam(...)：没有备份数组，Cancel / Escape / 标题栏 X 都不回滚。
/// Generate Params 先 destroy 再 doGenParam $undo；本窗口只负责返回 true 与已输入参数。
/// </summary>
public partial class GenParamWindow : Window
{
    private readonly Dictionary<TextBox, string> _lastValidText = [];
    private readonly GenParamState? _persisted;
    private bool _loading;

    /// <summary>proc 参数 undo：菜单入口 1、向导入口 0；只影响生成时是否压 undo 栈。</summary>
    public int Undo { get; set; } = 1;

    /// <summary>genParam(bpm)：录音速度，默认 "100"。</summary>
    public string Bpm { get; set; } = "100";

    /// <summary>genParam(S)：发声开始，默认 "0"。</summary>
    public string UtteranceStart { get; set; } = "0";

    /// <summary>genParam(SU)：单位，默认 "msec"；枚举 "msec" / "beat"。</summary>
    public string StartUnit { get; set; } = "msec";

    /// <summary>genParam(O)：重叠，默认 "0"。</summary>
    public string Overlap { get; set; } = "0";

    /// <summary>genParam(P)：先行发声，默认 "0"。</summary>
    public string PreUtterance { get; set; } = "0";

    /// <summary>genParam(C)：辅音，默认 "0"。</summary>
    public string Consonant { get; set; } = "0";

    /// <summary>genParam(E)：右侧空白，默认 "0"（通常为负）。</summary>
    public string RightBlank { get; set; } = "0";

    /// <summary>genParam(autoAdjustRen)：0/1，默认 1（勾选）。</summary>
    public int AutoAdjustRen { get; set; } = 1;

    /// <summary>genParam(vLow)：先行发声前的功率凹陷，默认 "5"。</summary>
    public string VLow { get; set; } = "5";

    /// <summary>genParam(sRange)：先行发声搜索范围，默认 "300"。</summary>
    public string SRange { get; set; } = "300";

    /// <summary>genParam(autoAdjustRen2)：0/1，默认 0（未勾选）。</summary>
    public int AutoAdjustRen2 { get; set; }

    /// <summary>genParam(autoAdjustRen2Opt)：命令行字符串（无校验）。</summary>
    public string AutoAdjustRen2Opt { get; set; } = "-s1 200 -s2 10 -l 2048 -p 128 -m 30 -t 1.0 -d tools";

    /// <summary>genParam(autoAdjustRen2Pattern)：目标音拍（无校验，英文表未翻译）。</summary>
    public string AutoAdjustRen2Pattern { get; set; } = "あ い う え お ん";

    /// <summary>genParam(suffix)：别名后缀，默认空串。</summary>
    public string Suffix { get; set; } = string.Empty;

    /// <summary>genParam(useAliasMax)：0=不追加序号，1=追加，默认 0。</summary>
    public int UseAliasMax { get; set; }

    /// <summary>genParam(aliasMax)：序号最大值，默认 "0"（0=无限）。</summary>
    public string AliasMax { get; set; } = "0";

    /// <summary>genParam(aliasRecList)：重复别名优先级列表路径，默认空串。</summary>
    public string AliasRecList { get; set; } = string.Empty;

    /// <summary>genParam(underScoreMode)：0=Ignore / 1=Consider as Rest / 2=Consider as Delimiter。</summary>
    public int UnderScoreMode { get; set; }

    /// <summary>「Get the currently displayed setting」的数据来源（旧版读主表当前选中行的 O/P/C/E）。</summary>
    public Func<(double O, double P, double C, double E)>? CurrentSettingProvider { get; set; }

    /// <summary>选择 aliasRecList 时的初始目录（旧版用 v(saveDir)）。</summary>
    public string SaveDir { get; set; } = string.Empty;

    public GenParamWindow()
    {
        // B4：先加载上次保存的工具设置，控件初始化后回填（文件缺失/损坏时静默用默认值）。
        _persisted = GenParamStore.LoadOrNull();
        InitializeComponent();
        SetParam.App.Localization.LocalizationService.Apply(this);
        ApplyStateToProperties(_persisted);
        WireEvents();
        ApplyPropertiesToUi();
        Opened += (_, _) =>
        {
            // 调用方可能在构造后覆写 public 属性；持久化值优先，真正恢复上次使用的设置。
            ApplyStateToProperties(_persisted);
            ApplyPropertiesToUi();
            CancelButton.Focus();
        };
    }

    public GenParamWindow(int undo)
        : this()
    {
        Undo = undo;
    }

    public GenParamWindow(
        int undo,
        string? bpm,
        string? utteranceStart,
        string? startUnit,
        string? overlap,
        string? preUtterance,
        string? consonant,
        string? rightBlank,
        int autoAdjustRen,
        string? vLow,
        string? sRange,
        int autoAdjustRen2,
        string? autoAdjustRen2Opt,
        string? autoAdjustRen2Pattern,
        string? suffix,
        int useAliasMax,
        string? aliasMax,
        string? aliasRecList,
        int underScoreMode)
        : this()
    {
        Undo = undo;
        Bpm = NormalizeDouble(bpm, Bpm);
        UtteranceStart = NormalizeDouble(utteranceStart, UtteranceStart);
        StartUnit = startUnit == "beat" ? "beat" : "msec";
        Overlap = NormalizeDouble(overlap, Overlap);
        PreUtterance = NormalizeDouble(preUtterance, PreUtterance);
        Consonant = NormalizeDouble(consonant, Consonant);
        RightBlank = NormalizeDouble(rightBlank, RightBlank);
        AutoAdjustRen = autoAdjustRen != 0 ? 1 : 0;
        VLow = NormalizeDouble(vLow, VLow);
        SRange = NormalizeDouble(sRange, SRange);
        AutoAdjustRen2 = autoAdjustRen2 != 0 ? 1 : 0;
        AutoAdjustRen2Opt = autoAdjustRen2Opt ?? AutoAdjustRen2Opt;
        AutoAdjustRen2Pattern = autoAdjustRen2Pattern ?? AutoAdjustRen2Pattern;
        Suffix = suffix ?? string.Empty;
        UseAliasMax = useAliasMax == 1 ? 1 : 0;
        AliasMax = NormalizeDouble(aliasMax, AliasMax);
        AliasRecList = aliasRecList ?? string.Empty;
        UnderScoreMode = underScoreMode is 1 or 2 ? underScoreMode : 0;
        ApplyPropertiesToUi();
    }

    /// <summary>把当前 public 属性重新灌入界面（属性在构造后修改时可在 ShowDialog 前调用）。</summary>
    public void ApplyPropertiesToUi()
    {
        _loading = true;
        try
        {
            SetEntry(BpmBox, Bpm);
            SetEntry(StartBox, UtteranceStart);
            StartUnitCombo.SelectedIndex = StartUnit == "beat" ? 1 : 0;

            SetEntry(OverlapBox, Overlap);
            SetEntry(PreUtteranceBox, PreUtterance);
            SetEntry(ConsonantBox, Consonant);
            SetEntry(RightBlankBox, RightBlank);

            AutoAdjustRenCheck.IsChecked = AutoAdjustRen != 0;
            SetEntry(VLowBox, VLow);
            SetEntry(SRangeBox, SRange);

            AutoAdjustRen2Check.IsChecked = AutoAdjustRen2 != 0;
            SetEntry(AutoAdjustRen2OptBox, AutoAdjustRen2Opt);
            SetEntry(AutoAdjustRen2PatternBox, AutoAdjustRen2Pattern);

            SetEntry(SuffixBox, Suffix);
            AliasMaxNoRadio.IsChecked = UseAliasMax == 0;
            AliasMaxYesRadio.IsChecked = UseAliasMax == 1;
            SetEntry(AliasMaxBox, AliasMax);
            SetEntry(AliasRecListBox, AliasRecList);

            UnderScoreIgnoreRadio.IsChecked = UnderScoreMode == 0;
            UnderScoreRestRadio.IsChecked = UnderScoreMode == 1;
            UnderScoreDelimiterRadio.IsChecked = UnderScoreMode == 2;
        }
        finally
        {
            _loading = false;
        }

        // f(4) 在创建时会立即调用 changeStateAutoAdjustRen2；
        // f(3) 旧版创建时不调用（变量为 0 时两个 entry 仍显示 normal），这里保留该差异。
        SyncAutoAdjustRen2State();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        // 旧版：bind $genWindow <Escape> "destroy $genWindow" —— 不回滚 genParam(...)。
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close(false);
            return;
        }

        base.OnKeyDown(e);
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        // 关闭时把当前控件值落盘；写盘失败不影响关窗。
        GenParamStore.Save(new GenParamState
        {
            Bpm = Bpm,
            UtteranceStart = UtteranceStart,
            StartUnit = StartUnit,
            Overlap = Overlap,
            PreUtterance = PreUtterance,
            Consonant = Consonant,
            RightBlank = RightBlank,
            AutoAdjustRen = AutoAdjustRen,
            VLow = VLow,
            SRange = SRange,
            AutoAdjustRen2 = AutoAdjustRen2,
            AutoAdjustRen2Opt = AutoAdjustRen2Opt,
            AutoAdjustRen2Pattern = AutoAdjustRen2Pattern,
            Suffix = Suffix,
            UseAliasMax = UseAliasMax,
            AliasMax = AliasMax,
            UnderScoreMode = UnderScoreMode,
        });
        base.OnClosing(e);
    }

    /// <summary>把持久化的设置灌入 public 属性；非法/越界值保留当前值。文件路径类字段不保存。</summary>
    private void ApplyStateToProperties(GenParamState? state)
    {
        if (state is null)
        {
            return;
        }

        Bpm = NormalizeDouble(state.Bpm, Bpm);
        UtteranceStart = NormalizeDouble(state.UtteranceStart, UtteranceStart);
        StartUnit = state.StartUnit switch
        {
            "beat" => "beat",
            "msec" => "msec",
            _ => StartUnit,
        };
        Overlap = NormalizeDouble(state.Overlap, Overlap);
        PreUtterance = NormalizeDouble(state.PreUtterance, PreUtterance);
        Consonant = NormalizeDouble(state.Consonant, Consonant);
        RightBlank = NormalizeDouble(state.RightBlank, RightBlank);
        AutoAdjustRen = state.AutoAdjustRen != 0 ? 1 : 0;
        VLow = NormalizeDouble(state.VLow, VLow);
        SRange = NormalizeDouble(state.SRange, SRange);
        AutoAdjustRen2 = state.AutoAdjustRen2 != 0 ? 1 : 0;
        AutoAdjustRen2Opt = state.AutoAdjustRen2Opt ?? AutoAdjustRen2Opt;
        AutoAdjustRen2Pattern = state.AutoAdjustRen2Pattern ?? AutoAdjustRen2Pattern;
        Suffix = state.Suffix ?? Suffix;
        UseAliasMax = state.UseAliasMax == 1 ? 1 : 0;
        AliasMax = NormalizeDouble(state.AliasMax, AliasMax);
        UnderScoreMode = state.UnderScoreMode is 1 or 2 ? state.UnderScoreMode : 0;
    }

    // ---- 事件 ----
    private void OnInitialise(object? sender, RoutedEventArgs e)
    {
        if (!TryParseDouble(Bpm, out var bpm) || bpm == 0)
        {
            // 旧版没有保护（会抛 Tcl 错误）；UI 表现未指定，这里不改变界面。
            return;
        }

        var mspb = 60000.0 / bpm;
        var overlap = Cut3(mspb / 6.0);
        var preUtterance = Cut3(mspb / 2.0);
        var consonant = Cut3(mspb * 3.0 / 4.0);
        var rightBlank = Cut3(-(mspb + overlap));

        SetCalculatedValue(OverlapBox, value => Overlap = value, overlap);
        SetCalculatedValue(PreUtteranceBox, value => PreUtterance = value, preUtterance);
        SetCalculatedValue(ConsonantBox, value => Consonant = value, consonant);
        SetCalculatedValue(RightBlankBox, value => RightBlank = value, rightBlank);
        SetCalculatedValue(SRangeBox, value => SRange = value, preUtterance);
    }

    private void OnGetCurrentSetting(object? sender, RoutedEventArgs e)
    {
        var current = CurrentSettingProvider?.Invoke() ?? (O: 0d, P: 0d, C: 0d, E: 0d);

        SetCalculatedValue(OverlapBox, value => Overlap = value, current.O);
        SetCalculatedValue(PreUtteranceBox, value => PreUtterance = value, current.P);
        SetCalculatedValue(ConsonantBox, value => Consonant = value, current.C);
        SetCalculatedValue(RightBlankBox, value => RightBlank = value, current.E);
        SetCalculatedValue(SRangeBox, value => SRange = value, current.P);
    }

    private void OnAutoAdjustRenClick(object? sender, RoutedEventArgs e)
    {
        AutoAdjustRen = AutoAdjustRenCheck.IsChecked == true ? 1 : 0;
        var enabled = AutoAdjustRen != 0;
        VLowBox.IsEnabled = enabled;
        SRangeBox.IsEnabled = enabled;
    }

    private void OnAutoAdjustRen2Click(object? sender, RoutedEventArgs e)
    {
        AutoAdjustRen2 = AutoAdjustRen2Check.IsChecked == true ? 1 : 0;
        SyncAutoAdjustRen2State();
    }

    private async void OnSelectAliasRecList(object? sender, RoutedEventArgs e)
    {
        var options = new FilePickerOpenOptions
        {
            Title = SetParam.App.Localization.LocalizationService.T("Open the Repetition Alias Priority List"),
            AllowMultiple = false,
            SuggestedFileName = SafeFileName(AliasRecList),
            FileTypeFilter =
            [
                new FilePickerFileType(SetParam.App.Localization.LocalizationService.T("Related file")) { Patterns = ["*.ini", "*.txt"] },
                new FilePickerFileType(SetParam.App.Localization.LocalizationService.T("Txt file")) { Patterns = ["*.txt"] },
                new FilePickerFileType(SetParam.App.Localization.LocalizationService.T("Ini file")) { Patterns = ["*.ini"] },
                new FilePickerFileType(SetParam.App.Localization.LocalizationService.T("All Files")) { Patterns = ["*"] },
            ],
        };

        var initialDir = string.IsNullOrEmpty(AliasRecList)
            ? SaveDir
            : Path.GetDirectoryName(AliasRecList);
        var folder = await TryGetFolderAsync(initialDir);
        if (folder is not null)
        {
            options.SuggestedStartLocation = folder;
        }

        var files = await StorageProvider.OpenFilePickerAsync(options);
        var path = files.Count > 0 ? files[0].TryGetLocalPath() : null;
        if (!string.IsNullOrEmpty(path))
        {
            AliasRecList = path;
            SetText(AliasRecListBox, path);
        }
    }

    private void OnResetAliasRecList(object? sender, RoutedEventArgs e)
    {
        AliasRecList = string.Empty;
        SetText(AliasRecListBox, string.Empty);
    }

    private void OnGenerate(object? sender, RoutedEventArgs e)
    {
        // destroy $genWindow; doGenParam $undo —— 真正的生成由调用方在返回 true 后执行。
        Close(true);
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(false);

    private void WireEvents()
    {
        AttachDoubleText(BpmBox, text => Bpm = text);
        AttachDoubleText(StartBox, text => UtteranceStart = text);
        AttachDoubleText(OverlapBox, text => Overlap = text);
        AttachDoubleText(PreUtteranceBox, text => PreUtterance = text);
        AttachDoubleText(ConsonantBox, text => Consonant = text);
        AttachDoubleText(RightBlankBox, text => RightBlank = text);
        AttachDoubleText(VLowBox, text => VLow = text);
        AttachDoubleText(SRangeBox, text => SRange = text);
        AttachDoubleText(AliasMaxBox, text => AliasMax = text);

        AttachFreeText(AutoAdjustRen2OptBox, text => AutoAdjustRen2Opt = text);
        AttachFreeText(AutoAdjustRen2PatternBox, text => AutoAdjustRen2Pattern = text);
        AttachFreeText(SuffixBox, text => Suffix = text);
        AttachFreeText(AliasRecListBox, text => AliasRecList = text);

        StartUnitCombo.SelectionChanged += (_, _) =>
        {
            if (_loading)
            {
                return;
            }

            StartUnit = StartUnitCombo.SelectedIndex == 1 ? "beat" : "msec";
        };

        AliasMaxNoRadio.Click += (_, _) => UseAliasMax = 0;
        AliasMaxYesRadio.Click += (_, _) => UseAliasMax = 1;

        UnderScoreIgnoreRadio.Click += (_, _) => UnderScoreMode = 0;
        UnderScoreRestRadio.Click += (_, _) => UnderScoreMode = 1;
        UnderScoreDelimiterRadio.Click += (_, _) => UnderScoreMode = 2;
    }

    private void SyncAutoAdjustRen2State()
    {
        var enabled = AutoAdjustRen2 != 0;
        AutoAdjustRen2OptBox.IsEnabled = enabled;
        AutoAdjustRen2PatternBox.IsEnabled = enabled;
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
                _loading = true;
                try
                {
                    box.Text = _lastValidText.GetValueOrDefault(box, string.Empty);
                    box.CaretIndex = box.Text?.Length ?? 0;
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

    private void AttachFreeText(TextBox box, Action<string> apply)
    {
        box.TextChanged += (_, _) =>
        {
            if (_loading)
            {
                return;
            }

            apply(box.Text ?? string.Empty);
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

    private void SetCalculatedValue(TextBox box, Action<string> apply, double value)
    {
        var text = FormatTclDouble(value);
        SetText(box, text);
        apply(text);
    }

    // ---- 数值工具（Tcl double / cut3） ----
    private static double Cut3(double value) => Math.Truncate(value * 1000.0) / 1000.0;

    private static string FormatTclDouble(double value)
        => value.ToString("0.0###############", CultureInfo.InvariantCulture);

    private static string NormalizeDouble(string? value, string fallback)
        => IsDoubleText(value) ? value! : fallback;

    private static bool IsDoubleText(string? text)
    {
        if (string.IsNullOrEmpty(text) || text.Trim().Length != text.Length)
        {
            return false;
        }

        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out _);
    }

    private static bool TryParseDouble(string text, out double value)
        => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);

    private static string? SafeFileName(string path)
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

    private async Task<IStorageFolder?> TryGetFolderAsync(string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
        {
            return null;
        }

        try
        {
            return await StorageProvider.TryGetFolderFromPathAsync(directory);
        }
        catch
        {
            return null;
        }
    }
}

/// <summary>
/// “パラメータの自動生成”的持久化内容（旧版 genParam(...)）。
/// aliasRecList 是文件路径、SaveDir 是运行期目录，按 B4 约定不落盘。
/// </summary>
internal sealed class GenParamState
{
    public string Bpm { get; set; } = "100";

    public string UtteranceStart { get; set; } = "0";

    public string StartUnit { get; set; } = "msec";

    public string Overlap { get; set; } = "0";

    public string PreUtterance { get; set; } = "0";

    public string Consonant { get; set; } = "0";

    public string RightBlank { get; set; } = "0";

    public int AutoAdjustRen { get; set; } = 1;

    public string VLow { get; set; } = "5";

    public string SRange { get; set; } = "300";

    public int AutoAdjustRen2 { get; set; }

    public string AutoAdjustRen2Opt { get; set; } = "-s1 200 -s2 10 -l 2048 -p 128 -m 30 -t 1.0 -d tools";

    public string AutoAdjustRen2Pattern { get; set; } = "あ い う え お ん";

    public string Suffix { get; set; } = string.Empty;

    public int UseAliasMax { get; set; }

    public string AliasMax { get; set; } = "0";

    public int UnderScoreMode { get; set; }
}

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(GenParamState))]
internal partial class GenParamJsonContext : JsonSerializerContext
{
}

/// <summary>genparam.json 的读写：文件缺失/损坏时返回 null（保留默认值），写盘失败不抛给 UI。</summary>
internal static class GenParamStore
{
    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "setParam",
        "genparam.json");

    public static GenParamState? LoadOrNull(string? path = null)
    {
        path ??= DefaultPath;
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            return JsonSerializer.Deserialize(File.ReadAllText(path), GenParamJsonContext.Default.GenParamState);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException
                                       or NotSupportedException or System.Security.SecurityException)
        {
            return null;
        }
    }

    public static bool Save(GenParamState state, string? path = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        path ??= DefaultPath;
        var temp = path + ".tmp";
        try
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(temp, JsonSerializer.Serialize(state, GenParamJsonContext.Default.GenParamState));
            File.Move(temp, path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                       or NotSupportedException or System.Security.SecurityException)
        {
            try
            {
                if (File.Exists(temp))
                {
                    File.Delete(temp);
                }
            }
            catch (Exception cleanupEx) when (cleanupEx is IOException or UnauthorizedAccessException)
            {
                // 清不掉临时文件不影响主流程。
            }

            return false;
        }
    }
}

// INTEGRATION: 构造函数签名
//   GenParamWindow()
//   GenParamWindow(int undo)
//   GenParamWindow(int undo, string? bpm, string? utteranceStart, string? startUnit,
//                  string? overlap, string? preUtterance, string? consonant, string? rightBlank,
//                  int autoAdjustRen, string? vLow, string? sRange, int autoAdjustRen2,
//                  string? autoAdjustRen2Opt, string? autoAdjustRen2Pattern, string? suffix,
//                  int useAliasMax, string? aliasMax, string? aliasRecList, int underScoreMode)
// 需要主窗口提供的数据（globalVar.tcl:302-325）：
//   genParam(bpm)="100"、genParam(S)="0"、genParam(SU)="msec"、genParam(O/P/C/E)="0"、
//   genParam(autoAdjustRen)=1、genParam(vLow)="5"、genParam(sRange)="300"、
//   genParam(autoAdjustRen2)=0、genParam(autoAdjustRen2Opt)="-s1 200 -s2 10 -l 2048 -p 128 -m 30 -t 1.0 -d tools"、
//   genParam(autoAdjustRen2Pattern)="あ い う え お ん"、genParam(suffix)=""、genParam(useAliasMax)=0、
//   genParam(aliasMax)="0"、genParam(aliasRecList)=""、genParam(underScoreMode)=0；undo 由入口决定（菜单 1 / 向导 0）。
// 还需要：CurrentSettingProvider（旧版 initGenParam2 读主表当前选中行的 O/P/C/E）与 SaveDir（aliasRecList 选择框初始目录）。
// Generate Params → ShowDialog<bool> 返回 true，调用方随后执行 doGenParam(Undo)；Cancel / Escape / X → false。
// 所有输入实时更新到 public 属性；Cancel / Escape / X 都不回滚（旧版没有备份数组）。
// 注意：f(3) 的 checkbutton 与两个 entry 的初始 state 不一致是旧版原样行为（AutoAdjustRen=0 时 entry 仍可编辑，
// 直到用户点一次 checkbox）；f(4) 打开时就会按 AutoAdjustRen2 禁用/启用。
