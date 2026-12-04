using System.Globalization;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace SetParam.App.Views;

/// <summary>
/// 鏃х増 ioSettings 鐨?.iosettings锛坧roc-setParam.tcl:5058-5176锛夈€?/// 7 涓緭鍏?璁惧琛?+ OK/Apply/Cancel + 4 琛岀孩鑹茶鏄庯紝鍏ㄩ儴鎸?pack -anchor w 宸﹀榻愬爢鍙犮€?/// OK 鍐欏洖骞跺叧闂紱Apply 鍐欏洖浣嗕笉鍏抽棴锛坉ev_bk 鍩虹嚎鏇存柊锛夛紱Cancel 鎭㈠ dev_bk 骞跺啓鍥炴棫鍊硷紱
/// Escape / 鍏抽棴鎸夐挳鍙攢姣侊紙涓嶅啓鍥炪€佷笉鍥炴粴锛屾棫鐗?textvar 宸插疄鏃舵敼鍐?dev(...)锛夈€?/// </summary>
public partial class IoWindow : Window
{
    private readonly string[] _inputDevices;
    private readonly string[] _outputDevices;

    private Snapshot _initial;

    private string _inputDevice;
    private string _outputDevice;

    private bool _loading = true;

    public IoWindow()
        : this(null, null, null, null, null, null, null, null, null)
    {
    }

    public IoWindow(
        IReadOnlyList<string>? inputDevices = null,
        IReadOnlyList<string>? outputDevices = null,
        string? inputDevice = null,
        string? outputDevice = null,
        string? inputGain = null,
        string? outputGain = null,
        string? latency = null,
        string? sndBuffer = null,
        string? bgmBuffer = null)
    {
        InitializeComponent();
        SetParam.App.Localization.LocalizationService.Apply(this);

        _inputDevices = inputDevices?.ToArray() ?? [];
        _outputDevices = outputDevices?.ToArray() ?? [];

        // 鍚姩鏃?audioSettings 鎶?dev(in)/dev(out) 缃负璁惧鍒楄〃绗?0 椤癸紙SRC:4950-4951锛夈€?
        _inputDevice = inputDevice ?? _inputDevices.FirstOrDefault() ?? string.Empty;
        _outputDevice = outputDevice ?? _outputDevices.FirstOrDefault() ?? string.Empty;

        InputDeviceCombo.ItemsSource = _inputDevices;
        OutputDeviceCombo.ItemsSource = _outputDevices;

        _loading = true;
        try
        {
            SelectDevice(InputDeviceCombo, _inputDevice, _inputDevices);
            SelectDevice(OutputDeviceCombo, _outputDevice, _outputDevices);

            SetNumber(InGainBox, inputGain);
            SetNumber(OutGainBox, outputGain);
            SetNumber(LatencyBox, latency);
            SetNumber(SndBufferBox, sndBuffer);
            SetNumber(BgmBufferBox, bgmBuffer);

            SetSlider(InGainSlider, InGainBox.Text);
            SetSlider(OutGainSlider, OutGainBox.Text);
        }
        finally
        {
            _loading = false;
        }

        AttachNumber(InGainBox, InGainSlider);
        AttachNumber(OutGainBox, OutGainSlider);
        AttachNumber(LatencyBox, null);
        AttachNumber(SndBufferBox, null);
        AttachNumber(BgmBufferBox, null);

        AttachSlider(InGainSlider, InGainBox);
        AttachSlider(OutGainSlider, OutGainBox);

        InputDeviceCombo.SelectionChanged += (_, _) =>
        {
            if (!_loading && InputDeviceCombo.SelectedItem is string device)
            {
                _inputDevice = device;
            }
        };

        OutputDeviceCombo.SelectionChanged += (_, _) =>
        {
            if (!_loading && OutputDeviceCombo.SelectedItem is string device)
            {
                _outputDevice = device;
            }
        };

        _initial = CaptureSnapshot();
    }

    /// <summary>杈撳叆璁惧鍚嶏紙dev(in)锛宒evList 鐨?UTF-8 鏄剧ず涓诧級銆?/summary>
    public string InputDevice => _inputDevice;

    /// <summary>杈撳嚭璁惧鍚嶏紙dev(out)锛夈€?/summary>
    public string OutputDevice => _outputDevice;

    /// <summary>杈撳叆澧炵泭锛坉ev(ingain)锛屽師濮嬫枃鏈紱鏃х増鏃?min/max 閽冲埗锛夈€?/summary>
    public string InputGain => InGainBox.Text ?? "0";

