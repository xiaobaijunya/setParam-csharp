using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace SetParam.App.Views;

/// <summary>estimateParam 窗口的两个 Apply 按钮（旧版都是「先 destroy 窗口再执行」）。</summary>
public enum EstimateParamAction
{
    None = 0,
    ApplyAll = 1,
    ApplySelected = 2,
}

/// <summary>
/// 旧版 estimateParam 的 .epwindow（proc-setParam.tcl:5712-6018）。
/// 尺寸完全由 grid 请求尺寸决定（Tk 没有 wm geometry / resizable 0 0），
/// 所有 entry 都直接写 Tcl 全局数组 estimate(...) / power(...)；本重写用同名 public 属性承接。
/// 校验规则照抄每个 entry 的 -validatecommand；第 0 行/第 17-19 行的 6 个复选框没有文字，
/// 文字由紧邻的 flat button 承担，两者共享同一个变量。
/// </summary>
public partial class EstimateParamWindow : Window
{
    // ---- 文案表里的两组默认串（不修正原文）----

    /// <summary>estimate(hpfPattern) 的启动默认（globalVar.tcl:338，末段是单字母缩写）。</summary>
    public const string DefaultHpfPattern =
        "が ぎ ぐ げ ご な に ぬ ね の ば び ぶ べ ぼ ヴ ま み む め も や ゆ よ ら り る れ ろ g n b v m y r";

    /// <summary>estimate(lpfPattern) 的启动默认（globalVar.tcl:339）。</summary>
    public const string DefaultLpfPattern = "ざ じ ず ぜ ぞ だ ぢ づ で ど z j d";

    /// <summary>Reset to Default Setting 写入的 estimate(hpfPattern)（defaultEstimateParam:5463，全拼）。</summary>
    public const string ResetHpfPattern =
        "が ぎ ぐ げ ご な に ぬ ね の ば び ぶ べ ぼ ヴ ま み む め も や ゆ よ ら り る れ ろ ga gi gu ge go na ni nu ne no ba bi bu be bo vu ma mi mu me mo ya yu yo ra ri ru re ro";

    /// <summary>Reset to Default Setting 写入的 estimate(lpfPattern)（defaultEstimateParam:5465，全拼，重复 do 是原文）。</summary>
    public const string ResetLpfPattern =
        "ざ じ ず ぜ ぞ だ ぢ づ で ど za ji zi zu ze do da di dzu de do";

    public const string DefaultWindowType = "Hanning";

    // ---- 与 Tk 全局变量一一对应的 public 属性（数值一律按 Tcl 的字符串形态保存）----

    /// <summary>estimate(frameLength)，默认 "0.002"。</summary>
    public string FrameLength { get; set; } = "0.002";

    /// <summary>power(preemphasis)，默认 "0.97"。</summary>
    public string PreEmphasis { get; set; } = "0.97";

    /// <summary>power(windowLength)，默认 "0.01"。</summary>
    public string WindowLength { get; set; } = "0.01";

    /// <summary>power(window)，枚举 Hamming / Hanning / Bartlett / Blackman / Rectangle，默认 "Hanning"。</summary>
    public string WindowType { get; set; } = DefaultWindowType;

    /// <summary>estimate(hpfPattern)。</summary>
    public string HpfPattern { get; set; } = DefaultHpfPattern;

    /// <summary>estimate(lpfPattern)。</summary>
    public string LpfPattern { get; set; } = DefaultLpfPattern;

    /// <summary>power(uttHigh)（界面标签写 "(db)"），默认 "28"。</summary>
    public string UttHigh { get; set; } = "28";

    /// <summary>power(uttLengthSec)，默认 "0.05"。</summary>
    public string UttLengthSec { get; set; } = "0.05";

    /// <summary>power(uttLength)：只作为 "(sec) = N (sample)" 里的 N 显示，默认 2。</summary>
    public int UttLengthSamples { get; set; } = 2;

