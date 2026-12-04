using System.Globalization;
using System.Text.RegularExpressions;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using SetParam.App.Localization;
using SetParam.App.Views;
using SetParam.Core.Audio;
using SetParam.Core.Settings;

namespace SetParam.App;

/// <summary>
/// 旧版 settings()（Tcl/Tk）对话框的 1:1 重写。
/// 布局、文案、默认值、OK/Apply/Cancel 行为见 docs/ui-spec/01-settings.md。
/// </summary>
public partial class SettingsWindow : Window
{
    // ---- Tcl 全局量（v / power / f0）中由本窗口编辑的部分 ----
    public int WaveScale { get; set; } = 32768;
    public int SampleRate { get; set; } = 44100;
    public string WavColor { get; set; } = "black";

    public string Cmap { get; set; } = "grey";
    public double TopFr { get; set; } = 8000;
    public double Brightness { get; set; }
    public double Contrast { get; set; }
    public int FftLen { get; set; } = 512;
    public double WinLen { get; set; } = 128;
    public double Preemph { get; set; } = 0.97;
    public string Window { get; set; } = "Hamming";

    public string PowColor { get; set; } = "blue";
    public double PowerFrameLength { get; set; } = 0.02;
    public double PowerPreemphasis { get; set; } = 0.97;
    public double PowerWindowLength { get; set; } = 0.01;
    public string PowerWindow { get; set; } = "Hanning";

    public string F0Color { get; set; } = "blue";
    public string F0Method { get; set; } = "ESPS";
    public double F0FrameLength { get; set; } = 0.01;
    public double F0WindowLength { get; set; } = 0.01;
    public double F0Max { get; set; } = 800;
    public double F0Min { get; set; } = 60;
    public string F0Unit { get; set; } = "semitone";
    public bool F0FixRange { get; set; } = true;

    public string F0ShowMaxTone { get; set; } = "B";
    public int F0ShowMaxOctave { get; set; } = 5;
    public int F0ShowMaxFreq { get; set; } = 988;

    public string F0ShowMinTone { get; set; } = "C";
    public int F0ShowMinOctave { get; set; } = 2;
    public int F0ShowMinFreq { get; set; } = 65;

    public bool F0ShowToneLine { get; set; }
    public string ToneLineColor { get; set; } = "#fffff0";

    public bool F0ShowTgtLine { get; set; }
    public string F0TgtTone { get; set; } = "C";
    public int F0TgtOctave { get; set; } = 2;
    public int F0TgtFreq { get; set; } = 65;
    public string TgtF0Color { get; set; } = "red";

    /// <summary>主窗口共享的设置对象；OK 时写回，Cancel 时恢复为进入窗口时的快照。</summary>
    public SetParamSettings Settings { get; private set; } = new();

    /// <summary>
    /// Apply 成功提交（内存 + 落盘）后触发。主窗口应订阅本事件立刻调用 ApplySettings()，
    /// 而不是只依赖 ShowDialog 返回值 —— 否则 Apply 对当前界面毫无效果。
    /// </summary>
    public event EventHandler? SettingsApplied;

    private static readonly string[] ToneNames =
        ["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"];

    private const int SinScaleMin = 2;
    private const int SinScaleMax = 5;

    private static readonly Regex IntegerShape = new(@"^\+?\d*$", RegexOptions.Compiled);
    private static readonly Regex DoubleShape =
        new(@"^(?:[-+]?(?:\d+(?:\.\d*)?|\.\d+)(?:[eE][-+]?\d*)?)?$", RegexOptions.Compiled);

    private readonly List<TextBox> _entries = [];
    private readonly List<ComboBox> _combos = [];
    private readonly List<CheckBox> _checks = [];
    private readonly List<Slider> _sliders = [];
    private readonly List<(Control Control, object? Value)> _uiState = [];
    private SetParamSettings _settingsBackup = new();

    private bool _loading;
    private double _topFreqMax = 22050;

    public SettingsWindow()
    {
        InitializeComponent();
        SetParam.App.Localization.LocalizationService.Apply(this);
        WireTonePreviewButtons();
        InitializeControlLists();
        WireEvents();
        InitializeWindow();
        CopySettings(Settings, _settingsBackup);
        CaptureUiState();
    }

    public SettingsWindow(SetParamSettings settings)
        : this()
    {
        ArgumentNullException.ThrowIfNull(settings);
        Settings = settings;
        ApplyModelToProperties(settings);
        InitializeWindow();
        CopySettings(settings, _settingsBackup);
        CaptureUiState();
    }

    // ---- 事件：OK / Apply / Cancel ----
    protected override void OnKeyDown(KeyEventArgs e)
    {
        // 旧版 Esc 只 destroy $swindow（不回滚）。但 Settings 是主窗口共享的同一对象，
        // Apply 过的值会残留，所以 Esc 走与 Cancel 完全相同的回滚路径。
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            CancelAndClose();
            return;
        }