    /// <summary>杈撳嚭澧炵泭锛坉ev(outgain)锛屽師濮嬫枃鏈級銆?/summary>
    public string OutputGain => OutGainBox.Text ?? "0";

    /// <summary>鎾斁寤惰繜锛坉ev(latency)锛宮sec锛屽師濮嬫枃鏈級銆?/summary>
    public string Latency => LatencyBox.Text ?? "0";

    /// <summary>褰曢煶缂撳啿澶у皬锛坉ev(sndBuffer)锛宻ample锛屽師濮嬫枃鏈級銆?/summary>
    public string SndBuffer => SndBufferBox.Text ?? "0";

    /// <summary>鎸囧崡 BGM 缂撳啿澶у皬锛坉ev(bgmBuffer)锛宻ample锛屽師濮嬫枃鏈級銆?/summary>
    public string BgmBuffer => BgmBufferBox.Text ?? "0";

    /// <summary>Apply锛氭棫鐗堜細绔嬪埢 setIODevice 骞跺埛鏂?dev_bk 鍩虹嚎锛岀獥鍙ｄ笉鍏抽棴銆?/summary>
    public event EventHandler? Applied;

    /// <summary>Close(false) 鏄惁鏉ヨ嚜 Cancel 鎸夐挳锛泃rue 琛ㄧず灞炴€у凡鍥炴粴鍒拌繘鍏ュ€硷紝璋冪敤鏂瑰簲鎸夋棫鍊奸噸鏂?setIODevice銆?/summary>
    public bool RestoredOnClose { get; private set; }

    // SRC:5149-5152 OK锛歴etIODevice + destroy銆?
    private void OnOk(object? sender, RoutedEventArgs e) => Close(true);

    // SRC:5153-5156 Apply锛歴etIODevice + array set dev_bk [array get dev]锛堜笉鍏崇獥锛夈€?
    private void OnApply(object? sender, RoutedEventArgs e)
    {
        Applied?.Invoke(this, EventArgs.Empty);
        _initial = CaptureSnapshot();
    }

    // SRC:5157-5161 Cancel锛歛rray set dev [array get dev_bk] + setIODevice + destroy銆?
    private void OnCancel(object? sender, RoutedEventArgs e)
    {
        RestoreSnapshot();
        RestoredOnClose = true;
        Close(false);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        // SRC:5064 bind $ioswindow <Escape> "destroy $ioswindow"锛氫笉鍐欏洖銆佷笉鍥炴粴銆?
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close(false);
            return;
        }

        base.OnKeyDown(e);
    }

    private Snapshot CaptureSnapshot() => new(
        InputDevice, OutputDevice, InputGain, OutputGain, Latency, SndBuffer, BgmBuffer);

    private void RestoreSnapshot()
    {
        _loading = true;
        try
        {
            _inputDevice = _initial.InputDevice;
            _outputDevice = _initial.OutputDevice;
            SelectDevice(InputDeviceCombo, _inputDevice, _inputDevices);
            SelectDevice(OutputDeviceCombo, _outputDevice, _outputDevices);

            SetNumber(InGainBox, _initial.InputGain);
            SetNumber(OutGainBox, _initial.OutputGain);
            SetNumber(LatencyBox, _initial.Latency);
            SetNumber(SndBufferBox, _initial.SndBuffer);
            SetNumber(BgmBufferBox, _initial.BgmBuffer);

            SetSlider(InGainSlider, InGainBox.Text);
            SetSlider(OutGainSlider, OutGainBox.Text);
        }
        finally
        {
            _loading = false;
        }
    }

    private static void SelectDevice(ComboBox combo, string device, string[] devices)
    {
        combo.SelectedItem = devices.Contains(device) ? device : null;
    }

    private static void SetNumber(TextBox box, string? value)
    {
        var text = IsDoubleText(value) ? value! : "0";
        box.Text = text;
        box.Tag = text;
        box.CaretIndex = text.Length;
    }

    private static void SetSlider(Slider slider, string? text)
    {
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            value = 0;
        }

        slider.Value = Math.Clamp(value, slider.Minimum, slider.Maximum);
    }

    // SRC:5108/5117/5126/5134/5142锛氭墍鏈?entry 鍧?-validate key -vcmd {isDouble %P}銆?
    private void AttachNumber(TextBox box, Slider? slider)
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
                RevertToLastValid(box);
                return;
            }

            box.Tag = text;
            if (slider is null)
            {
                return;
            }

            if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            {
                _loading = true;
                try
                {
                    slider.Value = Math.Clamp(value, slider.Minimum, slider.Maximum);
                }
                finally
                {
                    _loading = false;
                }
            }
        };
    }

    // entry 涓?scale 鍏变韩鍚屼竴鍙橀噺锛氭粦鍧楃Щ鍔ㄦ椂鍚屾鍒锋柊 entry 鏂囨湰銆?
    private void AttachSlider(Slider slider, TextBox box)
    {
        slider.ValueChanged += (_, e) =>
        {
            if (_loading)
            {
                return;
            }

            var text = FormatNumber(e.NewValue);
            _loading = true;
            try
            {
                box.Text = text;
                box.Tag = text;
                box.CaretIndex = text.Length;
            }
            finally
            {
                _loading = false;
            }
        };
    }

    private static void RevertToLastValid(TextBox box)
    {
        var last = box.Tag as string is { Length: > 0 } tag ? tag : "0";
        if ((box.Text ?? string.Empty) == last)
        {
            return;
        }

        box.Text = last;
        box.CaretIndex = last.Length;
    }

    private static bool IsDoubleText(string? text)
    {
        if (string.IsNullOrEmpty(text) || text.Trim().Length != text.Length)
        {
            return false;
        }

        // "NaN" / "Infinity" / 溢出的 "1e999" 都能被 TryParse 接受，但不是可用数值。
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            && double.IsFinite(value);
    }

    private static string FormatNumber(double value)
        => value.ToString("0.##", CultureInfo.InvariantCulture);

    private readonly record struct Snapshot(
        string InputDevice,
        string OutputDevice,
        string InputGain,
        string OutputGain,
        string Latency,
        string SndBuffer,
        string BgmBuffer);
}