    /// <summary>power(uttKeep)，默认 "5"。</summary>
    public string UttKeep { get; set; } = "5";

    /// <summary>power(uttLow)，默认 "28"。</summary>
    public string UttLow { get; set; } = "28";

    /// <summary>power(vLow)，默认 "40"。</summary>
    public string VLow { get; set; } = "40";

    /// <summary>power(silLengthSec)，默认 "0.0"（globalVar.tcl:118 的值，Tk 原样显示 0.0）。</summary>
    public string SilLengthSec { get; set; } = "0.0";

    /// <summary>power(silLength)：只作显示，默认 0（用 power(frameLength)=0.02 算出来的旧值）。</summary>
    public int SilLengthSamples { get; set; }

    /// <summary>estimate(minC)，默认 "0.001"。</summary>
    public string MinConsonant { get; set; } = "0.001";

    /// <summary>estimate(ovl)，默认 "0.4"。</summary>
    public string OvlRatio { get; set; } = "0.4";

    /// <summary>estimate(S) / estimate(E) / estimate(C) / estimate(P) / estimate(O)：0 或 1，默认全 1。</summary>
    public int EstimateS { get; set; } = 1;

    public int EstimateE { get; set; } = 1;

    public int EstimateC { get; set; } = 1;

    public int EstimateP { get; set; } = 1;

    public int EstimateO { get; set; } = 1;

    /// <summary>estimate(preEstimateParam)：1 时 5 个固定值 entry 变灰（toggleEstimateParam:5695）。</summary>
    public int PreEstimateParam { get; set; } = 1;

    /// <summary>sv(appname)：等于 "OREMO" 时 "Apply to Selected WAV Files" 根本不存在（:6003）。</summary>
    public string AppName { get; set; } = "setParam";

    /// <summary>estimateParam 的 undo 参数：0 = 启动时自动执行模式，"Apply to Selected" 变灰（:6007-6008）。</summary>
    public int Undo { get; set; } = 1;

    /// <summary>用户最后点的 Apply 是哪一个；两个 Apply 都会关闭窗口（旧版 destroy）。</summary>
    public EstimateParamAction Action { get; private set; }

    /// <summary>sv(appname) == "OREMO"（Tcl 是区分大小写的字符串比较）。</summary>
    public bool IsOremo => string.Equals(AppName, "OREMO", StringComparison.Ordinal);

    /// <summary>.bop 的 Edit：旧版 execExternal 打开 $topdir/estimate-ovlPattern.txt，由调用方接管。</summary>
    public event EventHandler? EditOvlPatternRequested;

    private readonly Dictionary<TextBox, string> _lastValidText = [];
    private readonly EstimateParamState? _persisted;
    private EstimateParamSnapshot? _snapshot;
    private bool _loading;
    private bool _resultAssigned;

    public EstimateParamWindow()
        : this(1)
    {
    }

    public EstimateParamWindow(int undo)
    {
        // B4：先加载上次保存的工具设置，控件初始化后回填（文件缺失/损坏时静默用默认值）。
        _persisted = EstimateParamStore.LoadOrNull();
        InitializeComponent();
        SetParam.App.Localization.LocalizationService.Apply(this);
        Undo = undo == 0 ? 0 : 1;
        ApplyStateToProperties(_persisted);
        WireEvents();
        ApplyPropertiesToUi();

        // 进入窗口时的值（调用方可能在构造后才改 public 属性，所以等到真正打开再快照）。
        // 持久化值在 Opened 再回填一次，确保它优先于调用方传入的默认值。
        Opened += (_, _) =>
        {
            ApplyStateToProperties(_persisted);
            ApplyPropertiesToUi();
            _snapshot ??= CaptureState();
        };
    }

