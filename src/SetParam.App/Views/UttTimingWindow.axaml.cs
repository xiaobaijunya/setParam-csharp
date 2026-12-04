using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace SetParam.App.Views;

/// <summary>
/// 旧版 uttTimingSettings 的 .uts（proc-setParam.tcl:2801-2871）。
/// 所有输入实时写 uttTiming(...)；Cancel 用打开窗口时的备份整体还原（但旧版不会清掉
/// tempoMSec，见规格备注 1/3）；Escape / 标题栏 X 不回滚。
/// </summary>
public partial class UttTimingWindow : Window
{
    private readonly Dictionary<TextBox, string> _lastValidText = [];
    private readonly UttTimingState? _persisted;
    private bool _loading;

    private string _snapshotClickWav = string.Empty;
    private string _snapshotTempo = "100";
    private string _snapshotPreCount = "3";
    private double _snapshotMix = 0.5;

    /// <summary>uttTiming(clickWav)：点击音完整路径。</summary>
    public string ClickWav { get; set; } = DefaultClickWav();

    /// <summary>uttTiming(tempo)：BPM，默认 "100"；输入校验要求正整数。</summary>
    public string Tempo { get; set; } = "100";

    /// <summary>uttTiming(tempoMSec)：红色标签显示的每拍毫秒数。旧版只有改 Tempo 后才出现，初值为空。</summary>
    public string TempoMSec { get; private set; } = string.Empty;

    /// <summary>uttTiming(preCount)：前置点击次数，默认 "3"；输入时只要求整数，范围在 OK/Apply 校验。</summary>
    public string PreCount { get; set; } = "3";

    /// <summary>uttTiming(mix)：语音与点击音的音量平衡，默认 0.5，范围 0..1，步进 0.1。</summary>
    public double Mix { get; set; } = 0.5;

    /// <summary>Apply 通过校验后触发（旧版调用 doUttTimingSettings，但不关窗）。</summary>
    public event EventHandler? ApplyRequested;

    public UttTimingWindow()
    {
        // B4：先加载上次保存的工具设置，控件初始化后回填（文件缺失/损坏时静默用默认值）。
        _persisted = UttTimingStore.LoadOrNull();
        InitializeComponent();
        SetParam.App.Localization.LocalizationService.Apply(this);
        ApplyStateToProperties(_persisted);
        WireEvents();
        ApplyPropertiesToUi();
        CaptureSnapshot();
        Opened += (_, _) =>
        {
            // 调用方可能在构造后覆写 public 属性；持久化值优先，真正恢复上次使用的设置。
            ApplyStateToProperties(_persisted);
            ApplyPropertiesToUi();
            CaptureSnapshot();
        };
    }

    public UttTimingWindow(string? clickWav, string? tempo, string? preCount, double mix)
        : this()
    {
        ClickWav = string.IsNullOrEmpty(clickWav) ? ClickWav : clickWav;
        Tempo = NormalizeInteger(tempo, Tempo);
        PreCount = NormalizeInteger(preCount, PreCount);
        Mix = double.IsFinite(mix) ? Math.Clamp(Math.Round(mix, 1), 0, 1) : Mix;
        ApplyPropertiesToUi();
        CaptureSnapshot();
    }

