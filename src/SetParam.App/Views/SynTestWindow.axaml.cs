using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace SetParam.App.Views;

/// <summary>
/// 旧版 synTestWindow 的 .synWindow（proc-setParam.tcl:2639-2715）。
/// 窗口没有任何 OK / Apply / Cancel：所有输入 -textvar 直接写 v(...)，关闭即生效。
/// Escape 与标题栏 X 都只关窗，不回滚、不 Redraw。
/// </summary>
public partial class SynTestWindow : Window
{
    private const int SinScaleMin = 2;
    private const int SinScaleMax = 5;
    private const string DefaultTone = "C";
    private const int DefaultOctave = 4;

    private static readonly string[] ToneList =
        ["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"];

    private readonly Dictionary<TextBox, string> _lastValidText = [];
    private bool _loading;

    /// <summary>v(synEngine)：合成引擎完整路径（按钮文字）。</summary>
    public string SynEngine { get; set; } = DefaultSynEngine();

    /// <summary>f0(synTone)：音名，默认 "C"。</summary>
    public string SynTone { get; set; } = DefaultTone;

    /// <summary>f0(synOctave)：八度，默认 4（菜单范围 sv(sinScaleMin)..sv(sinScaleMax) = 2..5）。</summary>
    public int SynOctave { get; set; } = DefaultOctave;

    /// <summary>v(synCSpeed)：辅音速度，默认 "100"。</summary>
    public string SynCSpeed { get; set; } = "100";

    /// <summary>v(synLength)：时长（msec），默认 "1000"。</summary>
    public string SynLength { get; set; } = "1000";

    /// <summary>v(synVolume)：音量，默认 "100"。</summary>
    public string SynVolume { get; set; } = "100";

    /// <summary>v(synFlag)：参数标志，默认空串。</summary>
    public string SynFlag { get; set; } = string.Empty;

    /// <summary>v(synMod)：调制，默认 "0"。</summary>
    public string SynMod { get; set; } = "0";

    public SynTestWindow()
    {
        InitializeComponent();
        SetParam.App.Localization.LocalizationService.Apply(this);
        BuildOptionMenus();
        WireEvents();
        ApplyPropertiesToUi();
        Opened += (_, _) => ApplyPropertiesToUi();
    }

    public SynTestWindow(
        string? synEngine,
        string? synTone,
        int synOctave,
        string? synCSpeed,
        string? synLength,
        string? synVolume,
        string? synFlag,
        string? synMod)
        : this()
    {
        SynEngine = string.IsNullOrEmpty(synEngine) ? SynEngine : synEngine;
        SynTone = NormalizeTone(synTone);
        SynOctave = Math.Clamp(synOctave, SinScaleMin, SinScaleMax);
        SynCSpeed = NormalizeDouble(synCSpeed, SynCSpeed);
        SynLength = NormalizeDouble(synLength, SynLength);
        SynVolume = NormalizeDouble(synVolume, SynVolume);
        SynFlag = synFlag ?? string.Empty;
        SynMod = NormalizeDouble(synMod, SynMod);
        ApplyPropertiesToUi();
    }

    /// <summary>把当前 public 属性重新灌入界面（属性在构造后修改时可在 ShowDialog 前调用）。</summary>
    public void ApplyPropertiesToUi()
    {
        _loading = true;
        try
        {
            EngineButton.Content = SynEngine;

            SelectItem(ToneCombo, SynTone);
            SelectItem(OctaveCombo, SynOctave);

            SetEntry(CSpeedBox, SynCSpeed);
            SetEntry(LengthBox, SynLength);
            SetEntry(VolumeBox, SynVolume);
            SetEntry(FlagBox, SynFlag);
            SetEntry(ModBox, SynMod);
        }
        finally
        {
            _loading = false;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        // 旧版：bind $synWindow <Escape> "destroy $synWindow"。
        // 窗口没有任何确认按钮，Escape/标题栏 X 都只关窗、不回滚；
        // ShowDialog<bool> 的返回值语义是“已确认”，所以这里必须返回 false。
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close(false);
            return;
        }

        base.OnKeyDown(e);
    }

    // ---- 事件 ----
    private async void OnSelectEngine(object? sender, RoutedEventArgs e)
    {
        var options = new FilePickerOpenOptions
        {
            Title = SetParam.App.Localization.LocalizationService.T("Synthesis Engine Selection"),
            AllowMultiple = false,
            SuggestedFileName = SafeFileName(SynEngine),
            FileTypeFilter =
            [
                new FilePickerFileType(SetParam.App.Localization.LocalizationService.T("exe file")) { Patterns = ["*.exe"] },
                new FilePickerFileType(SetParam.App.Localization.LocalizationService.T("All Files")) { Patterns = ["*"] },
            ],
        };

        var folder = await TryGetFolderAsync(Path.GetDirectoryName(SynEngine));
        if (folder is not null)
        {
            options.SuggestedStartLocation = folder;
        }

        var files = await StorageProvider.OpenFilePickerAsync(options);
        var path = files.Count > 0 ? files[0].TryGetLocalPath() : null;
        if (!string.IsNullOrEmpty(path))
        {
            SynEngine = path;
            EngineButton.Content = path;
        }
    }