    /// <summary>把当前 public 属性重新灌入界面（属性在构造后修改时，在 ShowDialog 前调用）。</summary>
    public void ApplyPropertiesToUi()
    {
        _loading = true;
        try
        {
            SetEntry(FrameLengthBox, FrameLength);
            SetEntry(PreEmphasisBox, PreEmphasis);
            SetEntry(WindowLengthBox, WindowLength);
            SelectWindowType(WindowType);
            SetEntry(HpfBox, HpfPattern);
            SetEntry(LpfBox, LpfPattern);
            SetEntry(UttHighBox, UttHigh);
            SetEntry(UttLengthSecBox, UttLengthSec);
            SetEntry(UttKeepBox, UttKeep);
            SetEntry(UttLowBox, UttLow);
            SetEntry(VLowBox, VLow);
            SetEntry(SilLengthSecBox, SilLengthSec);
            SetEntry(MinConsonantBox, MinConsonant);
            SetEntry(OvlRatioBox, OvlRatio);

            PreEstimateCheck.IsChecked = PreEstimateParam != 0;
            SCheck.IsChecked = EstimateS != 0;
            OCheck.IsChecked = EstimateO != 0;
            PCheck.IsChecked = EstimateP != 0;
            CCheck.IsChecked = EstimateC != 0;
            ECheck.IsChecked = EstimateE != 0;
        }
        finally
        {
            _loading = false;
        }

        // toggleEstimateParam $estimate(preEstimateParam)（:6017）：启动默认 1，所以这 5 个一打开就是灰的。
        UpdateTargetEntryState();
        UpdateSampleLabels();
        UpdateActionButtons();
    }

    // ---- 事件 ----
    protected override void OnKeyDown(KeyEventArgs e)
    {
        // bind $epwindow <Escape> "destroy $epwindow"：只关窗，不执行推定。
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
        // 标题栏 X = Tk 的 destroy；本重写统一按 Cancel 处理（恢复进入时值）。
        if (!_resultAssigned && _snapshot is { } snapshot)
        {
            _resultAssigned = true;
            RestoreState(snapshot);
        }

        // 关闭时把当前控件值落盘（Cancel 时保存的是进入窗口时的值，等价于文件内容不变）。
        EstimateParamStore.Save(new EstimateParamState
        {
            FrameLength = FrameLength,
            PreEmphasis = PreEmphasis,
            WindowLength = WindowLength,
            WindowType = WindowType,
            HpfPattern = HpfPattern,
            LpfPattern = LpfPattern,
            UttHigh = UttHigh,
            UttLengthSec = UttLengthSec,
            UttKeep = UttKeep,
            UttLow = UttLow,
            VLow = VLow,
            SilLengthSec = SilLengthSec,
            MinConsonant = MinConsonant,
            OvlRatio = OvlRatio,
            EstimateS = EstimateS,
            EstimateE = EstimateE,
            EstimateC = EstimateC,
            EstimateP = EstimateP,
            EstimateO = EstimateO,
            PreEstimateParam = PreEstimateParam,
        });

        base.OnClosing(e);
    }