    /// <summary>把当前 public 属性重新灌入界面（属性在构造后修改时可在 ShowDialog 前调用）。</summary>
    public void ApplyPropertiesToUi()
    {
        _loading = true;
        try
        {
            ClickWavButton.Content = ClickWav;
            SetEntry(TempoBox, Tempo);
            SetEntry(PreCountBox, PreCount);
            MixSlider.Value = Mix;
            MixValueText.Text = FormatMix(Mix);
        }
        finally
        {
            _loading = false;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        // 旧版：bind .uts <Escape> "destroy .uts" —— 不还原备份。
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
        UttTimingStore.Save(new UttTimingState
        {
            Tempo = Tempo,
            PreCount = PreCount,
            Mix = Mix,
        });
        base.OnClosing(e);
    }

    /// <summary>把持久化的设置灌入 public 属性；越界/非法值保留当前默认值。</summary>
    private void ApplyStateToProperties(UttTimingState? state)
    {
        if (state is null)
        {
            return;
        }

        if (TryParseInteger(state.Tempo, out var tempo) && tempo > 0)
        {
            Tempo = state.Tempo;
        }

        if (TryParseInteger(state.PreCount, out _))
        {
            PreCount = state.PreCount;
        }

        if (double.IsFinite(state.Mix))
        {
            Mix = Math.Clamp(Math.Round(state.Mix, 1), 0, 1);
        }
    }

    // ---- 事件 ----
    private async void OnSelectClickWav(object? sender, RoutedEventArgs e)
    {
        var options = new FilePickerOpenOptions
        {
            Title = SetParam.App.Localization.LocalizationService.T("Click Sound Setting"),
            AllowMultiple = false,
            SuggestedFileName = SafeFileName(ClickWav),
            FileTypeFilter =
            [
                new FilePickerFileType(SetParam.App.Localization.LocalizationService.T("wav file")) { Patterns = ["*.wav"] },
                new FilePickerFileType(SetParam.App.Localization.LocalizationService.T("All Files")) { Patterns = ["*"] },
            ],
        };

        var folder = await TryGetFolderAsync(Path.GetDirectoryName(ClickWav));
        if (folder is not null)
        {
            options.SuggestedStartLocation = folder;
        }

        var files = await StorageProvider.OpenFilePickerAsync(options);
        var path = files.Count > 0 ? files[0].TryGetLocalPath() : null;
        if (!string.IsNullOrEmpty(path))
        {
            ClickWav = path;
            ClickWavButton.Content = path;
        }
    }

    private async void OnOk(object? sender, RoutedEventArgs e)
    {
        if (!await ValidateAndNotifyAsync())
        {
            return;
        }

        Close(true);
    }

    private async void OnApply(object? sender, RoutedEventArgs e)
    {
        if (!await ValidateAndNotifyAsync())
        {
            return;
        }

        ApplyRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnCancel(object? sender, RoutedEventArgs e)
    {
        // array set uttTiming [array get uttTiming_bk]：整体还原打开窗口时的快照。
        // 旧版不会删除 tempoMSec，所以红色数字保持当前值。
        ClickWav = _snapshotClickWav;
        Tempo = _snapshotTempo;
        PreCount = _snapshotPreCount;
        Mix = _snapshotMix;
        ApplyPropertiesToUi();
        Close(false);
    }

    private void WireEvents()
    {
        AttachTempo();
        AttachPreCount();

        MixSlider.ValueChanged += (_, e) =>
        {
            if (_loading)
            {
                return;
            }

            Mix = Math.Round(e.NewValue, 1);
            MixValueText.Text = FormatMix(Mix);
        };
    }

    // Tk: -validate key；只接受正整数，并实时写 uttTiming(tempoMSec)。
    private void AttachTempo()
    {
        TempoBox.TextChanged += (_, _) =>
        {
            if (_loading)
            {
                return;
            }

            var text = TempoBox.Text ?? string.Empty;
            if (!TryParseInteger(text, out var tempo) || tempo <= 0)
            {
                Revert(TempoBox);
                return;
            }

            _lastValidText[TempoBox] = text;
            Tempo = text;
            TempoMSec = FormatTempoMSec(60000.0 / tempo);
            TempoMSecText.Text = TempoMSec;
        };
    }

    // Tk: -validate key；只要求整数，不查范围。
    private void AttachPreCount()
    {
        PreCountBox.TextChanged += (_, _) =>
        {
            if (_loading)
            {
                return;
            }

            var text = PreCountBox.Text ?? string.Empty;
            if (!TryParseInteger(text, out _))
            {
                Revert(PreCountBox);
                return;
            }

            _lastValidText[PreCountBox] = text;
            PreCount = text;
        };
    }

    private async Task<bool> ValidateAndNotifyAsync()
    {
        if (!TryParseInteger(PreCount, out var preCount))
        {
            preCount = 0;
        }

        if (preCount > 20)
        {
            await TkMessageBox.ShowAsync(
                this,
                "Please set the click counts to 20 or less.",
                "Error",
                "OK");
            return false;
        }

        if (preCount < 0)
        {
            await TkMessageBox.ShowAsync(
                this,
                "Please set the click counts to more than zero.",
                "Error",
                "OK");
            return false;
        }

        return true;
    }

    private void CaptureSnapshot()
    {
        _snapshotClickWav = ClickWav;
        _snapshotTempo = Tempo;
        _snapshotPreCount = PreCount;
        _snapshotMix = Mix;
    }

    private void Revert(TextBox box)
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
    }

    private void SetEntry(TextBox box, string value)
    {
        box.Text = value;
        _lastValidText[box] = value;
    }

    private static string DefaultClickWav()
        => Path.Combine(AppContext.BaseDirectory, "guideBGM", "click.wav");

    private static string NormalizeInteger(string? value, string fallback)
        => TryParseInteger(value, out _) ? value! : fallback;

    private static bool TryParseInteger(string? text, out long value)
    {
        value = 0;
        if (string.IsNullOrEmpty(text) || text.Trim().Length != text.Length)
        {
            return false;
        }

        return long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
    }

    private static string FormatTempoMSec(double value)
        => value.ToString("0.0###############", CultureInfo.InvariantCulture);

    private static string FormatMix(double value)
        => Math.Round(value, 1).ToString("0.0", CultureInfo.InvariantCulture);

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
/// “先行发声检查播放”的持久化内容（旧版 uttTiming(tempo/preCount/mix)）。
/// clickWav 是文件路径，按 B4 约定不落盘，仍由主窗口在会话内维护。
/// </summary>
internal sealed class UttTimingState
{
    public string Tempo { get; set; } = "100";

    public string PreCount { get; set; } = "3";

    public double Mix { get; set; } = 0.5;
}

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(UttTimingState))]
internal partial class UttTimingJsonContext : JsonSerializerContext
{
}