    private void WireEvents()
    {
        ToneCombo.SelectionChanged += (_, _) =>
        {
            if (_loading)
            {
                return;
            }

            SynTone = ToneCombo.SelectedItem as string ?? DefaultTone;
        };

        OctaveCombo.SelectionChanged += (_, _) =>
        {
            if (_loading)
            {
                return;
            }

            SynOctave = OctaveCombo.SelectedItem is int value ? value : DefaultOctave;
        };

        AttachDoubleText(CSpeedBox, text => SynCSpeed = text);
        AttachDoubleText(LengthBox, text => SynLength = text);
        AttachDoubleText(VolumeBox, text => SynVolume = text);
        AttachFreeText(FlagBox, text => SynFlag = text);
        AttachDoubleText(ModBox, text => SynMod = text);
    }

    private void BuildOptionMenus()
    {
        foreach (var tone in ToneList)
        {
            ToneCombo.Items.Add(tone);
        }

        for (var octave = SinScaleMin; octave <= SinScaleMax; octave++)
        {
            OctaveCombo.Items.Add(octave);
        }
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

    // Tk: -validate all -validatecommand {isDouble %P} —— 空串与非法数字都会被拒绝。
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

    // ---- 默认值 / 归一化 ----
    private static string DefaultSynEngine()
    {
        // 旧版只探测 Program Files 下的 UTAU；发行版用户常把 UTAU 装在其它盘，
        // 这里额外探测 E:\UTAU（用户机器上的实际位置），都找不到时才显示“指定なし”。
        string[] candidates =
        [
            @"E:\UTAU\resampler.exe",
            @"c:/Program Files (x86)/UTAU/resampler.exe",
            @"c:/Program Files/UTAU/resampler.exe",
        ];

        foreach (var candidate in candidates)
        {
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return "指定なし";
    }

    private static string NormalizeTone(string? tone)
        => tone is not null && ToneList.Contains(tone, StringComparer.Ordinal) ? tone : DefaultTone;

    private static string NormalizeDouble(string? value, string fallback)
        => IsDoubleText(value) ? value! : fallback;

    private static bool IsDoubleText(string? text)
    {
        if (string.IsNullOrEmpty(text) || text.Trim().Length != text.Length)
        {
            return false;
        }

        // double.TryParse 会接受 "NaN"/"Infinity"/"1e999"（溢出为 ∞），
        // 这些值喂给 resampler 会得到非法参数，必须当作非法输入。
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            && double.IsFinite(value);
    }

    private static void SelectItem(ComboBox combo, object value)
    {
        foreach (var item in combo.Items)
        {
            if (Equals(item, value))
            {
                combo.SelectedItem = item;
                return;
            }
        }
    }

    private static string? SafeFileName(string path)
    {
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
/// “合成テストの設定”的持久化内容（旧版 v(synEngine) / f0(synTone) / ... 这组全局量）。
/// Core 的设置模型不归本智能体改，这里单独存到 <c>%LOCALAPPDATA%\setParam\syntest.json</c>。
/// </summary>
internal sealed class SynTestState
{
    public string Engine { get; set; } = string.Empty;

    public string Tone { get; set; } = "C";

    public int Octave { get; set; } = 4;

    public string CSpeed { get; set; } = "100";

    public string Length { get; set; } = "1000";

    public string Volume { get; set; } = "100";

    public string Flag { get; set; } = string.Empty;

    public string Mod { get; set; } = "0";
}

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(SynTestState))]
internal partial class SynTestJsonContext : JsonSerializerContext
{
}

/// <summary>syntest.json 的读写：文件缺失/损坏时回退默认值，写盘失败不抛给 UI。</summary>
internal static class SynTestStore
{
    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "setParam",
        "syntest.json");

    public static SynTestState Load(string? path = null)
    {
        path ??= DefaultPath;
        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(path), SynTestJsonContext.Default.SynTestState)
                ?? new SynTestState();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException
                                       or NotSupportedException or System.Security.SecurityException)
        {
            return new SynTestState();
        }
    }

    public static bool Save(SynTestState state, string? path = null)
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

            File.WriteAllText(temp,
                JsonSerializer.Serialize(state, SynTestJsonContext.Default.SynTestState));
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
//   SynTestWindow()
//   SynTestWindow(string? synEngine, string? synTone, int synOctave, string? synCSpeed,
//                 string? synLength, string? synVolume, string? synFlag, string? synMod)
// 需要主窗口提供的数据（globalVar.tcl:122-124, 194-207）：
//   v(synEngine) 默认按 c:/Program Files (x86)/UTAU/resampler.exe → c:/Program Files/UTAU/resampler.exe
//   → "指定なし" 探测；f0(synTone)="C"；f0(synOctave)=4；
//   v(synCSpeed)="100"；v(synLength)="1000"；v(synVolume)="100"；v(synFlag)=""；v(synMod)="0"。
// 无 OK / Apply / Cancel。ShowDialog<bool> 在 Escape / 标题栏 X 都返回 false（不会“假装确认”）；
// 所有值随输入实时更新到 public 属性，关闭窗口后直接读取 SynEngine / SynTone / SynOctave /
// SynCSpeed / SynLength / SynVolume / SynFlag / SynMod。CSpeed / Length / Volume / Mod 与 Length 一样做
// double 校验（NaN / ∞ / 空串都会被拒），Flag 保持自由文本。
// 标题栏 X / Escape 均不回滚（旧版 destroy 语义）。读取属性写回全局量即可。