    /// <summary>
    /// 把持久化的设置灌入 public 属性；非法/越界值保留当前默认值。
    /// 采样数（uttLength/silLength）是派生值，按当前帧长重新计算，不落盘。
    /// </summary>
    private void ApplyStateToProperties(EstimateParamState? state)
    {
        if (state is null)
        {
            return;
        }

        if (IsDoubleText(state.FrameLength) && ParseDouble(state.FrameLength) > 0)
        {
            FrameLength = state.FrameLength;
        }

        if (IsDoubleText(state.PreEmphasis))
        {
            PreEmphasis = state.PreEmphasis;
        }

        if (IsDoubleText(state.WindowLength))
        {
            WindowLength = state.WindowLength;
        }

        if (state.WindowType is "Hamming" or "Hanning" or "Bartlett" or "Blackman" or "Rectangle")
        {
            WindowType = state.WindowType;
        }

        HpfPattern = state.HpfPattern ?? HpfPattern;
        LpfPattern = state.LpfPattern ?? LpfPattern;

        if (IsDoubleText(state.UttHigh))
        {
            UttHigh = state.UttHigh;
        }

        if (IsDoubleText(state.UttLengthSec) && Sec2Samp(state.UttLengthSec, FrameLength) >= 0)
        {
            UttLengthSec = state.UttLengthSec;
        }

        if (IsDoubleText(state.UttKeep))
        {
            UttKeep = state.UttKeep;
        }

        if (IsDoubleText(state.UttLow))
        {
            UttLow = state.UttLow;
        }

        if (IsDoubleText(state.VLow))
        {
            VLow = state.VLow;
        }

        if (IsDoubleText(state.SilLengthSec) && Sec2Samp(state.SilLengthSec, FrameLength) >= 0)
        {
            SilLengthSec = state.SilLengthSec;
        }

        if (IsDoubleText(state.MinConsonant))
        {
            MinConsonant = state.MinConsonant;
        }

        if (IsDoubleText(state.OvlRatio))
        {
            OvlRatio = state.OvlRatio;
        }

        EstimateS = state.EstimateS != 0 ? 1 : 0;
        EstimateE = state.EstimateE != 0 ? 1 : 0;
        EstimateC = state.EstimateC != 0 ? 1 : 0;
        EstimateP = state.EstimateP != 0 ? 1 : 0;
        EstimateO = state.EstimateO != 0 ? 1 : 0;
        PreEstimateParam = state.PreEstimateParam != 0 ? 1 : 0;

        UttLengthSamples = Sec2Samp(UttLengthSec, FrameLength);
        SilLengthSamples = Sec2Samp(SilLengthSec, FrameLength);
    }

    private void OnApplyAll(object? sender, RoutedEventArgs e) => Finish(EstimateParamAction.ApplyAll);

    private void OnApplySelected(object? sender, RoutedEventArgs e) => Finish(EstimateParamAction.ApplySelected);

    private void OnCancel(object? sender, RoutedEventArgs e) => CancelAndClose();

    private void OnEditOvlPattern(object? sender, RoutedEventArgs e)
        => EditOvlPatternRequested?.Invoke(this, EventArgs.Empty);

    private void OnPreEstimateToggled(object? sender, RoutedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        PreEstimateParam = PreEstimateCheck.IsChecked == true ? 1 : 0;
        UpdateTargetEntryState();
    }

    // .f0.t：翻转 estimate(preEstimateParam) 再 toggle（:5730-5737）
    private void OnPreEstimateButton(object? sender, RoutedEventArgs e)
    {
        PreEstimateParam = PreEstimateParam != 0 ? 0 : 1;
        PreEstimateCheck.IsChecked = PreEstimateParam != 0;
        UpdateTargetEntryState();
    }

    private void OnToggleS(object? sender, RoutedEventArgs e)
    {
        EstimateS = EstimateS != 0 ? 0 : 1;
        SCheck.IsChecked = EstimateS != 0;
    }

    private void OnToggleO(object? sender, RoutedEventArgs e)
    {
        EstimateO = EstimateO != 0 ? 0 : 1;
        OCheck.IsChecked = EstimateO != 0;
    }

    private void OnToggleP(object? sender, RoutedEventArgs e)
    {
        EstimateP = EstimateP != 0 ? 0 : 1;
        PCheck.IsChecked = EstimateP != 0;
    }

    private void OnToggleC(object? sender, RoutedEventArgs e)
    {
        EstimateC = EstimateC != 0 ? 0 : 1;
        CCheck.IsChecked = EstimateC != 0;
    }

    private void OnToggleE(object? sender, RoutedEventArgs e)
    {
        EstimateE = EstimateE != 0 ? 0 : 1;
        ECheck.IsChecked = EstimateE != 0;
    }