/// <summary>utttiming.json 的读写：文件缺失/损坏时返回 null（保留默认值），写盘失败不抛给 UI。</summary>
internal static class UttTimingStore
{
    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "setParam",
        "utttiming.json");

    public static UttTimingState? LoadOrNull(string? path = null)
    {
        path ??= DefaultPath;
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            return JsonSerializer.Deserialize(File.ReadAllText(path), UttTimingJsonContext.Default.UttTimingState);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException
                                       or NotSupportedException or System.Security.SecurityException)
        {
            return null;
        }
    }

    public static bool Save(UttTimingState state, string? path = null)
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

            File.WriteAllText(temp, JsonSerializer.Serialize(state, UttTimingJsonContext.Default.UttTimingState));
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
//   UttTimingWindow()
//   UttTimingWindow(string? clickWav, string? tempo, string? preCount, double mix)
// 需要主窗口提供的数据（globalVar.tcl:293-297）：
//   uttTiming(clickWav)="$topdir/guideBGM/click.wav"（默认取 AppContext.BaseDirectory/guideBGM/click.wav）、
//   uttTiming(tempo)="100"、uttTiming(preCount)="3"、uttTiming(mix)=0.5。
// 另有 v(sampleRate)=44100 与 uttTiming(clickSnd) 属于 doUttTimingSettings 的业务，不在窗口内。
// OK → 校验 preCount 在 0..20（>20 / <0 用 TkMessageBox 报 "Error" 并保持窗口），通过后
//      ShowDialog<bool> 返回 true；调用方随后执行 doUttTimingSettings（读 ClickWav / Tempo / PreCount / Mix）。
// Apply → 同样校验，通过后触发 ApplyRequested（不关窗、不刷新备份）。
// Cancel → 整体还原打开时的 ClickWav / Tempo / PreCount / Mix，返回 false；旧版不回滚 TempoMSec 显示。
// Escape / 标题栏 X → 只关窗，不回滚任何值。