// INTEGRATION: 鏋勯€犲嚱鏁扮鍚?//   IoWindow(
//       IReadOnlyList<string>? inputDevices = null,
//       IReadOnlyList<string>? outputDevices = null,
//       string? inputDevice = null,
//       string? outputDevice = null,
//       string? inputGain = null,
//       string? outputGain = null,
//       string? latency = null,
//       string? sndBuffer = null,
//       string? bgmBuffer = null)
// 闇€瑕佷富绐楀彛鎻愪緵鐨勬暟鎹?
//   inputDevices/outputDevices = [snack::audio inputDevices/outputDevices] 缁?encoding convertfrom 鐨勬樉绀轰覆锛?//   inputDevice/outputDevice  = dev(in)/dev(out)锛堝惎鍔ㄦ椂涓鸿澶囧垪琛ㄧ 0 椤癸級锛?//   inputGain = snack::audio record_gain銆乷utputGain = play_gain銆乴atency = playLatency銆?//   sndBuffer = [snd cget -buffersize]銆乥gmBuffer = [bgm cget -buffersize]锛圫RC:5067-5071 姣忔鎵撳紑鍒锋柊锛夈€?// 浜や簰:
//   OK     鈫?杩斿洖 true锛岃鍙?7 涓睘鎬ц皟鐢?setIODevice锛堟棫鐗堥殢鍚?destroy锛屽垹闄?dev_bk 涓嶆洿鏂帮級锛?//   Apply  鈫?瑙﹀彂 Applied 浜嬩欢锛堢獥鍙ｄ笉鍏抽棴锛夛紝璋冪敤鏂瑰湪璇ヤ簨浠堕噷璋冪敤 setIODevice锛汚pply 鍚庡熀绾垮凡鏇存柊锛?//   Cancel 鈫?杩斿洖 false锛孯estoredOnClose=true锛屽睘鎬у凡鍥炴粴鍒拌繘鍏ュ€硷紝璋冪敤鏂逛粛闇€璋冪敤 setIODevice 鎶婃棫鍊煎啓鍥炶澶囷紱
//   Escape / 鍏抽棴鎸夐挳 鈫?杩斿洖 false锛孯estoredOnClose=false锛屼笉鍐欏洖銆佷笉鍥炴粴锛堝睘鎬т繚鐣欏綋鍓嶇晫闈㈠€硷級銆?// 鍐欏洖璁惧鏃跺繀椤荤敤鍘熷缂栫爜鐨勮澶囧悕瀛楄妭涓诧紙SRC:4965-4979锛夛紱鏈獥鍙ｉ噷鐨?InputDevice/OutputDevice 鍙槸鏄剧ず鐢?UTF-8 涓层€?