    // defaultEstimateParam（:5454-5485）：只写这些值，不动 preEstimateParam、不刷新灰化状态（源码如此）。
    private void OnResetDefault(object? sender, RoutedEventArgs e)
    {
        FrameLength = "0.002";
        PreEmphasis = "0.97";
        WindowLength = "0.01";
        WindowType = DefaultWindowType;
        HpfPattern = ResetHpfPattern;
        LpfPattern = ResetLpfPattern;
        UttLengthSec = "0.05";
        UttLengthSamples = Sec2Samp(UttLengthSec, FrameLength);
        UttHigh = "28";
        UttLow = "28";
        UttKeep = "5";
        VLow = "40";
        SilLengthSec = "0.01";
        SilLengthSamples = Sec2Samp(SilLengthSec, FrameLength);
        MinConsonant = "0.001";
        OvlRatio = "0.4";
        EstimateS = 1;
        EstimateE = 1;
        EstimateC = 1;
        EstimateP = 1;
        EstimateO = 1;

        ApplyPropertiesToUi();
    }

    private void Finish(EstimateParamAction action)
    {
        Action = action;
        _resultAssigned = true;
        Close(true);
    }

    private void CancelAndClose()
    {
        if (_snapshot is { } snapshot)
        {
            RestoreState(snapshot);
        }

        Action = EstimateParamAction.None;
        _resultAssigned = true;
        Close(false);
    }

    // ---- 校验（逐控件照抄 -validatecommand）----
    private void WireEvents()
    {
        // .efl：必须 double、非空、> 0；并且用 power(uttLengthSec) / 新帧长 反算 power(uttLength)（:5744-5757）。
        FrameLengthBox.TextChanged += (_, _) =>
        {
            if (_loading)
            {
                return;
            }

            var text = FrameLengthBox.Text ?? string.Empty;
            if (!IsDoubleText(text) || ParseDouble(text) <= 0)
            {
                RevertToLastValid(FrameLengthBox);
                return;
            }

            _lastValidText[FrameLengthBox] = text;
            FrameLength = text;

            var samples = Sec2Samp(UttLengthSec, text);
            if (samples >= 0)
            {
                UttLengthSamples = samples;
                UpdateSampleLabels();
            }
        };

        AttachDoubleText(PreEmphasisBox, text => PreEmphasis = text);
        AttachDoubleText(WindowLengthBox, text => WindowLength = text);
        AttachDoubleText(UttHighBox, text => UttHigh = text);
        AttachDoubleText(UttKeepBox, text => UttKeep = text);
        AttachDoubleText(UttLowBox, text => UttLow = text);
        AttachDoubleText(VLowBox, text => VLow = text);
        AttachDoubleText(MinConsonantBox, text => MinConsonant = text);
        AttachDoubleText(OvlRatioBox, text => OvlRatio = text);

        // .eulSec：double → power(uttLength) = sec2samp(%P, estimate(frameLength))，写回 label（:5820-5833）。
        UttLengthSecBox.TextChanged += (_, _) =>
        {
            if (_loading)
            {
                return;
            }

            var text = UttLengthSecBox.Text ?? string.Empty;
            if (!IsDoubleText(text))
            {
                RevertToLastValid(UttLengthSecBox);
                return;
            }

            var samples = Sec2Samp(text, FrameLength);
            if (samples < 0)
            {
                RevertToLastValid(UttLengthSecBox);
                return;
            }

            _lastValidText[UttLengthSecBox] = text;
            UttLengthSec = text;
            UttLengthSamples = samples;
            UpdateSampleLabels();
        };

        // .eslSec：同上，写 power(silLength)（:5876-5889）。
        SilLengthSecBox.TextChanged += (_, _) =>
        {
            if (_loading)
            {
                return;
            }

            var text = SilLengthSecBox.Text ?? string.Empty;
            if (!IsDoubleText(text))
            {
                RevertToLastValid(SilLengthSecBox);
                return;
            }

            var samples = Sec2Samp(text, FrameLength);
            if (samples < 0)
            {
                RevertToLastValid(SilLengthSecBox);
                return;
            }

            _lastValidText[SilLengthSecBox] = text;
            SilLengthSec = text;
            SilLengthSamples = samples;
            UpdateSampleLabels();
        };

        // .ehp / .elp 没有 -validate：任意文本（空格分隔音名表）。
        HpfBox.TextChanged += (_, _) =>
        {
            if (!_loading)
            {
                HpfPattern = HpfBox.Text ?? string.Empty;
            }
        };

        LpfBox.TextChanged += (_, _) =>
        {
            if (!_loading)
            {
                LpfPattern = LpfBox.Text ?? string.Empty;
            }
        };

        WindowTypeCombo.SelectionChanged += (_, _) =>
        {
            if (!_loading)
            {
                WindowType = SelectedWindowType();
            }
        };
    }