        base.OnKeyDown(e);
    }

    private void OnOk(object? sender, RoutedEventArgs e)
    {
        if (!TryCommit(out var error))
        {
            _ = TkMessageBox.ShowAsync(this, error, LocalizationService.T("Error"));
            return;
        }

        Close(true);
    }

    private void OnApply(object? sender, RoutedEventArgs e)
    {
        if (!TryCommit(out var error))
        {
            _ = TkMessageBox.ShowAsync(this, error, LocalizationService.T("Error"));
            return;
        }

        if (!SettingsStore.TrySave(Settings))
        {
            // 写盘失败（目录只读/磁盘满/被杀软锁住）时明确提示，不假装已保存。
            _ = TkMessageBox.ShowAsync(this, LocalizationService.T("settings could not be saved"),
                LocalizationService.T("Error"));
            return;
        }

        // Apply 已提交：把快照推进到当前值，之后 Cancel / Esc 只回滚到上一次 Apply 的状态。
        CopySettings(Settings, _settingsBackup);
        CaptureUiState();
        SettingsApplied?.Invoke(this, EventArgs.Empty);
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => CancelAndClose();

    private void CancelAndClose()
    {
        RestoreUiState();
        CopySettings(_settingsBackup, Settings);
        Close(false);
    }

    // ---- 事件：颜色选择（TkColorDialog 对应 tk_chooseColor）----
    private async void OnChooseWavColor(object? sender, RoutedEventArgs e)
    {
        if (await TkColorDialog.ShowAsync(this, WavColor) is { } color)
        {
            WavColor = color;
            SetColorBox(WavColorSwatch, WavColorText, color);
        }
    }

    private async void OnChoosePowColor(object? sender, RoutedEventArgs e)
    {
        if (await TkColorDialog.ShowAsync(this, PowColor) is { } color)
        {
            PowColor = color;
            SetColorBox(PowColorSwatch, PowColorText, color);
        }
    }

    private async void OnChooseF0Color(object? sender, RoutedEventArgs e)
    {
        if (await TkColorDialog.ShowAsync(this, F0Color) is { } color)
        {
            F0Color = color;
            SetColorBox(F0ColorSwatch, F0ColorText, color);
        }
    }

    private async void OnChooseToneLineColor(object? sender, RoutedEventArgs e)
    {
        if (await TkColorDialog.ShowAsync(this, ToneLineColor) is { } color)
        {
            ToneLineColor = color;
            SetColorBox(ToneLineColorSwatch, ToneLineColorText, color);
        }
    }

    private async void OnChooseTgtF0Color(object? sender, RoutedEventArgs e)
    {
        if (await TkColorDialog.ShowAsync(this, TgtF0Color) is { } color)
        {
            TgtF0Color = color;
            SetColorBox(TgtF0ColorSwatch, TgtF0ColorText, color);
        }
    }

    // ---- 事件：Go（autoF0Settings）----
    private void OnGo(object? sender, RoutedEventArgs e)
    {
        CaptureFromUi();

        var target = ToneFrequency(F0TgtTone, F0TgtOctave);
        F0Max = (int)(target * 2.1);
        F0Min = target >= 260 ? (int)(target / 2.2) : 60;
        F0FixRange = true;

        var (maxTone, maxOctave) = CalcTone(F0TgtTone, F0TgtOctave, 2);
        if (maxOctave > SinScaleMax)
        {
            maxOctave = SinScaleMax;
            maxTone = ToneNames[^1];
        }

        var (minTone, minOctave) = CalcTone(F0TgtTone, F0TgtOctave, -2);
        if (minOctave < SinScaleMin)
        {
            minOctave = SinScaleMin;
            minTone = ToneNames[0];
        }

        F0ShowMaxTone = maxTone;
        F0ShowMaxOctave = maxOctave;
        F0ShowMinTone = minTone;
        F0ShowMinOctave = minOctave;
        F0ShowMaxFreq = ToneFrequency(maxTone, maxOctave);
        F0ShowMinFreq = ToneFrequency(minTone, minOctave);

        UpdateF0UiFromProperties();
    }

    // ---- 事件：三个 “Play” 试听按钮（旧版 playSin）----

    /// <summary>
    /// F0 区 / 目标音区的三个 Play 按钮在 XAML 里没有 x:Name（不能改 axaml），
    /// 按“标签所在 StackPanel 里的 Play 按钮”定位，避免依赖控件命名或视觉顺序猜测。
    /// </summary>
    private void WireTonePreviewButtons()
    {
        AttachPlayButton(F0ShowMaxFreqLabel, () => F0ShowMaxFreq);
        AttachPlayButton(F0ShowMinFreqLabel, () => F0ShowMinFreq);
        AttachPlayButton(F0TgtFreqLabel, () => F0TgtFreq);
    }

    private void AttachPlayButton(TextBlock label, Func<int> readFrequency)
    {
        if (label.Parent is not Panel panel)
        {
            return;
        }

        foreach (var child in panel.Children)
        {
            if (child is Button { Content: string text } button &&
                string.Equals(text, "Play", StringComparison.Ordinal))
            {
                button.Click += (_, _) => PlayToneTest(readFrequency());
                return;
            }
        }
    }

    /// <summary>旧版 playSin(freq, vol, length)：~0.4 秒正弦、音量 0.25、两端 10ms 淡入淡出。</summary>
    private static void PlayToneTest(int frequency)
    {
        if (frequency <= 0)
        {
            return;
        }

        _ = Task.Run(() =>
        {
            const int rate = 44100;
            const double seconds = 0.4;
            const double volume = 0.25;
            var frames = (int)(rate * seconds);
            var fadeFrames = Math.Max((int)(rate * 0.01), 1);
            var samples = new float[frames];
            for (var i = 0; i < frames; i++)
            {
                var envelope = Math.Min(1.0, Math.Min(i, frames - 1 - i) / (double)fadeFrames);
                samples[i] = (float)(Math.Sin(2 * Math.PI * frequency * i / rate) * 32767 * volume * envelope);
            }

            var wav = new WavData(rate, 1, frames, samples, WavEncoding.Lin16);
            AudioPlayback.Play(wav);
        });
    }

    // ---- 初始化 ----
    private void InitializeControlLists()
    {
        _entries.AddRange(
        [
            WaveScaleBox, SampleRateBox,
            TopFreqBox, BrightnessBox, ContrastBox, WinLenBox, PreEmphBox,
            PowerFrameLengthBox, PowerPreEmphBox, PowerWinLengthBox,
            F0FrameLengthBox, F0WinLengthBox, F0MaxBox, F0MinBox,
        ]);

        _combos.AddRange(
        [
            CmapCombo, FftLenCombo, WindowCombo, PowerWindowCombo,
            F0MethodCombo, F0UnitCombo,
            F0ShowMaxToneCombo, F0ShowMaxOctaveCombo,
            F0ShowMinToneCombo, F0ShowMinOctaveCombo,
            F0TgtToneCombo, F0TgtOctaveCombo,
        ]);

        _checks.AddRange([F0FixRangeCheck, F0ShowToneLineCheck, F0ShowTgtLineCheck]);
        _sliders.AddRange([TopFreqSlider, BrightnessSlider, ContrastSlider, WinLenSlider]);
    }

    private void WireEvents()
    {
        AttachNumber(WaveScaleBox, integer: true, min: 0, max: 32768, v => WaveScale = (int)v);
        AttachNumber(SampleRateBox, integer: true, min: 0, max: null, v => SampleRate = (int)v);

        AttachNumber(TopFreqBox, integer: false, min: null, max: null, v =>
        {
            TopFr = v;
            SyncSlider(TopFreqSlider, v);
        });
        AttachNumber(BrightnessBox, integer: false, min: null, max: null, v =>
        {
            Brightness = v;
            SyncSlider(BrightnessSlider, v);
        });
        AttachNumber(ContrastBox, integer: false, min: null, max: null, v =>
        {
            Contrast = v;
            SyncSlider(ContrastSlider, v);
        });
        AttachNumber(WinLenBox, integer: false, min: null, max: null, v =>
        {
            WinLen = v;
            SyncSlider(WinLenSlider, v);
        });
        AttachNumber(PreEmphBox, integer: false, min: null, max: null, v => Preemph = v);
        AttachNumber(PowerFrameLengthBox, integer: false, min: null, max: null, v => PowerFrameLength = v);
        AttachNumber(PowerPreEmphBox, integer: false, min: null, max: null, v => PowerPreemphasis = v);
        AttachNumber(PowerWinLengthBox, integer: false, min: null, max: null, v => PowerWindowLength = v);
        AttachNumber(F0FrameLengthBox, integer: false, min: null, max: null, v => F0FrameLength = v);
        AttachNumber(F0WinLengthBox, integer: false, min: null, max: null, v => F0WindowLength = v);
        AttachNumber(F0MaxBox, integer: false, min: null, max: null, v => F0Max = v);
        AttachNumber(F0MinBox, integer: false, min: null, max: null, v => F0Min = v);

        AttachSlider(TopFreqSlider, TopFreqBox, v => TopFr = v);
        AttachSlider(BrightnessSlider, BrightnessBox, v => Brightness = v);
        AttachSlider(ContrastSlider, ContrastBox, v => Contrast = v);
        AttachSlider(WinLenSlider, WinLenBox, v => WinLen = v);

        foreach (var combo in new[]
                 {
                     F0ShowMaxToneCombo, F0ShowMaxOctaveCombo,
                     F0ShowMinToneCombo, F0ShowMinOctaveCombo,
                     F0TgtToneCombo, F0TgtOctaveCombo,
                 })
        {
            combo.SelectionChanged += (_, _) =>
            {
                if (!_loading)
                {
                    UpdateToneFrequencyLabels();
                }
            };
        }
    }

    private void InitializeWindow()
    {
        _topFreqMax = Math.Max(SampleRate / 2.0, 0);
        TopFreqSlider.Minimum = 0;
        TopFreqSlider.Maximum = _topFreqMax;
        LoadFromState();
    }

    // ---- 属性 → 界面 ----
    private void LoadFromState()
    {
        _loading = true;
        try
        {
            SetEntry(WaveScaleBox, Invariant(WaveScale));
            SetEntry(SampleRateBox, Invariant(SampleRate));
            SetEntry(TopFreqBox, Invariant(TopFr));
            SetEntry(BrightnessBox, Invariant(Brightness));
            SetEntry(ContrastBox, Invariant(Contrast));
            SetEntry(WinLenBox, Invariant(WinLen));
            SetEntry(PreEmphBox, Invariant(Preemph));
            SetEntry(PowerFrameLengthBox, Invariant(PowerFrameLength));
            SetEntry(PowerPreEmphBox, Invariant(PowerPreemphasis));
            SetEntry(PowerWinLengthBox, Invariant(PowerWindowLength));
            SetEntry(F0FrameLengthBox, Invariant(F0FrameLength));
            SetEntry(F0WinLengthBox, Invariant(F0WindowLength));
            SetEntry(F0MaxBox, Invariant(F0Max));
            SetEntry(F0MinBox, Invariant(F0Min));

            TopFreqSlider.Value = Math.Clamp(TopFr, TopFreqSlider.Minimum, TopFreqSlider.Maximum);
            BrightnessSlider.Value = Math.Clamp(Brightness, BrightnessSlider.Minimum, BrightnessSlider.Maximum);
            ContrastSlider.Value = Math.Clamp(Contrast, ContrastSlider.Minimum, ContrastSlider.Maximum);
            WinLenSlider.Value = Math.Clamp(WinLen, WinLenSlider.Minimum, WinLenSlider.Maximum);

            SelectCombo(CmapCombo, Cmap);
            SelectCombo(FftLenCombo, Invariant(FftLen));
            SelectCombo(WindowCombo, Window);
            SelectCombo(PowerWindowCombo, PowerWindow);
            SelectCombo(F0MethodCombo, F0Method);
            SelectCombo(F0UnitCombo, F0Unit);
            SelectCombo(F0ShowMaxToneCombo, F0ShowMaxTone);
            SelectCombo(F0ShowMaxOctaveCombo, Invariant(F0ShowMaxOctave));
            SelectCombo(F0ShowMinToneCombo, F0ShowMinTone);
            SelectCombo(F0ShowMinOctaveCombo, Invariant(F0ShowMinOctave));
            SelectCombo(F0TgtToneCombo, F0TgtTone);
            SelectCombo(F0TgtOctaveCombo, Invariant(F0TgtOctave));

            F0FixRangeCheck.IsChecked = F0FixRange;
            F0ShowToneLineCheck.IsChecked = F0ShowToneLine;
            F0ShowTgtLineCheck.IsChecked = F0ShowTgtLine;

            SetColorBox(WavColorSwatch, WavColorText, WavColor);
            SetColorBox(PowColorSwatch, PowColorText, PowColor);
            SetColorBox(F0ColorSwatch, F0ColorText, F0Color);
            SetColorBox(ToneLineColorSwatch, ToneLineColorText, ToneLineColor);
            SetColorBox(TgtF0ColorSwatch, TgtF0ColorText, TgtF0Color);
        }
        finally
        {
            _loading = false;
        }

        UpdateToneFrequencyLabels();
    }

    // ---- 界面 → 属性 ----
    private void CaptureFromUi()
    {
        WaveScale = ParseInt(WaveScaleBox.Text, WaveScale);
        SampleRate = ParseInt(SampleRateBox.Text, SampleRate);
        TopFr = ParseDouble(TopFreqBox.Text, TopFr);
        Brightness = ParseDouble(BrightnessBox.Text, Brightness);
        Contrast = ParseDouble(ContrastBox.Text, Contrast);
        WinLen = ParseDouble(WinLenBox.Text, WinLen);
        Preemph = ParseDouble(PreEmphBox.Text, Preemph);
        PowerFrameLength = ParseDouble(PowerFrameLengthBox.Text, PowerFrameLength);
        PowerPreemphasis = ParseDouble(PowerPreEmphBox.Text, PowerPreemphasis);
        PowerWindowLength = ParseDouble(PowerWinLengthBox.Text, PowerWindowLength);
        F0FrameLength = ParseDouble(F0FrameLengthBox.Text, F0FrameLength);
        F0WindowLength = ParseDouble(F0WinLengthBox.Text, F0WindowLength);
        F0Max = ParseDouble(F0MaxBox.Text, F0Max);
        F0Min = ParseDouble(F0MinBox.Text, F0Min);

        Cmap = ComboText(CmapCombo);
        FftLen = ParseInt(ComboText(FftLenCombo), FftLen);
        Window = ComboText(WindowCombo);
        PowerWindow = ComboText(PowerWindowCombo);
        F0Method = ComboText(F0MethodCombo);
        F0Unit = ComboText(F0UnitCombo);

        F0ShowMaxTone = ComboText(F0ShowMaxToneCombo);
        F0ShowMaxOctave = ParseInt(ComboText(F0ShowMaxOctaveCombo), F0ShowMaxOctave);
        F0ShowMinTone = ComboText(F0ShowMinToneCombo);
        F0ShowMinOctave = ParseInt(ComboText(F0ShowMinOctaveCombo), F0ShowMinOctave);
        F0TgtTone = ComboText(F0TgtToneCombo);
        F0TgtOctave = ParseInt(ComboText(F0TgtOctaveCombo), F0TgtOctave);

        F0FixRange = F0FixRangeCheck.IsChecked == true;
        F0ShowToneLine = F0ShowToneLineCheck.IsChecked == true;
        F0ShowTgtLine = F0ShowTgtLineCheck.IsChecked == true;

        WavColor = WavColorText.Text ?? WavColor;
        PowColor = PowColorText.Text ?? PowColor;
        F0Color = F0ColorText.Text ?? F0Color;
        ToneLineColor = ToneLineColorText.Text ?? ToneLineColor;
        TgtF0Color = TgtF0ColorText.Text ?? TgtF0Color;
    }

    /// <summary>校验界面值并提交到 <see cref="Settings"/>；不合法时不改动任何设置。</summary>
    private bool TryCommit(out string error)
    {
        CaptureFromUi();
        if (!TryValidate(out error))
        {
            return false;
        }

        ComputeDerived();
        SyncSettings();
        return true;
    }

    /// <summary>
    /// Submit 前校验（旧版 setParam 各 -validatecommand 的合并 + 跨字段约束）。
    /// 不合法时返回具体是哪一项，调用方负责弹窗并且不关窗。
    /// </summary>
    private bool TryValidate(out string error)
    {
        // Waveform
        if (WaveScale is < 0 or > 32768)
        {
            error = "Waveform Scale must be between 0 and 32768.";
            return false;
        }

        if (SampleRate <= 0)
        {
            error = "Sample Rate must be greater than 0.";
            return false;
        }

        // Spectrum
        if (FftLen <= 0)
        {
            error = "FFT Length must be greater than 0.";
            return false;
        }

        if (!InRange(WinLen, 1, FftLen))
        {
            error = FormattableString.Invariant(
                $"Spectrum Window Length must be between 1 and the FFT Length ({FftLen}).");
            return false;
        }

        var topFrequencyLimit = SampleRate / 2.0;
        if (!double.IsFinite(TopFr) || TopFr <= 0 || TopFr > topFrequencyLimit)
        {
            error = FormattableString.Invariant(
                $"Top Frequency must be greater than 0 and not greater than {topFrequencyLimit:0.##########}.");
            return false;
        }

        if (!InRange(Preemph, 0, 1))
        {
            error = "Spectrum Pre-Emphasis must be between 0 and 1.";
            return false;
        }

        // F0
        if (!double.IsFinite(F0Min) || !double.IsFinite(F0Max) || F0Min < 0 || F0Min >= F0Max)
        {
            error = "F0 Min must be greater than or equal to 0 and less than F0 Max.";
            return false;
        }

        if (!IsPositive(F0FrameLength))
        {
            error = "F0 Frame Length must be greater than 0.";
            return false;
        }

        if (!IsPositive(F0WindowLength))
        {
            error = "F0 Window Length must be greater than 0.";
            return false;
        }

        // Power
        if (!IsPositive(PowerFrameLength))
        {
            error = "Power Frame Length must be greater than 0.";
            return false;
        }

        if (!IsPositive(PowerWindowLength))
        {
            error = "Power Window Length must be greater than 0.";
            return false;
        }

        if (!InRange(PowerPreemphasis, 0, 1))
        {
            error = "Power Pre-Emphasis must be between 0 and 1.";
            return false;
        }

        error = string.Empty;
        return true;
    }

    private void ComputeDerived()
    {
        F0TgtFreq = ToneFrequency(F0TgtTone, F0TgtOctave);
        F0ShowMaxFreq = ToneFrequency(F0ShowMaxTone, F0ShowMaxOctave);
        F0ShowMinFreq = ToneFrequency(F0ShowMinTone, F0ShowMinOctave);
    }

    private void SyncSettings()
    {
        Settings.Waveform.Scale = WaveScale;

        Settings.Spectrum.FftLength = FftLen;
        Settings.Spectrum.WindowLength = Math.Clamp(
            (int)Math.Round(WinLen, MidpointRounding.AwayFromZero), 1, Math.Max(FftLen, 1));
        Settings.Spectrum.Window = Window;
        Settings.Spectrum.TopFrequency = TopFr;
        Settings.Spectrum.PreEmphasis = Preemph;
        Settings.Spectrum.Brightness = Brightness;
        Settings.Spectrum.Contrast = Contrast;
        Settings.Spectrum.Colormap = Cmap;

        Settings.F0.Method = F0Method;
        Settings.F0.FrameSeconds = F0FrameLength;
        Settings.F0.WindowSeconds = F0WindowLength;
        Settings.F0.MinHz = F0Min;
        Settings.F0.MaxHz = F0Max;
        // 显示范围（Maximum/Minimum 音名）独立于分析范围，旧版存 f0(showMaxFreq/showMinFreq)。
        Settings.F0.ShowMinHz = F0ShowMinFreq;
        Settings.F0.ShowMaxHz = F0ShowMaxFreq;
        Settings.F0.FixRange = F0FixRange;
        Settings.F0.ShowToneLines = F0ShowToneLine;
        Settings.F0.ShowTargetLine = F0ShowTgtLine;
        Settings.F0.TargetHz = F0TgtFreq;
        Settings.F0.Unit = F0Unit;

        Settings.Power.FrameSeconds = PowerFrameLength;
        Settings.Power.WindowSeconds = PowerWindowLength;
        Settings.Power.PreEmphasis = PowerPreemphasis;
        Settings.Power.Window = PowerWindow;

        Settings.Appearance.WaveColor = WavColor;
        Settings.Appearance.PowerColor = PowColor;
        Settings.Appearance.F0Color = F0Color;
        Settings.Appearance.ToneLineColor = ToneLineColor;
        Settings.Appearance.TargetF0Color = TgtF0Color;
    }

    private void ApplyModelToProperties(SetParamSettings settings)
    {
        WaveScale = settings.Waveform.Scale;

        FftLen = settings.Spectrum.FftLength;
        WinLen = settings.Spectrum.WindowLength;
        Window = settings.Spectrum.Window;
        TopFr = settings.Spectrum.TopFrequency;
        Preemph = settings.Spectrum.PreEmphasis;
        Brightness = settings.Spectrum.Brightness;
        Contrast = settings.Spectrum.Contrast;
        Cmap = NormalizeCmap(settings.Spectrum.Colormap);

        F0Method = string.Equals(settings.F0.Method, "AMDF", StringComparison.OrdinalIgnoreCase)
            ? "AMDF"
            : "ESPS";
        F0FrameLength = settings.F0.FrameSeconds;
        F0WindowLength = settings.F0.WindowSeconds;
        F0Min = settings.F0.MinHz;
        F0Max = settings.F0.MaxHz;
        F0FixRange = settings.F0.FixRange;
        if (settings.F0.ShowMaxHz > 0)
        {
            (F0ShowMaxTone, F0ShowMaxOctave) = ToneFromFrequency(settings.F0.ShowMaxHz);
        }

        if (settings.F0.ShowMinHz > 0)
        {
            (F0ShowMinTone, F0ShowMinOctave) = ToneFromFrequency(settings.F0.ShowMinHz);
        }
        F0ShowToneLine = settings.F0.ShowToneLines;
        F0ShowTgtLine = settings.F0.ShowTargetLine;
        F0Unit = string.Equals(settings.F0.Unit, "Hz", StringComparison.OrdinalIgnoreCase)
            ? "Hz"
            : "semitone";

        var (tone, octave) = FindNearestTone(settings.F0.TargetHz);
        F0TgtTone = tone;
        F0TgtOctave = octave;

        F0ShowMaxFreq = ToneFrequency(F0ShowMaxTone, F0ShowMaxOctave);
        F0ShowMinFreq = ToneFrequency(F0ShowMinTone, F0ShowMinOctave);
        F0TgtFreq = ToneFrequency(F0TgtTone, F0TgtOctave);

        PowerFrameLength = settings.Power.FrameSeconds;
        PowerWindowLength = settings.Power.WindowSeconds;
        PowerPreemphasis = settings.Power.PreEmphasis;
        PowerWindow = settings.Power.Window;

        WavColor = settings.Appearance.WaveColor;
        PowColor = settings.Appearance.PowerColor;
        F0Color = settings.Appearance.F0Color;
        ToneLineColor = settings.Appearance.ToneLineColor;
        TgtF0Color = settings.Appearance.TargetF0Color;
    }

    // ---- Tk tone2freq / calcTone / autoF0Settings ----
    private static int ToneFrequency(string? tone, int octave)
    {
        var index = Array.IndexOf(ToneNames, tone ?? string.Empty);
        if (index < 0)
        {
            return 0;
        }

        return (int)(27.5 * Math.Pow(2, octave + (index - 9) / 12.0) + 0.5);
    }

    /// <summary>把频率换算成最接近的音名 + 八度（ToneFrequency 的逆运算）。</summary>
    private static (string Tone, int Octave) ToneFromFrequency(double hz)
    {
        if (hz <= 0)
        {
            return ("A", 4);
        }

        // 以 A4=440 为基准，半音索引 0..11 对应 A A# B C C# D D# E F F# G G#
        var semitone = 69 + (12 * Math.Log2(hz / 440d));
        var rounded = (int)Math.Round(semitone);
        var octave = (rounded / 12) - 1;
        var pitchClass = ((rounded % 12) + 12) % 12;
        string[] names = ["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"];
        return (names[pitchClass], octave);
    }

    private static (string Tone, int Octave) CalcTone(string tone, int octave, int add)
    {
        var index = Array.IndexOf(ToneNames, tone);
        if (index < 0)
        {
            index = 0;
        }

        var sequence = index + add;
        while (sequence >= ToneNames.Length)
        {
            octave++;
            sequence -= ToneNames.Length;
        }

        while (sequence < 0)
        {
            octave--;
            sequence += ToneNames.Length;
        }

        return (ToneNames[sequence], octave);
    }

    private static (string Tone, int Octave) FindNearestTone(double hz)
    {
        var bestTone = ToneNames[0];
        var bestOctave = SinScaleMin;
        var bestDistance = double.MaxValue;

        for (var octave = SinScaleMin; octave <= SinScaleMax; octave++)
        {
            for (var i = 0; i < ToneNames.Length; i++)
            {
                var distance = Math.Abs(ToneFrequency(ToneNames[i], octave) - hz);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    bestTone = ToneNames[i];
                    bestOctave = octave;
                }
            }
        }

        return (bestTone, bestOctave);
    }

    private void UpdateToneFrequencyLabels()
    {
        F0ShowMaxTone = ComboText(F0ShowMaxToneCombo);
        F0ShowMaxOctave = ParseInt(ComboText(F0ShowMaxOctaveCombo), F0ShowMaxOctave);
        F0ShowMaxFreq = ToneFrequency(F0ShowMaxTone, F0ShowMaxOctave);
        F0ShowMaxFreqLabel.Text = FreqText(F0ShowMaxFreq);

        F0ShowMinTone = ComboText(F0ShowMinToneCombo);
        F0ShowMinOctave = ParseInt(ComboText(F0ShowMinOctaveCombo), F0ShowMinOctave);
        F0ShowMinFreq = ToneFrequency(F0ShowMinTone, F0ShowMinOctave);
        F0ShowMinFreqLabel.Text = FreqText(F0ShowMinFreq);

        F0TgtTone = ComboText(F0TgtToneCombo);
        F0TgtOctave = ParseInt(ComboText(F0TgtOctaveCombo), F0TgtOctave);
        F0TgtFreq = ToneFrequency(F0TgtTone, F0TgtOctave);
        F0TgtFreqLabel.Text = FreqText(F0TgtFreq);
    }

    private void UpdateF0UiFromProperties()
    {
        _loading = true;
        try
        {
            SetEntry(F0MaxBox, Invariant(F0Max));
            SetEntry(F0MinBox, Invariant(F0Min));
            F0FixRangeCheck.IsChecked = F0FixRange;
            SelectCombo(F0ShowMaxToneCombo, F0ShowMaxTone);
            SelectCombo(F0ShowMaxOctaveCombo, Invariant(F0ShowMaxOctave));
            SelectCombo(F0ShowMinToneCombo, F0ShowMinTone);
            SelectCombo(F0ShowMinOctaveCombo, Invariant(F0ShowMinOctave));
        }
        finally
        {
            _loading = false;
        }

        UpdateToneFrequencyLabels();
    }

    // ---- 数值输入（Tk entry + -validate）----
    private void AttachNumber(TextBox box, bool integer, double? min, double? max, Action<double> apply)
    {
        box.TextChanged += (_, _) =>
        {
            if (_loading)
            {
                return;
            }

            var text = box.Text ?? string.Empty;
            if (!HasValidShape(text, integer) || !WithinRange(text, integer, min, max))
            {
                var last = box.Tag as string ?? string.Empty;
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

            box.Tag = text;
            if (TryParseNumber(text, integer, out var value))
            {
                apply(value);
            }
        };
    }

    private static bool HasValidShape(string text, bool integer)
        => (integer ? IntegerShape : DoubleShape).IsMatch(text);

    private static bool WithinRange(string text, bool integer, double? min, double? max)
    {
        if (min is null && max is null)
        {
            return true;
        }

        if (!TryParseNumber(text, integer, out var value))
        {
            return true; // 键入中间状态（空串 / "1e" 等）先放行
        }

        return (min is null || value >= min) && (max is null || value <= max);
    }

    private static bool TryParseNumber(string text, bool integer, out double value)
    {
        if (integer)
        {
            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var intValue))
            {
                value = intValue;
                return true;
            }
        }
        else if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var doubleValue))
        {
            value = doubleValue;
            return true;
        }

        value = 0;
        return false;
    }

    private void AttachSlider(Slider slider, TextBox box, Action<double> apply)
    {
        slider.ValueChanged += (_, e) =>
        {
            if (_loading)
            {
                return;
            }

            apply(e.NewValue);
            var text = Invariant(e.NewValue);
            if (box.Text != text)
            {
                box.Text = text;
                box.Tag = text;
            }
        };
    }

    private void SyncSlider(Slider slider, double value)
    {
        if (_loading)
        {
            return;
        }

        var clamped = Math.Clamp(value, slider.Minimum, slider.Maximum);
        if (Math.Abs(slider.Value - clamped) > 1e-9)
        {
            slider.Value = clamped;
        }
    }

    // ---- 状态快照（Cancel 用）----
    private void CaptureUiState()
    {
        _uiState.Clear();
        foreach (var entry in _entries)
        {
            _uiState.Add((entry, entry.Text));
        }

        foreach (var combo in _combos)
        {
            _uiState.Add((combo, combo.SelectedIndex));
        }

        foreach (var check in _checks)
        {
            _uiState.Add((check, check.IsChecked));
        }

        foreach (var slider in _sliders)
        {
            _uiState.Add((slider, slider.Value));
        }
    }

    private void RestoreUiState()
    {
        _loading = true;
        try
        {
            foreach (var (control, value) in _uiState)
            {
                switch (control)
                {
                    case TextBox textBox:
                        textBox.Text = value as string ?? string.Empty;
                        textBox.Tag = textBox.Text;
                        break;
                    case ComboBox comboBox:
                        comboBox.SelectedIndex = value is int index ? index : -1;
                        break;
                    case CheckBox checkBox:
                        checkBox.IsChecked = value as bool?;
                        break;
                    case Slider slider:
                        slider.Value = value is double sliderValue ? sliderValue : slider.Value;
                        break;
                }
            }
        }
        finally
        {
            _loading = false;
        }

        CaptureFromUi();
        ComputeDerived();
        UpdateToneFrequencyLabels();
    }

    /// <summary>
    /// 把 <paramref name="from"/> 的全部字段逐个复制到 <paramref name="to"/>。
    /// C# 没有 Clone，Cancel/Esc 的回滚完全依赖这里；新增设置项时必须同步补上，
    /// 否则 Apply 过的值会残留在共享的 Settings 对象里（旧版 bug）。
    /// </summary>
    private static void CopySettings(SetParamSettings from, SetParamSettings to)
    {
        to.Version = from.Version;

        to.Encoding.OpenMode = from.Encoding.OpenMode;
        to.Encoding.OpenCodePage = from.Encoding.OpenCodePage;
        to.Encoding.SaveMode = from.Encoding.SaveMode;
        to.Encoding.SaveCodePage = from.Encoding.SaveCodePage;
        to.Encoding.DefaultNewFileEncoding = from.Encoding.DefaultNewFileEncoding;

        to.Editing.IntegerMilliseconds = from.Editing.IntegerMilliseconds;

        to.Appearance.Language = from.Appearance.Language;
        to.Appearance.Theme = from.Appearance.Theme;
        to.Appearance.TableFontSize = from.Appearance.TableFontSize;
        to.Appearance.TableRowHeight = from.Appearance.TableRowHeight;
        to.Appearance.WaveColor = from.Appearance.WaveColor;
        to.Appearance.PowerColor = from.Appearance.PowerColor;
        to.Appearance.F0Color = from.Appearance.F0Color;
        to.Appearance.ToneLineColor = from.Appearance.ToneLineColor;
        to.Appearance.TargetF0Color = from.Appearance.TargetF0Color;

        to.Waveform.Scale = from.Waveform.Scale;

        to.Spectrum.FftLength = from.Spectrum.FftLength;
        to.Spectrum.WindowLength = from.Spectrum.WindowLength;
        to.Spectrum.Window = from.Spectrum.Window;
        to.Spectrum.TopFrequency = from.Spectrum.TopFrequency;
        to.Spectrum.PreEmphasis = from.Spectrum.PreEmphasis;
        to.Spectrum.Brightness = from.Spectrum.Brightness;
        to.Spectrum.Contrast = from.Spectrum.Contrast;
        to.Spectrum.Colormap = from.Spectrum.Colormap;

        to.F0.Method = from.F0.Method;
        to.F0.FrameSeconds = from.F0.FrameSeconds;
        to.F0.WindowSeconds = from.F0.WindowSeconds;
        to.F0.MinHz = from.F0.MinHz;
        to.F0.MaxHz = from.F0.MaxHz;
        to.F0.FixRange = from.F0.FixRange;
        to.F0.ShowToneLines = from.F0.ShowToneLines;
        to.F0.ShowTargetLine = from.F0.ShowTargetLine;
        to.F0.TargetHz = from.F0.TargetHz;
        to.F0.Unit = from.F0.Unit;

        to.Power.FrameSeconds = from.Power.FrameSeconds;
        to.Power.WindowSeconds = from.Power.WindowSeconds;
        to.Power.PreEmphasis = from.Power.PreEmphasis;
        to.Power.Window = from.Power.Window;
        to.Power.VLow = from.Power.VLow;
        to.Power.UttLow = from.Power.UttLow;
        to.Power.UttHigh = from.Power.UttHigh;
        to.Power.UttKeep = from.Power.UttKeep;

        CopyList(from.RecentFolders, to.RecentFolders);
        CopyList(from.RecentParentFolders, to.RecentParentFolders);
    }

    /// <summary>按值复制字符串列表（就地清空目标，避免两个 Settings 对象共享同一个 List 实例）。</summary>
    private static void CopyList(List<string>? from, List<string>? to)
    {
        if (from is null || to is null || ReferenceEquals(from, to))
        {
            return;
        }

        to.Clear();
        to.AddRange(from);
    }

    // ---- 小工具 ----
    private static string NormalizeCmap(string? cmap) => cmap?.ToLowerInvariant() switch
    {
        "color1" => "color1",
        "color2" => "color2",
        _ => "grey",
    };

    private static string ComboText(ComboBox combo)
        => (combo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? string.Empty;

    private static void SelectCombo(ComboBox combo, string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return;
        }

        foreach (var item in combo.Items)
        {
            if (item is ComboBoxItem comboItem &&
                string.Equals(comboItem.Content?.ToString(), value, StringComparison.OrdinalIgnoreCase))
            {
                combo.SelectedItem = comboItem;
                return;
            }
        }
    }

    private static void SetEntry(TextBox box, string text)
    {
        box.Text = text;
        box.Tag = text;
    }

    private static void SetColorBox(Border border, TextBlock text, string color)
    {
        text.Text = color;
        try
        {
            border.Background = Brush.Parse(color);
        }
        catch (FormatException)
        {
            border.Background = Brushes.Transparent;
        }
    }

    private static string Invariant(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static bool IsPositive(double value) => double.IsFinite(value) && value > 0;

    private static bool InRange(double value, double min, double max)
        => double.IsFinite(value) && value >= min && value <= max;

    private static string Invariant(double value) => value.ToString("0.##########", CultureInfo.InvariantCulture);

    private static string FreqText(int value) => value > 0 ? Invariant(value) : string.Empty;

    private static int ParseInt(string? text, int fallback)
        => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : fallback;

    private static double ParseDouble(string? text, double fallback)
        => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : fallback;
}

