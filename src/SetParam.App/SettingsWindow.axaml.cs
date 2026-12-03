using System.Globalization;
using System.Text.RegularExpressions;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using SetParam.App.Views;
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
        // 旧版：bind $swindow <Escape> "destroy $swindow" —— 只关窗，不还原参数。
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close(false);
            return;
        }

        base.OnKeyDown(e);
    }

    private void OnOk(object? sender, RoutedEventArgs e)
    {
        Commit();
        Close(true);
    }

    private void OnApply(object? sender, RoutedEventArgs e) => Commit();

    private void OnCancel(object? sender, RoutedEventArgs e)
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

    private void Commit()
    {
        CaptureFromUi();
        ComputeDerived();
        SyncSettings();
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
        Settings.Spectrum.WindowLength = (int)Math.Round(WinLen);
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

    private static void CopySettings(SetParamSettings from, SetParamSettings to)
    {
        to.Version = from.Version;

        to.Encoding.OpenMode = from.Encoding.OpenMode;
        to.Encoding.OpenCodePage = from.Encoding.OpenCodePage;
        to.Encoding.SaveMode = from.Encoding.SaveMode;
        to.Encoding.SaveCodePage = from.Encoding.SaveCodePage;
        to.Encoding.DefaultNewFileEncoding = from.Encoding.DefaultNewFileEncoding;

        to.Editing.IntegerMilliseconds = from.Editing.IntegerMilliseconds;

        to.Appearance.Theme = from.Appearance.Theme;
        to.Appearance.Language = from.Appearance.Language;
        to.Appearance.TableFontSize = from.Appearance.TableFontSize;
        to.Appearance.TableRowHeight = from.Appearance.TableRowHeight;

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
        to.F0.MinHz = from.F0.MinHz;
        to.F0.MaxHz = from.F0.MaxHz;
        to.F0.FixRange = from.F0.FixRange;
        to.F0.ShowToneLines = from.F0.ShowToneLines;
        to.F0.ShowTargetLine = from.F0.ShowTargetLine;
        to.F0.TargetHz = from.F0.TargetHz;
        to.F0.Unit = from.F0.Unit;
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

    private static string Invariant(double value) => value.ToString("0.##########", CultureInfo.InvariantCulture);

    private static string FreqText(int value) => value > 0 ? Invariant(value) : string.Empty;

    private static int ParseInt(string? text, int fallback)
        => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : fallback;

    private static double ParseDouble(string? text, double fallback)
        => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : fallback;
}

// INTEGRATION: 构造函数 SettingsWindow() / SettingsWindow(SetParamSettings settings)；
// 主窗口提供共享的 SetParamSettings（Waveform / Spectrum / F0），OK 时写回，Cancel 时恢复进入时的快照。
// 其余旧版 Tcl 全局量（采样率、power、颜色、目标音、显示范围音名）通过本窗口 public 属性暴露：
// WaveScale/SampleRate/WavColor/Cmap/TopFr/Brightness/Contrast/FftLen/WinLen/Preemph/Window/
// PowColor/PowerFrameLength/PowerPreemphasis/PowerWindowLength/PowerWindow/
// F0Color/F0Method/F0FrameLength/F0WindowLength/F0Max/F0Min/F0Unit/F0FixRange/
// F0ShowMaxTone/F0ShowMaxOctave/F0ShowMaxFreq/F0ShowMinTone/F0ShowMinOctave/F0ShowMinFreq/
// F0ShowToneLine/ToneLineColor/F0ShowTgtLine/F0TgtTone/F0TgtOctave/F0TgtFreq/TgtF0Color。