    private void AttachDoubleText(TextBox box, System.Action<string> apply)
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

            _lastValidText[box] = text;
            apply(text);
        };
    }

    private void RevertToLastValid(TextBox box)
    {
        _loading = true;
        try
        {
            var last = _lastValidText.GetValueOrDefault(box, string.Empty);
            box.Text = last;
            box.CaretIndex = last.Length;
        }
        finally
        {
            _loading = false;
        }
    }

    // ---- 界面状态 ----
    private void UpdateTargetEntryState()
    {
        var enabled = PreEstimateParam == 0;
        WindowLengthBox.IsEnabled = enabled;
        UttHighBox.IsEnabled = enabled;
        UttKeepBox.IsEnabled = enabled;
        UttLowBox.IsEnabled = enabled;
        VLowBox.IsEnabled = enabled;
    }

    private void UpdateSampleLabels()
    {
        UttLengthSamplesLabel.Text = UttLengthSamples.ToString(CultureInfo.InvariantCulture);
        SilLengthSamplesLabel.Text = SilLengthSamples.ToString(CultureInfo.InvariantCulture);
    }

    private void UpdateActionButtons()
    {
        // OREMO 下 .do2 根本不被创建（:6003）；undo == 0 时被 configure -state disabled（:6007-6008）。
        // 源码在「OREMO 且 undo==0」时会 configure 不存在的 widget 而报错，这里按源码意图直接跳过。
        var oremo = IsOremo;
        ApplySelectedButton.IsVisible = !oremo;
        ApplySelectedButton.IsEnabled = !oremo && Undo != 0;

        // Tk 里列 1 没有 widget 时列宽为 0，剩下 3 个按钮仍铺满整行。
        ActionButtonsGrid.ColumnDefinitions[1].Width =
            new GridLength(oremo ? 0 : 1, GridUnitType.Star);
    }

    // ---- 快照（Cancel 恢复进入时值）----
    private EstimateParamSnapshot CaptureState() => new(
        FrameLength,
        PreEmphasis,
        WindowLength,
        WindowType,
        HpfPattern,
        LpfPattern,
        UttHigh,
        UttLengthSec,
        UttLengthSamples,
        UttKeep,
        UttLow,
        VLow,
        SilLengthSec,
        SilLengthSamples,
        MinConsonant,
        OvlRatio,
        EstimateS,
        EstimateE,
        EstimateC,
        EstimateP,
        EstimateO,
        PreEstimateParam);

    private void RestoreState(EstimateParamSnapshot snapshot)
    {
        FrameLength = snapshot.FrameLength;
        PreEmphasis = snapshot.PreEmphasis;
        WindowLength = snapshot.WindowLength;
        WindowType = snapshot.WindowType;
        HpfPattern = snapshot.HpfPattern;
        LpfPattern = snapshot.LpfPattern;
        UttHigh = snapshot.UttHigh;
        UttLengthSec = snapshot.UttLengthSec;
        UttLengthSamples = snapshot.UttLengthSamples;
        UttKeep = snapshot.UttKeep;
        UttLow = snapshot.UttLow;
        VLow = snapshot.VLow;
        SilLengthSec = snapshot.SilLengthSec;
        SilLengthSamples = snapshot.SilLengthSamples;
        MinConsonant = snapshot.MinConsonant;
        OvlRatio = snapshot.OvlRatio;
        EstimateS = snapshot.EstimateS;
        EstimateE = snapshot.EstimateE;
        EstimateC = snapshot.EstimateC;
        EstimateP = snapshot.EstimateP;
        EstimateO = snapshot.EstimateO;
        PreEstimateParam = snapshot.PreEstimateParam;

        ApplyPropertiesToUi();
    }

    private sealed record EstimateParamSnapshot(
        string FrameLength,
        string PreEmphasis,
        string WindowLength,
        string WindowType,
        string HpfPattern,
        string LpfPattern,
        string UttHigh,
        string UttLengthSec,
        int UttLengthSamples,
        string UttKeep,
        string UttLow,
        string VLow,
        string SilLengthSec,
        int SilLengthSamples,
        string MinConsonant,
        string OvlRatio,
        int EstimateS,
        int EstimateE,
        int EstimateC,
        int EstimateP,
        int EstimateO,
        int PreEstimateParam);

    // ---- 小工具 ----
    private void SetEntry(TextBox box, string value)
    {
        box.Text = value;
        _lastValidText[box] = value;
    }

    private void SelectWindowType(string? value)
    {
        foreach (var item in WindowTypeCombo.Items)
        {
            if (item is ComboBoxItem comboItem &&
                string.Equals(comboItem.Content?.ToString(), value, StringComparison.Ordinal))
            {
                WindowTypeCombo.SelectedItem = comboItem;
                return;
            }
        }

        WindowTypeCombo.SelectedIndex = 1; // Hanning
    }

    private string SelectedWindowType()
        => (WindowTypeCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? DefaultWindowType;

    // sec2samp（:8901-8910）：任一为空 → 0；两者都能解析成 double → int(sec / length)（截断取整）；否则 -1。
    private static int Sec2Samp(string? sec, string? length)
    {
        if (string.IsNullOrEmpty(sec) || string.IsNullOrEmpty(length))
        {
            return 0;
        }

        if (!IsDoubleText(sec) || !IsDoubleText(length))
        {
            return -1;
        }

        var denominator = ParseDouble(length);
        if (denominator == 0 && ParseDouble(sec) != 0)
        {
            // Tk 的 expr {int(a/0)} 会抛错 → validatecommand 失败；这里等价地当成「不接受」。
            return -1;
        }

        return (int)(ParseDouble(sec) / denominator);
    }

    // isDouble（:5701-5707）：string is double 且不含空格。
    private static bool IsDoubleText(string? text)
    {
        if (string.IsNullOrEmpty(text) || text.Trim().Length != text.Length)
        {
            return false;
        }

        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out _);
    }

    private static double ParseDouble(string text)
        => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0;
}