// INTEGRATION: 构造函数 SettingsWindow() / SettingsWindow(SetParamSettings settings)；
// 主窗口提供共享的 SetParamSettings（Waveform / Spectrum / F0），OK 时写回，Cancel 时恢复进入时的快照。
// OK/Apply 前会校验（F0 Min/Max、TopFrequency ≤ sampleRate/2、WindowLength ≤ FftLength、
// Power/Spectrum PreEmphasis ∈ [0,1]、Waveform.Scale ∈ [0,32768] 等），不合法只弹 TkMessageBox、不关窗、不改 Settings。
// Apply = Commit + SettingsStore.Save + SettingsApplied 事件（主窗口应订阅并调用 ApplySettings()，
// 否则 Apply 对当前界面仍无效果）；Apply 成功后回滚快照推进到当前值，Cancel/Esc 只回滚到上一次提交。
// Esc 与 Cancel 完全同路径（RestoreUiState + CopySettings），修复“Esc 后 Apply 值残留”。
// 其余旧版 Tcl 全局量（采样率、power、颜色、目标音、显示范围音名）通过本窗口 public 属性暴露：
// WaveScale/SampleRate/WavColor/Cmap/TopFr/Brightness/Contrast/FftLen/WinLen/Preemph/Window/
// PowColor/PowerFrameLength/PowerPreemphasis/PowerWindowLength/PowerWindow/
// F0Color/F0Method/F0FrameLength/F0WindowLength/F0Max/F0Min/F0Unit/F0FixRange/
// F0ShowMaxTone/F0ShowMaxOctave/F0ShowMaxFreq/F0ShowMinTone/F0ShowMinOctave/F0ShowMinFreq/
// F0ShowToneLine/ToneLineColor/F0ShowTgtLine/F0TgtTone/F0TgtOctave/F0TgtFreq/TgtF0Color。