/// <summary>
/// “パラメータの自動推定”的持久化内容（旧版 estimate(...) / power(...) 中用户可编辑的部分）。
/// estimate(uttLength)/power(silLength) 等派生采样数、undo、appname 不落盘。
/// </summary>
internal sealed class EstimateParamState
{
    public string FrameLength { get; set; } = "0.002";

    public string PreEmphasis { get; set; } = "0.97";

    public string WindowLength { get; set; } = "0.01";

    public string WindowType { get; set; } = "Hanning";

    public string HpfPattern { get; set; } = string.Empty;

    public string LpfPattern { get; set; } = string.Empty;

    public string UttHigh { get; set; } = "28";

    public string UttLengthSec { get; set; } = "0.05";

    public string UttKeep { get; set; } = "5";

    public string UttLow { get; set; } = "28";

    public string VLow { get; set; } = "40";

    public string SilLengthSec { get; set; } = "0.0";

    public string MinConsonant { get; set; } = "0.001";

    public string OvlRatio { get; set; } = "0.4";

    public int EstimateS { get; set; } = 1;

    public int EstimateE { get; set; } = 1;

    public int EstimateC { get; set; } = 1;

    public int EstimateP { get; set; } = 1;

    public int EstimateO { get; set; } = 1;

    public int PreEstimateParam { get; set; } = 1;
}

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(EstimateParamState))]
internal partial class EstimateParamJsonContext : JsonSerializerContext
{
}

/// <summary>estimateparam.json 的读写：文件缺失/损坏时返回 null（保留默认值），写盘失败不抛给 UI。</summary>
internal static class EstimateParamStore
{
    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "setParam",
        "estimateparam.json");

    public static EstimateParamState? LoadOrNull(string? path = null)
    {
        path ??= DefaultPath;
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            return JsonSerializer.Deserialize(File.ReadAllText(path), EstimateParamJsonContext.Default.EstimateParamState);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException
                                       or NotSupportedException or System.Security.SecurityException)
        {
            return null;
        }
    }

    public static bool Save(EstimateParamState state, string? path = null)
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

            File.WriteAllText(temp, JsonSerializer.Serialize(state, EstimateParamJsonContext.Default.EstimateParamState));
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
//   EstimateParamWindow()
//   EstimateParamWindow(int undo)
// 需要主窗口提供的数据（globalVar.tcl:327-340 + 93-119）：
//   estimate(frameLength)="0.002"、power(preemphasis)="0.97"、power(windowLength)="0.01"、
//   power(window)="Hanning"、estimate(hpfPattern)="…ろ g n b v m y r"、estimate(lpfPattern)="…ど z j d"、
//   power(uttHigh)="28"、"power(uttLengthSec)="0.05"、power(uttLength)=2、power(uttKeep)="5"、
//   power(uttLow)="28"、power(vLow)="40"、power(silLengthSec)="0.0"、power(silLength)=0、
//   estimate(minC)="0.001"、estimate(ovl)="0.4"、estimate(S/E/C/P/O)=1、estimate(preEstimateParam)=1；
//   另外 sv(appname)（"OREMO" 时隐藏 Apply to Selected）、入口的 undo（菜单 1 / 启动自动执行 0）。
// 用法：先给 public 属性赋值（或在构造时传 undo），再应用 ApplyPropertiesToUi()，然后 ShowDialog<bool>。
// 返回 true 表示用户点了两个 Apply 之一，此时读 Action（ApplyAll / ApplySelected）以及上面全部属性；
// 后面 _estimateParamAll / _estimateParamSel / doEstimateParam 的全部业务（覆盖确认、pushUndo、推定、
// 保存 oto.ini）由调用方执行——旧版是「先 destroy 窗口再执行」。
// 其中 ApplyAll 的覆盖确认（:6026-6030）由调用方在自己这边弹，文案逐字：
//   标题 "Confirmed"、正文 "Current Parameters are Overwritten.  OK?"（OK? 前两个空格）、
//   按钮 OK / Cancel、默认按钮是 Cancel；返回 Cancel 就什么都不做。
// 进度与消息文案（调用方用 ProgressWindow / v(msg)）：
//   "Estimating Parameters..."、"Estimating Parameters... ($i / $paramUsize)"、"Parameters Estimated"。
// Cancel / Escape / 标题栏 X → ShowDialog 返回 false，并且所有属性已恢复成进入窗口时的值
// （注意：旧版 Cancel 不还原，因为 -textvar 直连；本重写按统一约定做了快照回滚）。
// .bop 的 Edit 不自己弹窗：订阅 EditOvlPatternRequested，由主窗口用 topdir 打开 estimate-ovlPattern.txt。
