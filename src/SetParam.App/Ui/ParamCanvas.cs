using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using SetParam.App.Localization;
using SetParam.Core.Audio;
using SetParam.Core.Dsp;
using SetParam.Core.Oto;
using static SetParam.App.Localization.LocalizationService;

namespace SetParam.App.Ui;

/// <summary>
/// 闁哄唲鍛暭濞戞捁宕甸弫鍓ф暜?<c>.fig.c</c> + 鐎归潻缂氶弲?<c>.fig.cYaxis</c> 闁汇劌瀚幃搴ㄧ嵁閸撲胶甯涢柛鎺曨啇缁?/// 濞戞挸锕ら崺灞剧▔鐎ｂ晝璐╂繛?婵炲鍨归懜?/ 濡増鍨煎?/ 闁告梻鍠撳?/ F0 / 闁哄啫鐖煎Λ鎸庢姜鏉堝墽绀夐柛娆忓€归弳鐔虹棯閼愁垼娲柣鈺傜墪閸欏繘鏌堥妸鈺傛〃闁哄锟ラ埀?/// 闁圭鍋撻柡鍫濐槸濞兼寮介崶銉㈠亾娓氣偓椤や線鎳濈仦鍌楀亾娴ｅ摜鎽熷ù锝嗘尵閸?<c>source_proc-setParam.tcl</c> 闁?Redraw/RedrawParam闁?/// </summary>
public sealed class ParamCanvas : Control
{
    public const int YAxisWidth = 40;
    public const int TimeHeight = 20;
    public const int MinWaveHeight = 50;

    /// <summary>旧版 v(wavehmin)/v(spechmin)/v(powhmin)/v(f0hmin) 统一为 50（globalVar.tcl:46/79/91/141）。</summary>
    public const int MinPanelHeight = 50;

    public const int DefaultSpecHeight = 140;
    public const int DefaultPowHeight = 100;
    public const int DefaultF0Height = 100;

    private static readonly Color Face = Color.FromRgb(0xF0, 0xF0, 0xF0);
    private static readonly Color Ink = Colors.Black;
    private static readonly Color ScaleBlue = Color.FromRgb(0x00, 0x00, 0xB0);

    private WavData? _wav;
    private string? _wavPath;
    private OtoEntry? _entry;
    private WriteableBitmap? _waveBitmap;
    private WriteableBitmap? _specBitmap;
    private double[] _pitchValues = [];
    private int _pitchFrameCount;
    private WavData? _pitchSourceWav;
    private double _pitchFrameSeconds = 0.01;
    private double _pitchWindowSeconds = 0.01;
    private string _pitchMethod = "pYIN";
    private double _pitchAnalysisMinHz = 60;
    private double _pitchAnalysisMaxHz = 800;
    private double[] _powerValues = [];
    private double _powerMin;
    private double _powerMax;
    private int _waveRenderedWidth;
    private int _waveRenderedHeight;
    private double _scrollSeconds;
    private double? _fixedPps;
    private bool _writePositiveE = true;
    private ParamKind? _dragKind;
    private int _analysisVersion;
    private string _spectrumKey = string.Empty;
    private double _pointerSeconds;

    /// <summary>右键菜单打开时的鼠标锚点（秒），旧版 PopUpMenu 的 <c>$x</c>（proc-setParam.tcl:8776-8825）。</summary>
    private double _contextAnchorSeconds;

    /// <summary>正在拖拽的面板分界线序号（-1 = 未拖拽）：0=波形/频谱，1=频谱/能量，2=能量/F0，3=F0/时间轴。</summary>
    private int _resizeBoundary = -1;
    private double _resizeStartY;
    private readonly int[] _resizeStartHeights = new int[4];
    private int _resizeNextPanel = -1;
    private int _resizeTotalAtStart;

    /// <summary>右键菜单里 Always On Top 的本地勾选状态（实际置顶由主窗口处理）。</summary>
    private bool _alwaysOnTop;

    private static readonly Cursor SizeNsCursor = new(StandardCursorType.SizeNorthSouth);
    private static readonly Cursor HandCursor = new(StandardCursorType.Hand);
    private static readonly Cursor ArrowCursor = new(StandardCursorType.Arrow);

    public ParamCanvas()
    {
        ClipToBounds = true;
        Focusable = true;
        // 右键菜单改为手动打开（见 OnCanvasContextRequested）：Tcl 里 y 轴右键是 BPM 窗，
        // 波形右键才是 PopUpMenu（setParam.tcl:564/793），用 ContextMenu 属性无法区分。
        _contextMenu = BuildContextMenu();
        ContextRequested += OnCanvasContextRequested;
        LocalizationService.LanguageChanged += (_, _) => InvalidateVisual();
    }

    public string? WavPath => _wavPath;

    public WavData? Wav => _wav;

    public OtoEntry? Entry => _entry;

    private int _waveHeight = 100;
    private int _spectrumHeight;
    private int _powerHeight;
    private int _f0Height;

    // 旧版 v(wavehbackup)/v(spechbackup)/v(powhbackup)/v(f0hbackup)：
    // 关掉面板前的高度，再打开时原样恢复（globalVar.tcl:45/78/92/142）。
    private int _waveHeightBackup = 100;
    private int _spectrumHeightBackup = DefaultSpecHeight;
    private int _powerHeightBackup = DefaultPowHeight;
    private int _f0HeightBackup = DefaultF0Height;

    private bool _showWave = true;
    private bool _showSpectrum;
    private bool _showPower;
    private bool _showF0;

    // MainWindow（以及本类的右键菜单）沿用旧写法：先设 Show*，再写一次默认高度。
    // 恢复备份后吞掉紧随其后的那一次“默认值写入”，否则恢复出来的高度会被立即覆盖。
    // 波形高度不设这个守卫：MainWindow 写的是 Math.Max(100, 当前值)，随后 LayoutPanels 会按窗口重算。
    private bool _justRestoredSpectrumHeight;
    private bool _justRestoredPowerHeight;
    private bool _justRestoredF0Height;

    public int WaveHeight
    {
        get => _waveHeight;
        set
        {
            if (!_showWave && value > 0) return;
            _waveHeight = NormalizeHeight(value);
            if (_showWave) _waveHeightBackup = _waveHeight;
        }
    }

    public int SpectrumHeight
    {
        get => _spectrumHeight;
        set
        {
            if (_justRestoredSpectrumHeight)
            {
                _justRestoredSpectrumHeight = false;
                if (value == DefaultSpecHeight) return;
            }

            if (!_showSpectrum && value > 0) return;
            _spectrumHeight = NormalizeHeight(value);
            if (_showSpectrum) _spectrumHeightBackup = _spectrumHeight;
        }
    }

    public int PowerHeight
    {
        get => _powerHeight;
        set
        {
            if (_justRestoredPowerHeight)
            {
                _justRestoredPowerHeight = false;
                if (value == DefaultPowHeight) return;
            }

            if (!_showPower && value > 0) return;
            _powerHeight = NormalizeHeight(value);
            if (_showPower) _powerHeightBackup = _powerHeight;
        }
    }

    public int F0Height
    {
        get => _f0Height;
        set
        {
            if (_justRestoredF0Height)
            {
                _justRestoredF0Height = false;
                if (value == DefaultF0Height) return;
            }

            if (!_showF0 && value > 0) return;
            _f0Height = NormalizeHeight(value);
            if (_showF0) _f0HeightBackup = _f0Height;
        }
    }

    private static int NormalizeHeight(int value) => value <= 0 ? 0 : Math.Max(MinPanelHeight, value);

    public bool ShowWave
    {
        get => _showWave;
        set
        {
            if (value == _showWave) return;
            _showWave = value;
            if (value)
            {
                _waveHeight = Math.Max(MinPanelHeight, _waveHeightBackup);
            }
            else
            {
                if (_waveHeight > 0) _waveHeightBackup = _waveHeight;
                _waveHeight = 0;
            }

            InvalidateVisual();
        }
    }

    public bool ShowSpectrum
    {
        get => _showSpectrum;
        set
        {
            if (value == _showSpectrum) return;
            _showSpectrum = value;
            if (value)
            {
                _spectrumHeight = Math.Max(MinPanelHeight, _spectrumHeightBackup);
                _justRestoredSpectrumHeight = true;
            }
            else
            {
                if (_spectrumHeight > 0) _spectrumHeightBackup = _spectrumHeight;
                _spectrumHeight = 0;
            }

            InvalidateVisual();
        }
    }

    public bool ShowPower
    {
        get => _showPower;
        set
        {
            if (value == _showPower) return;
            _showPower = value;
            if (value)
            {
                _powerHeight = Math.Max(MinPanelHeight, _powerHeightBackup);
                _justRestoredPowerHeight = true;
            }
            else
            {
                if (_powerHeight > 0) _powerHeightBackup = _powerHeight;
                _powerHeight = 0;
            }

            InvalidateVisual();
        }
    }

    public bool ShowF0
    {
        get => _showF0;
        set
        {
            if (value == _showF0) return;
            _showF0 = value;
            if (value)
            {
                _f0Height = Math.Max(MinPanelHeight, _f0HeightBackup);
                _justRestoredF0Height = true;
            }
            else
            {
                if (_f0Height > 0) _f0HeightBackup = _f0Height;
                _f0Height = 0;
            }

            InvalidateVisual();
        }
    }

    /// <summary>闁哄唲鍛暭 v(waveScale)闁?2768 闁搞儱鎼悾楣冪嵁閸涱厼顔婇柨?=闁煎浜滄慨鈺呭Υ?/summary>
    public int WaveScale { get; set; } = 32768;

    public bool IntegerMilliseconds { get; set; }

    /// <summary>闁哄唲鍛暭 setS闁?=闁衡偓?S 闁哄啳娉涢崣鍓р偓鐟板暙瀵剟寮幏宀€顎€闂傚懎楠忕槐娆撳极閺夋垶鍋ユ鐐茬－浜涢柨娑橆檧缁?=闁稿繗娉涢悾鐘诲矗閸屾稒娈剁紓浣圭箓椤曨喗鎷呭鍥╂瀭濞戞挸绉磋ぐ澶愬Υ?/summary>
    public bool SetS { get; set; } = true;

    /// <summary>闁哄唲鍛暭 setP闁?=闁衡偓?P 闁哄啳娉涢崣鍓р偓鐟板暙瀵剟寮幏宀€顎€闂傚懎楠忕槐?=闁稿繗娉涢悾鐘诲矗閸屾稒娈剁紓浣圭箓椤曨喗鎷呭鍥╂瀭濞戞挸绉磋ぐ澶愬Υ?/summary>
    public bool SetP { get; set; } = true;

    /// <summary>Old setE: true = right blank as positive (from file end); false = negative (from S).</summary>
    public bool SetE { get; set; } = true;

    /// <summary>
    /// 写回 E 时实际采用的记法。
    /// 只要当前条目的 E 有非零值，就跟随它自己的符号（负值就继续写负值），
    /// 避免"打开负记法 oto 后拖一下右空白就变正数"。E 为空/0 时才用 <see cref="SetE"/>。
    /// </summary>
    public bool EffectivePositiveE
    {
        get
        {
            var entry = _entry;
            return entry is null
                ? SetE
                : RightBlankNotation.ShouldWritePositive(!entry.E.IsEmpty, entry.E.Value, SetE);
        }
    }

    public ParamKind? FollowKind { get; set; }

    /// <summary>旧版 v(minusO)：O 允许为负。</summary>
    public bool AllowNegativeO { get; set; }

    /// <summary>旧版 v(blankBroom)：拖动时推挤其它参数（true）或挡住（false）。</summary>
    public bool BlankBroom { get; set; } = true;

    public SpectrogramOptions SpectrumOptions { get; set; } = new();

    public double F0MinHz { get; set; } = 60;

    public double F0MaxHz { get; set; } = 400;

    /// <summary>旧版 <c>f0(min)</c>：F0 提取范围下限，独立于显示范围 <see cref="F0MinHz"/>。</summary>
    public double F0AnalysisMinHz { get; set; } = 60;

    /// <summary>旧版 <c>f0(max)</c>：F0 提取范围上限，独立于显示范围 <see cref="F0MaxHz"/>。</summary>
    public double F0AnalysisMaxHz { get; set; } = 800;

    public bool F0FixRange { get; set; } = true;

    public double F0FrameSeconds { get; set; } = 0.01;

    public double F0WindowSeconds { get; set; } = 0.01;

    /// <summary>F0 提取算法：ESPS/pYIN 或 AMDF（对应 Settings.F0.Method）。</summary>
    public string F0Method { get; set; } = "pYIN";

    public bool F0UseSemitone { get; set; } = true;

    public bool F0ShowToneLines { get; set; }

    public bool F0ShowTargetLine { get; set; }

    public Color WaveColor { get; set; } = Colors.Black;

    public Color PowerColor { get; set; } = Colors.Blue;

    public double PowerFrameSeconds { get; set; } = 0.02;

    public double PowerWindowSeconds { get; set; } = 0.01;

    public double PowerPreEmphasis { get; set; } = 0.97;

    public string PowerWindowType { get; set; } = "Hanning";

    public Color F0Color { get; set; } = Colors.Blue;

    /// <summary>
    /// 旧版 v(toneLineColor)。旧版 showToneLine 的绘制（proc-setParam.tcl:8017-8021）用的其实是
    /// 硬编码色（8015 的 toneLineColor 被注释掉了），因此本属性仅为设置项/主窗口兼容而保留，不参与绘制。
    /// </summary>
    public Color ToneLineColor { get; set; } = Color.FromRgb(0xFF, 0xFF, 0xF0);

    public Color TargetF0Color { get; set; } = Colors.Red;

    /// <summary>旧版 v(timeUnit)=="Bar"：时间轴按小节/拍显示。</summary>
    public bool TimeAxisBars { get; set; }

    public double Bpm { get; set; } = 120;

    public double BpmOffsetSeconds { get; set; }

    public double F0TargetHz { get; set; } = 440;

    public event Action? EntryValuesChanged;

    public event Action? EditStarted;

    /// <summary>横向滚动/缩放后触发（用于同步旧版 xscrollbar）。</summary>
    public event Action? ViewChanged;

    /// <summary>旧版 v(clickPlayRangeMode)：点击空白处播放左右最近参数之间。</summary>
    public bool ClickPlayRangeMode { get; set; } = true;

    /// <summary>旧版 v(timingAdjMode)：点击波形空白处把 P 移到点击位置。</summary>
    public bool TimingAdjustMode { get; set; }

    public event Action<double, double>? ClickPlayRangeRequested;

    /// <summary>滚轮（无修饰键）请求上/下一行：-1 = 上一行，+1 = 下一行。</summary>
    public event Action<int>? RowStepRequested;

    /// <summary>滚轮（Alt）请求上/下一个 wav：-1 = 上一个，+1 = 下一个。</summary>
    public event Action<int>? FileStepRequested;

    /// <summary>面板显隐/高度变化后请求主窗口重新布局（<c>LayoutPanels</c>）。</summary>
    public event Action? HeightRequested;

    /// <summary>
    /// y 轴右键请求打开 BPM 设置窗。旧版 <c>bind $cYaxis &lt;ButtonRelease-3&gt; setBPMWindow</c>
    /// （setParam.tcl:564-566）。由 MainWindow 接线到现有 <c>OpenBpm()</c>（MainWindow.axaml.cs:2750）。
    /// </summary>
    public event Action? BpmSettingsRequested;

    /// <summary>
    /// 右键菜单 Always On Top：true = 置顶。旧版 <c>vm attributes -topmost</c>（proc-setParam.tcl:8793-8801）。
    /// 由 MainWindow 接线到 <c>Topmost</c>。
    /// </summary>
    public event Action<bool>? AlwaysOnTopRequested;

    /// <summary>
    /// 右键菜单 Set Transparency Rate：请求打开透明度窗（旧版 <c>setAlphaWindow</c>，proc-setParam.tcl:8802）。
    /// 由 MainWindow 接线到现有 <c>OpenAlpha()</c>（MainWindow.axaml.cs:2606）。
    /// </summary>
    public event Action? AlphaSettingsRequested;

    /// <summary>
    /// 右键菜单 S/P 相对/绝对切换后触发（旧版 <c>RedrawParam</c>，proc-setParam.tcl:8760/8769-8770）。
    /// 主窗口用它同步 Options 菜单的 <c>_setS*Item/_setP*Item</c> 勾选。
    /// </summary>
    public event Action? SetSPChanged;

    /// <summary>
    /// 左键点时间轴切换 Sec./Bar 后触发（旧版 <c>Redraw scale</c>，setParam.tcl:554-562）。
    /// 主窗口用它同步 Show → Time Axis 的单选勾选。
    /// </summary>
    public event Action? TimeAxisChanged;

    /// <summary>可见面板高度之和 + 时间轴；面板隐藏时高度不计入（旧版 Redraw 的 cHeight 同义）。</summary>
    public int TotalHeight =>
        (ShowWave ? WaveHeight : 0) +
        (ShowSpectrum ? SpectrumHeight : 0) +
        (ShowPower ? PowerHeight : 0) +
        (ShowF0 ? F0Height : 0) +
        TimeHeight;

    public double PixelsPerSecond
    {
        get
        {
            var width = PlotWidth;
            if (width <= 0 || _wav is null)
            {
                return 200;
            }

            return _fixedPps ?? (width / Math.Max(_wav.DurationSeconds, 1e-6));
        }
    }

    public double ViewSeconds => _wav is null ? 0 : PlotWidth / Math.Max(PixelsPerSecond, 1e-6);

    /// <summary>最近一次指针在画布上的秒数（无 wav 时为 0）。</summary>
    public double PointerSeconds => _pointerSeconds;

    public double ScrollSeconds
    {
        get => _scrollSeconds;
        set
        {
            var max = _wav is null ? 0 : Math.Max(_wav.DurationSeconds - ViewSeconds, 0);
            _scrollSeconds = Math.Clamp(value, 0, max);
            RebuildBitmap();
            InvalidateVisual();
            ViewChanged?.Invoke();
        }
    }

    private double PlotWidth => Math.Max(Bounds.Width - YAxisWidth - 1, 1);

    public void LoadWav(string path)
    {
        _wavPath = path;
        _wav = WavDecoder.Read(path);
        _scrollSeconds = 0;

        // 切换 wav 时保留用户的横向缩放（旧版行为）：
        // 若保留的缩放让可见区域 >= 新 wav 全长，就退回"自适应整幅"（等价于最大缩小）；
        // 否则保持 pps，只把滚动位置夹回新时长范围内。
        var duration = _wav.DurationSeconds;
        if (_fixedPps is { } preservedPps && preservedPps > 0 && duration > 0)
        {
            var view = PlotWidth / preservedPps;
            if (view >= duration)
            {
                _fixedPps = null;
            }
            else
            {
                _scrollSeconds = Math.Clamp(_scrollSeconds, 0, duration - view);
            }
        }
        else if (duration <= 0)
        {
            _fixedPps = null;
        }

        _powerValues = [];
        _pitchValues = [];
        _pitchSourceWav = null;
        // 频谱缓存按"整段 wav"生成，换文件必须失效；否则 SpectrumKey 不含时长/内容，
        // 会继续显示上一份 wav 的频谱。
        _specBitmap = null;
        _spectrumKey = string.Empty;
        _analysisVersion++;
        RebuildBitmap();
        InvalidateVisual();
    }

    public void ClearWav()
    {
        _wav = null;
        _wavPath = null;
        _entry = null;
        _waveBitmap = null;
        _specBitmap = null;
        _spectrumKey = string.Empty;
        _powerValues = [];
        _pitchValues = [];
        _pitchSourceWav = null;
        _analysisVersion++;
        InvalidateVisual();
    }

    public void SetEntry(OtoEntry? entry)
    {
        _entry = entry;
        InvalidateVisual();
    }

    public void RefreshEntry() => InvalidateVisual();

    public void Zoom(bool zoomIn, double? anchorSeconds = null)
    {
        if (_wav is null)
        {
            return;
        }

        var anchor = anchorSeconds ?? (_scrollSeconds + (ViewSeconds / 2));
        var oldPps = PixelsPerSecond;
        var (minPps, maxPps) = ZoomLimits();
        var newPps = Math.Clamp(oldPps * (zoomIn ? 1.25 : 0.8), minPps, maxPps);
        // 正好缩到整幅时改回"自适应"（_fixedPps = null），窗口变宽后也仍然铺满而不是留白。
        _fixedPps = newPps <= minPps ? null : newPps;
        var view = PlotWidth / newPps;
        _scrollSeconds = Math.Clamp(anchor - (view / 2), 0, Math.Max(_wav.DurationSeconds - view, 0));
        RebuildBitmap();
        InvalidateVisual();
        ViewChanged?.Invoke();
    }

    public void ZoomTo(double pps, double? anchorSeconds = null)
    {
        if (_wav is null)
        {
            return;
        }

        var anchor = anchorSeconds ?? (_scrollSeconds + (ViewSeconds / 2));
        var (minPps, maxPps) = ZoomLimits();
        var clamped = Math.Clamp(pps, minPps, maxPps);
        _fixedPps = pps <= 0 || clamped <= minPps ? null : clamped;
        var view = PlotWidth / PixelsPerSecond;
        _scrollSeconds = Math.Clamp(anchor - (view / 2), 0, Math.Max(_wav.DurationSeconds - view, 0));
        RebuildBitmap();
        InvalidateVisual();
        ViewChanged?.Invoke();
    }

    /// <summary>
    /// 按“整幅的倍数”设置缩放（旧版 Show 菜单的 x10/x50/x100）：
    /// <c>pps = 整幅 pps * factor</c>，并限制绘制宽度不超过旧版的 48000px。
    /// <paramref name="factor"/> &lt;= 0 等价于 <see cref="ZoomTo(double, double?)"/>(0)（整幅自适应）。
    /// </summary>
    public void ZoomToFactor(double factor, double? anchorSeconds = null)
    {
        if (_wav is null)
        {
            return;
        }

        var duration = _wav.DurationSeconds;
        if (factor <= 0 || duration <= 1e-9)
        {
            ZoomTo(0, anchorSeconds);
            return;
        }

        var pps = (PlotWidth / duration) * factor;
        ZoomTo(Math.Min(pps, 48000.0 / duration), anchorSeconds);
    }

    /// <summary>
    /// 相对当前缩放乘 <paramref name="factor"/>（F11/F12 用：1.5 缩小、1.5 放大）。
    /// 锚点默认取 <see cref="PointerSeconds"/>；上限同样受 48000px 约束（见 <see cref="ZoomLimits"/>）。
    /// </summary>
    public void ZoomStep(double factor, double? anchorSeconds = null)
    {
        if (_wav is null || factor <= 0)
        {
            return;
        }

        ZoomTo(PixelsPerSecond * factor, anchorSeconds ?? PointerSeconds);
    }

    /// <summary>
    /// 缩放下界 = 整幅刚好铺满（view == duration），避免"缩得比整幅还小"出现空白。
    /// 上界至少 100000（极短 wav 的整幅 pps 可能超过它，此时仍允许继续放大），
    /// 同时不超过旧版的"波形宽度 48000px"（<c>source_proc-setParam.tcl:4303</c>）。
    /// </summary>
    private (double Min, double Max) ZoomLimits()
    {
        var duration = _wav?.DurationSeconds ?? 0;
        var minPps = duration > 1e-9
            ? Math.Max(PlotWidth / duration, 1)
            : 1;
        var maxPps = Math.Max(minPps * 64, 100000);
        if (duration > 1e-9)
        {
            // 窗口本身比 48000px 还宽时也不能让 min > max（Math.Clamp 会抛异常）。
            maxPps = Math.Max(Math.Min(maxPps, 48000.0 / duration), minPps);
        }

        return (minPps, maxPps);
    }

    public void ScrollBy(double seconds)
    {
        ScrollSeconds = _scrollSeconds + seconds;
    }

    public void ScrollToStart() => ScrollSeconds = 0;

    /// <summary>
    /// 把给定时间滚到可视区域正中（旧版 <c>jumpRec</c> 的
    /// <c>xview moveto (paramS - cWidth/2/pps)/sndLength</c>）。
    /// 没有 wav 时不动；滚动量夹到 <c>[0, duration - view]</c>。
    /// </summary>
    public void ScrollToSeconds(double seconds)
    {
        if (_wav is null || _wav.DurationSeconds <= 0)
        {
            return;
        }

        var view = ViewSeconds;
        var max = Math.Max(_wav.DurationSeconds - view, 0);
        ScrollSeconds = Math.Clamp(seconds - (view / 2), 0, max);
    }

    /// <summary>把当前条目的某条参数线滚到可视区域正中（AutoFocus 用，旧版 <c>jumpRec</c>）。</summary>
    public void ScrollToParam(ParamKind kind)
    {
        if (_entry is null || _wav is null || _wav.DurationSeconds <= 0)
        {
            return;
        }

        var values = ReadValues();
        var seconds = kind switch
        {
            ParamKind.S => values.S,
            ParamKind.O => values.O,
            ParamKind.P => values.P,
            ParamKind.C => values.C,
            ParamKind.E => values.E,
            _ => values.S,
        };
        ScrollToSeconds(seconds);
    }

    public void RefreshColors()
    {
        _powerValues = [];
        RebuildBitmap();
        InvalidateVisual();
    }

    public void RefreshAnalysis()
    {
        _analysisVersion++;
        RebuildAnalysis();
        InvalidateVisual();
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        RebuildBitmap();
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        var width = Bounds.Width;
        var height = Bounds.Height;
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var face = new SolidColorBrush(Face);
        context.FillRectangle(face, new Rect(0, 0, width, height));

        var plotLeft = YAxisWidth + 1;
        var plotWidth = PlotWidth;
        var y = 0.0;

        if (ShowWave)
        {
            if (_waveBitmap is not null)
            {
                context.DrawImage(_waveBitmap,
                    new Rect(0, 0, _waveBitmap.PixelSize.Width, _waveBitmap.PixelSize.Height),
                    new Rect(plotLeft, y, plotWidth, WaveHeight));
            }

            // 闁哄唲鍛暭 y 閺夌偠鎻槐鐗堛亜閸洖鍔?v(waveScale) 闁藉啯绻傞悺褔濡存稊绀眡/min 濮掓稒鍨甸悺褔鏁?0px 閻庤鏋荤槐婵堟惥閸涱収鍟嶅ù鍏间亢椤妇鎲楁担鐟扮闁?            DrawRightText(context, WaveScale.ToString(CultureInfo.InvariantCulture), 4, ScaleBlue, 8);
            if (WaveScale > 0 && _wav is not null)
            {
                DrawRightText(context, ((int)_wav.MaxSample).ToString(CultureInfo.InvariantCulture),
                    (WaveHeight * 0.5) - 12, Ink, 8);
                DrawRightText(context, ((int)_wav.MinSample).ToString(CultureInfo.InvariantCulture),
                    (WaveHeight * 0.5) + 1, Ink, 8);
            }

            DrawHLine(context, 0, WaveHeight, plotLeft, width);
            y += WaveHeight;
        }

        if (ShowSpectrum)
        {
            if (_specBitmap is not null && _wav is not null && _wav.DurationSeconds > 0)
            {
                // _specBitmap 是"整段 wav、固定宽度"的位图；按当前可见时间区间换算源矩形，
                // 这样缩放/横向滚动时频谱内容会跟着放大、平移，而不是整段拉伸铺满。
                var duration = _wav.DurationSeconds;
                var fullWidth = _specBitmap.PixelSize.Width;
                var fullHeight = _specBitmap.PixelSize.Height;
                if (fullWidth > 0 && fullHeight > 0)
                {
                    var sourceWidth = Math.Clamp(ViewSeconds / duration * fullWidth, 1, fullWidth);
                    var sourceLeft = Math.Clamp(_scrollSeconds / duration * fullWidth, 0, fullWidth - sourceWidth);
                    context.DrawImage(_specBitmap,
                        new Rect(sourceLeft, 0, sourceWidth, fullHeight),
                        new Rect(plotLeft, y, plotWidth, SpectrumHeight));
                }
            }

            for (var i = 0; i < 4; i++)
            {
                var frequency = SpectrumOptions.TopFrequency * (1 - (i / 3d));
                DrawRightText(context, ((int)frequency).ToString(CultureInfo.InvariantCulture),
                    (int)y + (i * SpectrumHeight / 3) + (i == 3 ? -10 : 2), Ink, 8);
            }

            DrawHLine(context, 0, (int)(y + SpectrumHeight), plotLeft, width);
            y += SpectrumHeight;
        }

        if (ShowPower)
        {
            DrawPower(context, plotLeft, plotWidth, y);
            DrawHLine(context, 0, (int)(y + PowerHeight), plotLeft, width);
            y += PowerHeight;
        }

        if (ShowF0)
        {
            DrawF0(context, plotLeft, plotWidth, y);
            DrawHLine(context, 0, (int)(y + F0Height), plotLeft, width);
            y += F0Height;
        }

        // 闁哄啫鐖煎Λ鎸庢姜?        if (ShowWave || ShowSpectrum || ShowPower || ShowF0)
        {
            DrawTimeAxis(context, (int)y, plotLeft, plotWidth);
            DrawLeftText(context, T(TimeAxisBars ? "Bar" : "Sec."), 2, (int)y, Ink, 10);
            DrawHLine(context, 0, (int)(y + TimeHeight), plotLeft, width);
        }

        // 濡炪倕鐖奸崕瀛樼▔?Y 閺夌偟顥愮粩鐔虹棯?        context.DrawLine(new Pen(new SolidColorBrush(Ink), 1), new Point(0, 0), new Point(width, 0));
        context.DrawLine(new Pen(new SolidColorBrush(Ink), 1), new Point(YAxisWidth, 0), new Point(YAxisWidth, height));

        DrawParams(context, plotLeft, plotWidth);
    }

    private void DrawParams(DrawingContext context, double plotLeft, double plotWidth)
    {
        if (_entry is null || _wav is null || _wav.DurationSeconds <= 0)
        {
            return;
        }

        var values = ReadValues();
        var entry = _entry;
        var hasS = !entry.S.IsEmpty;
        var hasO = !entry.O.IsEmpty;
        var hasP = !entry.P.IsEmpty;
        var hasC = !entry.C.IsEmpty;
        var hasE = !entry.E.IsEmpty;
        var pps = PixelsPerSecond;
        double X(double seconds) => plotLeft + ((seconds - _scrollSeconds) * pps);
        var ylow = (ShowWave ? WaveHeight : 0) + (ShowSpectrum ? SpectrumHeight : 0) +
                   (ShowPower ? PowerHeight : 0) + (ShowF0 ? F0Height : 0);

        var sx = X(values.S);
        var ex = X(values.E);
        var cx = X(values.C);
        var ox = X(values.O);
        var px = X(values.P);
        var wholeWidth = plotLeft + (_wav.DurationSeconds * pps);

        if (hasS)
        {
            context.FillRectangle(new SolidColorBrush(Color.FromArgb(0x80, 0xA0, 0xFF, 0xA0)),
                new Rect(plotLeft, 0, Math.Clamp(sx - plotLeft, 0, plotWidth), ylow));
        }

        if (hasE)
        {
            var left = Math.Clamp(ex, plotLeft, wholeWidth);
            context.FillRectangle(new SolidColorBrush(Color.FromArgb(0x40, 0xFF, 0xFF, 0xA0)),
                new Rect(left, 0, Math.Max(wholeWidth - left, 0), ylow));
        }

        if (hasS && hasC)
        {
            var left = Math.Clamp(sx, plotLeft, plotLeft + plotWidth);
            var right = Math.Clamp(cx, plotLeft, plotLeft + plotWidth);
            context.FillRectangle(new SolidColorBrush(Color.FromArgb(0x40, 0x80, 0x80, 0xFF)),
                new Rect(left, WaveHeight / 2.0, Math.Max(right - left, 0), WaveHeight / 2.0));
        }

        var mid = WaveHeight / 2.0;
        var gap = (mid - 24) / 3.0;
        var pSy = 24.0;
        var pOy = 24 + gap;
        var pPy = 24 + (gap * 2);
        var pCy = mid;
        var pEy = 24.0;

        if (hasS)
        {
            DrawVLine(context, sx, 0, ylow, Color.FromRgb(0x60, 0x00, 0x60));
            DrawCenteredBottom(context, "L", sx, pSy, Color.FromRgb(0x60, 0x00, 0x60), 18);
            if (!SetS)
            {
                DrawTriangle(context, sx, Color.FromRgb(0x00, 0xA0, 0x00));
            }
        }

        if (hasE)
        {
            DrawVLine(context, ex, 0, ylow, Color.FromRgb(0x00, 0x00, 0x60));
            DrawCenteredBottom(context, "R", ex, pEy, Color.FromRgb(0x00, 0x00, 0x60), 18);
        }

        if (hasO)
        {
            DrawVLine(context, ox, pOy, ylow, Color.FromRgb(0x00, 0xCF, 0x00));
            DrawCenteredBottom(context, T("Ovl"), ox, pOy, Color.FromRgb(0x00, 0xCF, 0x00), 18);
        }

        if (hasP)
        {
            DrawVLine(context, px, pPy, ylow, Colors.Red);
            DrawCenteredBottom(context, T("Pre"), px, pPy, Colors.Red, 18);
            if (!SetP)
            {
                DrawTriangle(context, px, Colors.Red);
            }
        }

        if (hasC)
        {
            DrawVLine(context, cx, pCy, ylow, Color.FromRgb(0x80, 0x80, 0xFF));
            DrawCenteredBottom(context, T("Con"), cx, pCy, Color.FromRgb(0x80, 0x80, 0xFF), 18);
        }
    }

    private void DrawPower(DrawingContext context, double plotLeft, double plotWidth, double top)
    {
        var height = PowerHeight;
        if (height <= 0 || _powerValues.Length == 0)
        {
            return;
        }

        var min = _powerMin;
        var max = _powerMax;
        if (max <= min)
        {
            max = min + 1;
        }
        else if (max - min < 1)
        {
            // 恒定音量（例如纯正弦）时 min/max 只差零点几 dB；若直接按 min..max 拉伸，
            // 浮点噪声会被放大成占满整块面板的锯齿。小于 1dB 时按中点 ±0.5dB 显示。
            var middle = (min + max) / 2;
            min = middle - 0.5;
            max = middle + 0.5;
        }

        var pen = new Pen(new SolidColorBrush(PowerColor), 1);
        var frames = _powerValues.Length;

        // 每个功率值代表 PowerFrameSeconds 的时间跨度；该设置可能为 0（旧版允许），
        // 此时退化为"整段时间均分到所有帧"，避免除零。
        var duration = _wav?.DurationSeconds ?? 0;
        var frameSeconds = PowerFrameSeconds > 1e-9
            ? PowerFrameSeconds
            : (duration > 0 ? duration / frames : 1);

        var pps = PixelsPerSecond;
        var viewStart = _scrollSeconds;
        var viewEnd = viewStart + ViewSeconds;

        // 只遍历可见区间（含左右各一帧，保证曲线在边界处连续）。
        var first = (int)Math.Floor(viewStart / frameSeconds);
        var last = (int)Math.Ceiling(viewEnd / frameSeconds);
        first = Math.Clamp(first, 0, frames - 1);
        last = Math.Clamp(last, 0, frames - 1);

        Point? previous = null;
        for (var i = first; i <= last; i++)
        {
            var db = _powerValues[i];
            var x = plotLeft + (((i * frameSeconds) - viewStart) * pps);
            x = Math.Clamp(x, plotLeft, plotLeft + plotWidth);
            var y = top + height - ((db - min) / (max - min) * height);
            var point = new Point(x, Math.Clamp(y, top, top + height));
            if (previous is { } p)
            {
                context.DrawLine(pen, p, point);
            }

            previous = point;
        }

        DrawRightText(context, ((int)max).ToString(CultureInfo.InvariantCulture), (int)top + 4, Ink, 8);
        DrawRightText(context, ((int)((max + min) / 2)).ToString(CultureInfo.InvariantCulture),
            (int)(top + (height / 2)) - 5, Ink, 8);
        DrawRightText(context, ((int)min).ToString(CultureInfo.InvariantCulture), (int)(top + height) - 12, Ink, 8);
    }

    private (double[] Values, double Min, double Max) ComputePower(WavData wav)
    {
        var values = PowerAnalyzer.Compute(wav, new PowerOptions
        {
            FrameSeconds = PowerFrameSeconds,
            WindowSeconds = PowerWindowSeconds,
            PreEmphasis = PowerPreEmphasis,
            Window = PowerWindowType,
        });
        var min = double.MaxValue;
        var max = double.MinValue;
        foreach (var value in values)
        {
            min = Math.Min(min, value);
            max = Math.Max(max, value);
        }

        if (min < 0)
        {
            min = 0;
        }

        return (values, min, max);
    }

    private void DrawF0(DrawingContext context, double plotLeft, double plotWidth, double top)
    {
        var height = F0Height;
        if (height <= 0)
        {
            return;
        }

        var (min, max) = F0Display.ComputeRange(_pitchValues, F0MinHz, F0MaxHz, F0FixRange);
        if (F0UseSemitone)
        {
            min = HzToSemitone(min);
            max = HzToSemitone(max);
        }

        if (max <= min)
        {
            max = min + 1;
        }

        double MapY(double value)
            => top + height - 2 - ((value - min) / (max - min) * (height - 4));

        // 旧版 f0(showToneLine)（proc-setParam.tcl:8015-8021）：每个半音一条横线，
        // 黑键 #50c0f0 + stipple gray50（≈0x80 透明度），白键 #f0c0a0 不透明。
        // 同一段的 $v(toneLineColor)（8015）在旧版里是被注释掉的，因此这里按旧版硬编码，
        // ToneLineColor 属性保留给 MainWindow/Settings 写入，但不再影响这两条参考线。
        if (F0ShowToneLines)
        {
            const uint blackKeyRgb = 0x50C0F0;
            const uint whiteKeyRgb = 0xF0C0A0;
            for (var semitone = Math.Ceiling(min); semitone <= max; semitone++)
            {
                var y = MapY(semitone);
                var pitchClass = ((int)semitone % 12 + 12) % 12;
                var isBlackKey = pitchClass is 1 or 3 or 6 or 8 or 10;
                var rgb = isBlackKey ? blackKeyRgb : whiteKeyRgb;
                var argb = F0Display.ToneLineArgb(rgb, isBlackKey);
                var color = Color.FromArgb(
                    (byte)(argb >> 24),
                    (byte)(argb >> 16),
                    (byte)(argb >> 8),
                    (byte)argb);
                context.DrawLine(new Pen(new SolidColorBrush(color), 1),
                    new Point(plotLeft, y), new Point(plotLeft + plotWidth, y));
            }
        }

        // 旧版 f0(showTgtLine)：目标音高红色横线 + 左侧音名。
        if (F0ShowTargetLine)
        {
            var target = F0UseSemitone ? HzToSemitone(F0TargetHz) : F0TargetHz;
            var y = MapY(target);
            var text = F0UseSemitone
                ? SemitoneName(target)
                : ((int)F0TargetHz).ToString(CultureInfo.InvariantCulture);
            var formatted = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface("Tahoma"), 12, new SolidColorBrush(TargetF0Color));
            context.DrawText(formatted, new Point(plotLeft + 2, y - formatted.Height));
            context.DrawLine(new Pen(new SolidColorBrush(TargetF0Color), 1),
                new Point(plotLeft + formatted.Width + 4, y), new Point(plotLeft + plotWidth, y));
        }

        // 数据点：旧版是 3x3 的蓝色小方块，不是折线。
        if (_pitchValues.Length > 0)
        {
            var brush = new SolidColorBrush(F0Color);
            var viewStart = _scrollSeconds;
            var viewLength = Math.Max(ViewSeconds, 1e-6);
            for (var i = 0; i < _pitchValues.Length; i++)
            {
                var hz = _pitchValues[i];
                if (hz <= 0)
                {
                    continue;
                }

                var time = i * _pitchFrameSeconds;
                if (time < viewStart || time > viewStart + viewLength)
                {
                    continue;
                }

                var value = F0UseSemitone ? HzToSemitone(hz) : hz;
                if (value < min || value > max)
                {
                    continue;
                }

                var x = plotLeft + ((time - viewStart) / viewLength * plotWidth);
                var y = MapY(value) - 2;
                context.FillRectangle(brush, new Rect(x - 2, y, 3, 3));
            }
        }

        var maxLabel = F0UseSemitone
            ? SemitoneName(max)
            : ((int)max).ToString(CultureInfo.InvariantCulture);
        var minLabel = F0UseSemitone
            ? SemitoneName(min)
            : ((int)min).ToString(CultureInfo.InvariantCulture);

        if (F0UseSemitone)
        {
            // 旧版 myAxis（proc-setParam.tcl:4748-4794）在 semitone 模式下不画三条数字，
            // 而是在 y 轴列里画钢琴卷帘（左半键盘 + 右半黑键横线/音名）。
            DrawPianoRoll(context, top, height, min, max);
            return;
        }

        DrawRightText(context, maxLabel, (int)top + 4, Ink, 8);
        var middle = (min + max) / 2;
        DrawRightText(context, F0UseSemitone ? SemitoneName(middle) : ((int)middle).ToString(CultureInfo.InvariantCulture),
            (int)(top + (height / 2)) - 5, Ink, 8);
        DrawRightText(context, minLabel, (int)(top + height) - 12, Ink, 8);
    }

    /// <summary>
    /// 旧版 myAxis 的钢琴卷帘（semitone 模式，proc-setParam.tcl:4748-4794）：
    /// 纵轴列左半是键盘（黑键 #d0d0d0 短块），右半是黑键横线和 C 音名；
    /// E/F、B/C 的分界横线贯穿整个轴宽；最低一个可见音再单独标注音名。
    /// 只在 <see cref="F0UseSemitone"/> 时调用，和旧版一样替换掉三条数字刻度。
    /// </summary>
    private void DrawPianoRoll(DrawingContext context, double top, double height, double min, double max)
    {
        if (height <= 0 || max <= min)
        {
            return;
        }

        // 旧版 $v(yaxisw)=40，kokkenW = width/2 = 20。
        var axisWidth = (double)YAxisWidth;
        var keyWidth = axisWidth / 2;
        var blackKeyBrush = new SolidColorBrush(Color.FromRgb(0xD0, 0xD0, 0xD0));
        var linePen = new Pen(new SolidColorBrush(Ink), 1);
        var whiteLinePen = new Pen(Brushes.White, 1);

        // MapY 与上面的音高数据/横线保持一致（上下各留 2px 余量）。
        double MapY(double semitone) => top + height - 2 - ((semitone - min) / (max - min) * (height - 4));
        var halfStep = (height - 4) / (max - min) / 2;

        // 只画可见范围内的半音；范围由用户设置，正常 30–60 个音。
        var first = (int)Math.Ceiling(min);
        var last = (int)Math.Floor(max);
        if (last < first)
        {
            return;
        }

        if (last - first > 512)
        {
            last = first + 512;
        }

        for (var semitone = first; semitone <= last; semitone++)
        {
            var y = MapY(semitone);
            var pitchClass = ((semitone % 12) + 12) % 12;
            if (pitchClass is 1 or 3 or 6 or 8 or 10)
            {
                // 黑键：键盘区左侧一块短矩形（高度最多 10px，与旧版 kokkenHH 一致）。
                var halfBlock = Math.Min(halfStep, 10);
                context.FillRectangle(blackKeyBrush,
                    new Rect(0, y - halfBlock, keyWidth, (halfBlock * 2) + 1));
                context.DrawLine(linePen, new Point(keyWidth, y), new Point(axisWidth, y));
            }
            else if (pitchClass is 4 or 11)
            {
                // E/F、B/C 是白键分界：旧版在 y1 - kokken（半音）处画整宽黑线。
                var boundaryY = y - halfStep;
                context.DrawLine(linePen, new Point(0, boundaryY), new Point(axisWidth, boundaryY));
            }
            else if (pitchClass == 0)
            {
                DrawAxisKeyLabel(context, $"C{(semitone / 12) - 1}", keyWidth, y, Ink);
            }
        }

        // 旧版 first 标记的是“最低一个可见音”：若不是 C，补一条白线和音名。
        var lowestClass = ((first % 12) + 12) % 12;
        if (lowestClass != 0)
        {
            var y = MapY(first);
            context.DrawLine(whiteLinePen, new Point(keyWidth, y), new Point(axisWidth, y));
            DrawAxisKeyLabel(context, SemitoneName(first), keyWidth, y, Ink);
        }
    }

    /// <summary>钢琴卷帘右侧的音名：Tk 的 <c>-anchor w</c> 等价于垂直居中、左对齐。</summary>
    private static void DrawAxisKeyLabel(DrawingContext context, string text, double x, double centerY, Color color)
    {
        var formatted = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface("Tahoma"), 8, new SolidColorBrush(color));
        context.DrawText(formatted, new Point(x, centerY - (formatted.Height / 2)));
    }

    private static double HzToSemitone(double hz)
        => hz <= 0 ? 0 : 69 + (12 * Math.Log2(hz / 440d));

    private static string SemitoneName(double semitone)
    {
        var rounded = (int)Math.Round(semitone);
        string[] names = ["C", "C#", "D", "D#", "E", "F", "F#", "G", "G#", "A", "A#", "B"];
        var octave = (rounded / 12) - 1;
        var pitchClass = ((rounded % 12) + 12) % 12;
        return names[pitchClass] + octave.ToString(CultureInfo.InvariantCulture);
    }

    private void DrawTimeAxis(DrawingContext context, int top, double plotLeft, double plotWidth)
    {
        if (TimeAxisBars)
        {
            DrawBarAxis(context, top, plotLeft, plotWidth);
            return;
        }

        var pps = PixelsPerSecond;
        var step = NiceStep(pps);
        var start = Math.Ceiling(_scrollSeconds / step) * step;
        if (start <= _scrollSeconds + 1e-9)
        {
            start += step;
        }
        var ink = new SolidColorBrush(Ink);
        var pen = new Pen(ink, 1);
        for (var t = start; t <= _scrollSeconds + (plotWidth / pps) + 1e-9; t += step)
        {
            var x = plotLeft + ((t - _scrollSeconds) * pps);
            context.DrawLine(pen, new Point(x, top), new Point(x, top + 5));
            var text = new FormattedText(t.ToString("0.###", CultureInfo.InvariantCulture),
                CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface("Tahoma"), 11, ink);
            if (x + text.Width < Bounds.Width)
            {
                context.DrawText(text, new Point(x + 2, top + 4));
            }
        }
    }

    private void DrawBarAxis(DrawingContext context, int top, double plotLeft, double plotWidth)
    {
        var pps = PixelsPerSecond;
        var beatPixels = pps * 60d / Math.Max(Bpm, 1);
        if (beatPixels <= 0)
        {
            return;
        }

        var offsetPixels = BpmOffsetSeconds * pps;
        var startBeat = (int)Math.Floor((_scrollSeconds * pps - offsetPixels) / beatPixels) - 1;
        var endTime = _scrollSeconds + (plotWidth / pps);
        var endBeat = (int)Math.Ceiling((endTime * pps - offsetPixels) / beatPixels) + 1;
        var textBrush = new SolidColorBrush(Ink);
        var shortBottom = top + (TimeHeight / 4d);
        var bottom = top + (TimeHeight / 2d);

        for (var beat = startBeat; beat <= endBeat; beat++)
        {
            var x = plotLeft + (offsetPixels + (beat * beatPixels)) - (_scrollSeconds * pps);
            if (x < plotLeft - 2 || x > plotLeft + plotWidth + 2)
            {
                continue;
            }

            if (beat % 4 == 0)
            {
                context.DrawLine(new Pen(new SolidColorBrush(Color.FromRgb(0x90, 0x90, 0x90)), 1),
                    new Point(x, top), new Point(x, bottom));
                var label = new FormattedText((beat / 4).ToString(CultureInfo.InvariantCulture),
                    CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                    new Typeface("Tahoma"), 11, textBrush);
                context.DrawText(label, new Point(x + 2, top + 2));
            }
            else
            {
                context.DrawLine(new Pen(new SolidColorBrush(Color.FromRgb(0xB0, 0xB0, 0xB0)), 1),
                    new Point(x, top), new Point(x, bottom));
            }

            if (beatPixels / 2 >= 25)
            {
                var eighth = x + (beatPixels / 2);
                context.DrawLine(new Pen(new SolidColorBrush(Colors.Blue), 1),
                    new Point(eighth, top), new Point(eighth, shortBottom));
            }

            if (beatPixels / 4 >= 25)
            {
                var sixteenth = x + (beatPixels / 4);
                context.DrawLine(new Pen(new SolidColorBrush(Color.FromRgb(0xA0, 0x00, 0xA0)), 1),
                    new Point(sixteenth, top), new Point(sixteenth, shortBottom));
                sixteenth += beatPixels / 2;
                context.DrawLine(new Pen(new SolidColorBrush(Color.FromRgb(0xA0, 0x00, 0xA0)), 1),
                    new Point(sixteenth, top), new Point(sixteenth, shortBottom));
            }
        }

        context.DrawLine(new Pen(new SolidColorBrush(Ink), 1),
            new Point(plotLeft, top), new Point(plotLeft + plotWidth, top));
    }

    private static double NiceStep(double pps)
    {
        var raw = 60.0 / Math.Max(pps, 1);
        double[] steps = [0.05, 0.1, 0.2, 0.5, 1, 2, 5, 10, 15, 30, 60, 120, 300];
        foreach (var step in steps)
        {
            if (step >= raw)
            {
                return step;
            }
        }

        return 600;
    }

    private void DrawHLine(DrawingContext context, int x1, int y, double x2, double width)
    {
        var pen = new Pen(new SolidColorBrush(Ink), 1);
        context.DrawLine(pen, new Point(x1, y), new Point(width, y));
    }

    private void DrawVLine(DrawingContext context, double x, double y1, double y2, Color color)
    {
        context.DrawLine(new Pen(new SolidColorBrush(color), 1), new Point(x, y1), new Point(x, y2));
    }

    private void DrawTriangle(DrawingContext context, double x, Color color)
    {
        var geometry = new StreamGeometry();
        using (var g = geometry.Open())
        {
            g.BeginFigure(new Point(x - 5, 0), true);
            g.LineTo(new Point(x + 5, 0));
            g.LineTo(new Point(x, 10));
            g.EndFigure(true);
        }

        context.DrawGeometry(new SolidColorBrush(color), null, geometry);
    }

    private void DrawRightText(DrawingContext context, string text, double y, Color color, double size)
    {
        var brush = new SolidColorBrush(color);
        var formatted = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface("Tahoma"), size, brush);
        context.DrawText(formatted, new Point(YAxisWidth - formatted.Width, y));
    }

    private void DrawLeftText(DrawingContext context, string text, double x, double y, Color color, double size)
    {
        var formatted = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface("Tahoma"), size, new SolidColorBrush(color));
        context.DrawText(formatted, new Point(x, y));
    }

    private void DrawCenteredBottom(DrawingContext context, string text, double x, double y, Color color, double size)
    {
        var formatted = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface("Tahoma"), size, new SolidColorBrush(color));
        context.DrawText(formatted, new Point(x - (formatted.Width / 2), y - formatted.Height));
    }

    private void RebuildBitmap()
    {
        if (_wav is null || Bounds.Width <= 0 || Bounds.Height <= 0)
        {
            return;
        }

        var width = (int)Math.Round(PlotWidth);
        var height = Math.Max(WaveHeight, 1);
        if (width <= 0)
        {
            return;
        }

        var pps = PixelsPerSecond;
        var startSample = (int)Math.Clamp(_scrollSeconds * _wav.SampleRate, 0, Math.Max(_wav.FrameCount - 1, 0));
        var endSecond = Math.Min(_scrollSeconds + (width / pps), _wav.DurationSeconds);
        var endSample = (int)Math.Clamp((endSecond * _wav.SampleRate) - 1, startSample, Math.Max(_wav.FrameCount - 1, 0));

        var result = WaveformRenderer.Render(_wav, new WaveformRenderOptions
        {
            Width = width,
            Height = height,
            StartSample = startSample,
            EndSample = endSample,
            Limit = WaveScale,
            Background = 0x00000000,
            WaveColor = ToArgb(WaveColor),
            ZeroLineColor = 0xFF000000,
        });

        ReplaceBitmap(ref _waveBitmap, result.Pixels, result.Width, result.Height);
        _waveRenderedWidth = width;
        _waveRenderedHeight = height;

        // 閻熸瑥妫楀ù姗€宕ｅΟ鍦晩闁归潧绉瑰〒鍓佹啺娓氣偓閸ｅ摜绮诲Δ鍜佹殽閻?F0
        // 频谱/F0/能量任一可见都要重算分析结果；只开能量时也必须进来，否则功率面板永远是空的。
        if (ShowSpectrum || ShowF0 || ShowPower)
        {
            RebuildAnalysis();
        }

        InvalidateVisual();
    }

    private async void RebuildAnalysis()
    {
        if (_wav is null || Bounds.Width <= 0)
        {
            return;
        }

        var version = ++_analysisVersion;
        var wav = _wav;
        var width = (int)Math.Round(PlotWidth);
        if (width <= 0)
        {
            return;
        }

        if (ShowSpectrum)
        {
            var spectrumHeight = Math.Max(SpectrumHeight, 1);
            var fullWidth = Math.Clamp((int)(wav.DurationSeconds * 100), 400, 2000);
            var key = SpectrumKey() + "/" + spectrumHeight;
            if (_spectrumKey != key || _specBitmap is null)
            {
                var full = await Task.Run(() => SpectrogramRenderer.Render(wav, 0, wav.DurationSeconds, fullWidth,
                    spectrumHeight, SpectrumOptions));
                if (version != _analysisVersion)
                {
                    return;
                }

                ReplaceBitmap(ref _specBitmap, full, fullWidth, spectrumHeight);
                _spectrumKey = key;
            }
        }

        if (ShowPower && _powerValues.Length == 0)
        {
            var power = await Task.Run(() => ComputePower(wav));
            if (version != _analysisVersion)
            {
                return;
            }

            _powerValues = power.Values;
            _powerMin = power.Min;
            _powerMax = power.Max;
        }

        if (ShowF0)
        {
            var cacheValid = ReferenceEquals(_pitchSourceWav, wav) &&
                             Math.Abs(_pitchFrameSeconds - F0FrameSeconds) < 1e-9 &&
                             Math.Abs(_pitchWindowSeconds - F0WindowSeconds) < 1e-9 &&
                             Math.Abs(_pitchAnalysisMinHz - F0AnalysisMinHz) < 1e-9 &&
                             Math.Abs(_pitchAnalysisMaxHz - F0AnalysisMaxHz) < 1e-9 &&
                             string.Equals(_pitchMethod, F0Method, StringComparison.OrdinalIgnoreCase);
            if (!cacheValid)
            {
                var frame = F0FrameSeconds;
                var window = F0WindowSeconds;
                var method = F0Method;
                var minHz = F0AnalysisMinHz;
                var maxHz = F0AnalysisMaxHz;
                var series = await Task.Run(() => PitchRenderer.EstimateF0Series(
                    wav, frame, window, method, minHz, maxHz));
                if (version != _analysisVersion)
                {
                    return;
                }

                _pitchValues = series;
                _pitchFrameCount = series.Length;
                _pitchSourceWav = wav;
                _pitchFrameSeconds = frame;
                _pitchWindowSeconds = window;
                _pitchAnalysisMinHz = minHz;
                _pitchAnalysisMaxHz = maxHz;
                _pitchMethod = method;
            }
        }

        InvalidateVisual();
    }

    private string SpectrumKey()
        => $"{SpectrumOptions.FftLength}/{SpectrumOptions.WindowLength}/{SpectrumOptions.Window}/" +
           $"{SpectrumOptions.TopFrequency}/{SpectrumOptions.PreEmphasis}/" +
           $"{SpectrumOptions.Brightness}/{SpectrumOptions.Contrast}/{SpectrumOptions.Colormap}";

    private static uint ToArgb(Color color)
        => 0xFF000000u | ((uint)color.R << 16) | ((uint)color.G << 8) | color.B;

    private static void ReplaceBitmap(ref WriteableBitmap? target, byte[] pixels, int width, int height)
    {
        if (width <= 0 || height <= 0 || pixels.Length < width * height * 4)
        {
            return;
        }

        var bitmap = new WriteableBitmap(new PixelSize(width, height), new Vector(96, 96),
            PixelFormat.Bgra8888, AlphaFormat.Premul);
        using (var buffer = bitmap.Lock())
        {
            var stride = width * 4;
            for (var y = 0; y < height; y++)
            {
                Marshal.Copy(pixels, y * stride, IntPtr.Add(buffer.Address, y * buffer.RowBytes), stride);
            }
        }

        var old = target;
        target = bitmap;
        old?.Dispose();
    }

    private ParamValues ReadValues()
    {
        var entry = _entry!;
        var length = _wav?.DurationSeconds ?? 0;
        var s = entry.S.Value / 1000d;
        var o = s + (entry.O.Value / 1000d);
        var p = s + (entry.P.Value / 1000d);
        // 空 C/E 表示“该参数不存在”，不参与夹取（proc-setParam.tcl:8553/8556/8573/8576/8593/8599
        // 的 [array names paramS ...] 守卫）。C 用 +∞ 表示无上界；E 用文件末尾。
        var c = entry.C.IsEmpty ? double.PositiveInfinity : s + (entry.C.Value / 1000d);

        // 记法在拖动开始时锁定（_writePositiveE），否则负记法条目一旦被写成正值，
        // 下一帧这里按符号判定就会翻成正记法，右边界瞬间跳到文件末尾。
        var positiveE = _dragKind is not null ? _writePositiveE : EffectivePositiveE;
        var e = entry.E.IsEmpty
            ? length
            : positiveE ? length - (entry.E.Value / 1000d) : s + (entry.E.Value / -1000d);
        return new ParamValues(s, o, p, c, e, !positiveE);
    }

    /// <summary>
    /// 把 <see cref="ReadValues"/> 的“无约束”标记（C=+∞）折算成约束函数能安全使用的有限值，
    /// 并处理“拖动原本为空的 C”这一情况（旧版 setParam 8497-8498 + 8612 会把它创建在拖动位置）。
    /// </summary>
    private static ParamValues ForConstraints(
        ParamValues values, ParamKind kind, double seconds, ParamConstraintOptions options)
    {
        var input = values;
        if (double.IsPositiveInfinity(input.C))
        {
            input = input with { C = options.SoundLength };
        }

        if (kind == ParamKind.C && double.IsPositiveInfinity(values.C))
        {
            input = input with { C = Math.Clamp(seconds, 0, options.SoundLength) };
        }

        return input;
    }

    private void WriteValues(ParamValues values, bool positiveE, ParamKind? changedKind = null)
    {
        var entry = _entry!;

        // 整数毫秒模式下按毫秒取整：否则 "O = 90ms" 会因为 (0.49-0.40)*1000 = 89.999… 掉成 89.999。
        double ToMs(double seconds) => IntegerMilliseconds
            ? Math.Round(seconds * 1000d, MidpointRounding.AwayFromZero)
            : seconds * 1000d;

        var sMs = ToMs(values.S);

        // 旧版 paramS2paramU（proc-setParam.tcl:8369-8374）只写 paramS 里存在的字段：
        // 原本空的 O/P/C/E 保持空，只有本次被拖动/输入的字段才允许新建（如拖 C 写 C）。
        if (!entry.S.IsEmpty || changedKind == ParamKind.S)
        {
            entry.S = OtoValue.FromValue(sMs);
        }

        if (!entry.O.IsEmpty || changedKind == ParamKind.O)
        {
            entry.O = OtoValue.FromValue(ToMs(values.O) - sMs);
        }

        if (!entry.P.IsEmpty || changedKind == ParamKind.P)
        {
            entry.P = OtoValue.FromValue(ToMs(values.P) - sMs);
        }

        if (!entry.C.IsEmpty || changedKind == ParamKind.C)
        {
            entry.C = OtoValue.FromValue(ToMs(values.C) - sMs);
        }

        // E 原本是空的（该行没有右空白值）就不要凭空造一个出来；拖 E 时允许新建。
        if (!entry.E.IsEmpty || changedKind == ParamKind.E)
        {
            entry.E = OtoValue.FromValue(RightBlankNotation.EncodeWrite(
                values.S, values.E, _wav!.DurationSeconds, positiveE, IntegerMilliseconds));
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);

        var point = e.GetCurrentPoint(this);
        var position = point.Position;

        // 右键：只记录菜单锚点（旧版 PopUpMenu 的 $x，proc-setParam.tcl:793/8776）。
        // y 轴右键由 OnCanvasContextRequested 转成 BpmSettingsRequested。
        if (point.Properties.IsRightButtonPressed)
        {
            _contextAnchorSeconds = _wav is null
                ? 0
                : Math.Clamp(SecondsAt(position.X), 0, _wav.DurationSeconds);
            return;
        }

        // 左键点时间轴：旧版 bind $cYaxis <ButtonRelease-1> 在 Sec./Bar 间切换
        // （setParam.tcl:554-562；只在 y >= 各面板高度和 时生效）。
        if (point.Properties.IsLeftButtonPressed && IsTimeAxisHit(position))
        {
            TimeAxisBars = !TimeAxisBars;
            InvalidateVisual();
            TimeAxisChanged?.Invoke();
            e.Handled = true;
            return;
        }

        // 面板分界线：按下即开始拖拽调整面板高度（旧版 changeMouseCursor:694 +
        // <B1-Motion>:709-738 + <ButtonRelease-1>:740-776；这里按任务要求用 ±3px）。
        if (point.Properties.IsLeftButtonPressed && BoundaryAt(position.Y) is { } boundary)
        {
            BeginPanelResize(boundary, position.Y);
            e.Pointer.Capture(this);
            e.Handled = true;
            return;
        }

        if (_entry is null || _wav is null)
        {
            return;
        }

        // 中键：命中参数线时播放 0..该线（旧版中键行为）；不改变选中/拖动状态。
        if (point.Properties.IsMiddleButtonPressed)
        {
            var middleHit = HitTestParam(position.X);
            if (middleHit is not null)
            {
                PlayFromSTo(middleHit.Value);
                e.Handled = true;
            }

            return;
        }

        if (!point.Properties.IsLeftButtonPressed)
        {
            return;
        }

        var hit = HitTestParam(position.X);
        if (hit is null)
        {
            var seconds = SecondsAt(position.X);
            if (TimingAdjustMode)
            {
                EditStarted?.Invoke();
                var values = ReadValues();
                var options = new ParamConstraintOptions
                {
                    SoundLength = _wav.DurationSeconds,
                    PushOthers = BlankBroom,
                    MoveSMovesOthers = false,
                    MovePMovesOthers = SetP == false,
                    AllowNegativeO = AllowNegativeO,
                    IntegerMilliseconds = IntegerMilliseconds,
                };
                var result = ParamConstraints.Apply(
                    ForConstraints(values, ParamKind.P, seconds, options), ParamKind.P, seconds, options);
                WriteValues(result, EffectivePositiveE, ParamKind.P);
                EntryValuesChanged?.Invoke();
                InvalidateVisual();
                e.Handled = true;
                return;
            }

            if (ClickPlayRangeMode)
            {
                // 旧版 clickPlayRange（proc-setParam.tcl:4514-4525）只让 paramS 里实际存在的
                // S/C/E/P/O 参与左右最近点计算；S 始终参与，空字段不参与。
                var values = ReadValues();
                var entry = _entry;
                var candidates = new List<double>(5) { values.S };
                if (!entry.O.IsEmpty) candidates.Add(values.O);
                if (!entry.P.IsEmpty) candidates.Add(values.P);
                if (!entry.C.IsEmpty) candidates.Add(values.C);
                if (!entry.E.IsEmpty) candidates.Add(values.E);

                var left = 0d;
                var right = _wav.DurationSeconds;
                foreach (var candidate in candidates)
                {
                    if (candidate <= seconds && candidate > left)
                    {
                        left = candidate;
                    }

                    if (candidate >= seconds && candidate < right)
                    {
                        right = candidate;
                    }
                }

                if (right > left)
                {
                    ClickPlayRangeRequested?.Invoke(left, right);
                    e.Handled = true;
                }
            }

            return;
        }

        _dragKind = hit;
        _writePositiveE = EffectivePositiveE;
        EditStarted?.Invoke();
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var position = e.GetPosition(this);
        var x = position.X;
        _pointerSeconds = _wav is null
            ? 0
            : Math.Clamp(SecondsAt(x), 0, _wav.DurationSeconds);

        // 拖拽面板分界线（旧版 <B1-Motion> 起 resizingAxis，setParam.tcl:709-738；
        // 旧版在松手时才重排，这里按“起始高度 + 指针位移”计算，避免 PanelTop 变化导致自加速）。
        if (_resizeBoundary >= 0)
        {
            Cursor = SizeNsCursor;
            ResizePanelTo(position.Y);
            return;
        }

        UpdateCursor(position);

        if (_dragKind is null || _entry is null || _wav is null)
        {
            return;
        }

        var seconds = Math.Clamp(SecondsAt(x), 0, _wav.DurationSeconds);
        var kind = _dragKind.Value;
        var values = ReadValues();
        var options = BuildConstraintOptions(kind);
        var result = ParamConstraints.Apply(ForConstraints(values, kind, seconds, options), kind, seconds, options);

        WriteValues(result, _writePositiveE, kind);
        EntryValuesChanged?.Invoke();
        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_resizeBoundary >= 0)
        {
            _resizeBoundary = -1;
            _resizeNextPanel = -1;
            e.Pointer.Capture(null);
            Cursor = ArrowCursor;
            // 高度变了：波形/频谱位图必须按新高度重建，否则会被拉伸成“很奇怪”的比例。
            RebuildBitmap();
            UpdateCursor(e.GetPosition(this));
            // 通知主窗口重新布局并持久化面板高度（ui-state.json）。
            HeightRequested?.Invoke();
        }

        if (_dragKind is not null)
        {
            _dragKind = null;
            _writePositiveE = true;
            e.Pointer.Capture(null);
        }
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        // 旧版 changeMouseCursor（setParam.tcl:694-706）：离开画布恢复箭头。
        if (_resizeBoundary < 0)
        {
            Cursor = ArrowCursor;
        }
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        var delta = e.Delta.Y;
        if (delta == 0)
        {
            return;
        }

        var position = e.GetPosition(this);
        var up = delta > 0;

        // Control+Shift：纵向调整鼠标所在面板的高度（旧版 bind <Control-Shift-MouseWheel>）。
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control) && e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            AdjustPanelHeight(position.Y, up ? 20 : -20);
            e.Handled = true;
        }
        else if (e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            Zoom(up, SecondsAt(position.X));
            e.Handled = true;
        }
        else if (e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            FileStepRequested?.Invoke(up ? -1 : 1);
            e.Handled = true;
        }
        else if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            ScrollBy(-delta * (ViewSeconds / 10));
            e.Handled = true;
        }
        else
        {
            // 旧版 <MouseWheel>：上 = 前一行（prevList），下 = 后一行（nextList）。
            RowStepRequested?.Invoke(up ? -1 : 1);
            e.Handled = true;
        }
    }

    /// <summary>
    /// 旧版 Control+Shift+滚轮：按鼠标所在面板调整高度 ±<paramref name="delta"/>px。
    /// 只改自身字段并重绘；高度不小于 <see cref="MinPanelHeight"/>（旧版 *hmin=50）；
    /// 其它面板变高时从波形高度里扣，保证总高度不超过画布高度。
    /// </summary>
    private void AdjustPanelHeight(double y, int delta)
    {
        if (Bounds.Height <= 0)
        {
            return;
        }

        var panel = PanelAt(y);
        if (panel < 0)
        {
            return;
        }

        var current = PanelHeight(panel);
        if (current <= 0)
        {
            return;
        }

        SetPanelHeight(panel, current + delta);
        // 高度变了：按新高度重建波形/频谱位图（否则旧位图只是被拉伸）。
        RebuildBitmap();
        InvalidateVisual();
        // 通知主窗口重新布局并持久化面板高度（ui-state.json）。
        HeightRequested?.Invoke();
    }

    /// <summary>
    /// 把第 <paramref name="panel"/> 个面板的高度设为 <paramref name="next"/>（夹到最小高度），
    /// 其它面板变高时从波形高度里扣，保证总高度不超过画布高度（与原 AdjustPanelHeight 同逻辑）。
    /// 供 Ctrl+Shift+滚轮与鼠标拖动面板分界线共用。
    /// </summary>
    private void SetPanelHeight(int panel, int next)
    {
        var boundsHeight = Bounds.Height;
        if (boundsHeight <= 0)
        {
            return;
        }

        var current = PanelHeight(panel);
        if (current <= 0)
        {
            return;
        }

        next = Math.Max(MinPanelHeight, next);
        if (next == current)
        {
            return;
        }

        // 本窗口把波形当作“剩余高度”的接收者（见 MainWindow.LayoutPanels）：
        // 其它面板变高时从波形里扣掉同样的高度，避免总高度超过画布而被裁掉。
        var total = TotalHeight + (next - current);
        if (total > (int)boundsHeight)
        {
            var over = total - (int)boundsHeight;
            if (panel == 0 || !ShowWave)
            {
                return;
            }

            var newWaveHeight = WaveHeight - over;
            if (newWaveHeight < MinPanelHeight)
            {
                return;
            }

            WaveHeight = newWaveHeight;
        }

        switch (panel)
        {
            case 0:
                WaveHeight = next;
                break;
            case 1:
                SpectrumHeight = next;
                break;
            case 2:
                PowerHeight = next;
                break;
            case 3:
                F0Height = next;
                break;
        }

        InvalidateVisual();
    }

    /// <summary>开始拖动面板分界线：记录起始高度/位置，移动时按位移解析，避免面板顶部变化造成自加速。</summary>
    private void BeginPanelResize(int boundary, double y)
    {
        _resizeBoundary = boundary;
        _resizeStartY = y;
        for (var i = 0; i < 4; i++)
        {
            _resizeStartHeights[i] = PanelHeight(i);
        }

        _resizeNextPanel = -1;
        for (var i = boundary + 1; i < 4; i++)
        {
            if (PanelHeight(i) > 0)
            {
                _resizeNextPanel = i;
                break;
            }
        }

        _resizeTotalAtStart = TotalHeight;
    }

    /// <summary>
    /// 拖动面板分界线（旧版 &lt;B1-Motion&gt;/&lt;ButtonRelease-1&gt;，setParam.tcl:709-776）：
    /// 本面板高度 = 起始高度 + 指针位移；优先让“下面最近的面板”让出/吃进同样的高度，
    /// 没有下面的面板时只在画布剩余空间内增长。这样分界线始终跟着鼠标走，且总高度不变。
    /// </summary>
    private void ResizePanelTo(double y)
    {
        if (_resizeBoundary < 0 || _resizeBoundary > 3 || _resizeStartHeights[_resizeBoundary] <= 0)
        {
            return;
        }

        var delta = (int)Math.Round(y - _resizeStartY);
        var start = _resizeStartHeights[_resizeBoundary];
        int max;
        if (_resizeNextPanel >= 0)
        {
            max = start + _resizeStartHeights[_resizeNextPanel] - MinPanelHeight;
        }
        else
        {
            max = start + (int)Math.Max(Bounds.Height - _resizeTotalAtStart, 0);
        }

        var height = Math.Clamp(start + delta, MinPanelHeight, Math.Max(MinPanelHeight, max));
        SetPanelHeightDirect(_resizeBoundary, height);
        if (_resizeNextPanel >= 0)
        {
            var nextHeight = _resizeStartHeights[_resizeNextPanel] - (height - start);
            SetPanelHeightDirect(_resizeNextPanel, Math.Max(MinPanelHeight, nextHeight));
        }


        InvalidateVisual();
    }

    private void SetPanelHeightDirect(int panel, int height)
    {
        switch (panel)
        {
            case 0:
                WaveHeight = height;
                break;
            case 1:
                SpectrumHeight = height;
                break;
            case 2:
                PowerHeight = height;
                break;
            case 3:
                F0Height = height;
                break;
        }
    }

    private int PanelHeight(int panel) => panel switch
    {
        0 => ShowWave ? WaveHeight : 0,
        1 => ShowSpectrum ? SpectrumHeight : 0,
        2 => ShowPower ? PowerHeight : 0,
        3 => ShowF0 ? F0Height : 0,
        _ => 0,
    };

    /// <summary>第 <paramref name="panel"/> 个面板顶部的画布 y 坐标（只累计可见面板）。</summary>
    private int PanelTop(int panel)
    {
        var top = 0;
        for (var i = 0; i < panel && i < 4; i++)
        {
            top += PanelHeight(i);
        }

        return top;
    }

    /// <summary>各可见面板高度之和（= 时间轴顶部；旧版 Redraw 的 cHeight - timeh）。</summary>
    private int PanelsSum => PanelHeight(0) + PanelHeight(1) + PanelHeight(2) + PanelHeight(3);

    /// <summary>
    /// 命中的面板分界线：0=波形/频谱，1=频谱/能量，2=能量/F0，3=F0/时间轴；
    /// ±3px 内算命中（任务要求；旧版 changeMouseCursor 用 ±5px，setParam.tcl:694-706）。
    /// </summary>
    private int? BoundaryAt(double y)
    {
        for (var panel = 0; panel < 4; panel++)
        {
            var height = PanelHeight(panel);
            if (height <= 0)
            {
                continue;
            }

            var bottom = PanelTop(panel) + height;
            if (Math.Abs(y - bottom) <= 3)
            {
                return panel;
            }
        }

        return null;
    }

    /// <summary>旧版 $cYaxis 左键区域：时间轴（y ≥ 各面板高度和），setParam.tcl:554-562。</summary>
    private bool IsTimeAxisHit(Point position) => position.Y >= PanelsSum;

    /// <summary>旧版 $cYaxis 右键区域：y 轴左侧（x &lt; YAxisWidth）或时间轴底部，setParam.tcl:564-565。</summary>
    private bool IsYAxisHit(Point position) => position.X < YAxisWidth || position.Y >= PanelsSum;

    /// <summary>
    /// 旧版 changeMouseCursor（setParam.tcl:694-706）：贴近面板边界 → 上下箭头；
    /// 悬停在参数线上 → 手形；其它 → 箭头。
    /// </summary>
    private void UpdateCursor(Point position)
    {
        if (BoundaryAt(position.Y) is not null)
        {
            Cursor = SizeNsCursor;
        }
        else if (position.X >= YAxisWidth && HitTestParam(position.X) is not null)
        {
            Cursor = HandCursor;
        }
        else
        {
            Cursor = ArrowCursor;
        }
    }

    /// <summary>画布 y 坐标落在哪个面板：0 = 波形，1 = 频谱，2 = 能量，3 = F0；不在面板内返回 -1。</summary>
    private int PanelAt(double y)
    {
        var top = 0;
        if (ShowWave)
        {
            if (y < top + WaveHeight)
            {
                return 0;
            }

            top += WaveHeight;
        }

        if (ShowSpectrum)
        {
            if (y < top + SpectrumHeight)
            {
                return 1;
            }

            top += SpectrumHeight;
        }

        if (ShowPower)
        {
            if (y < top + PowerHeight)
            {
                return 2;
            }

            top += PowerHeight;
        }

        if (ShowF0 && y < top + F0Height)
        {
            return 3;
        }

        return -1;
    }

    /// <summary>画布 x 坐标 → 绝对秒数（无 wav 时 0）。</summary>
    private double SecondsAt(double x)
    {
        if (_wav is null)
        {
            return 0;
        }

        return _scrollSeconds + ((x - YAxisWidth - 1) / PixelsPerSecond);
    }

    /// <summary>
    /// 拖动 / 键盘设值时共用的参数约束（与 <see cref="OnPointerMoved"/> 完全一致）：
    /// setS=0 时 S 带着其它参数一起平移，setP=0 时 P 与 S/O/C 保持相对位置。
    /// </summary>
    private ParamConstraintOptions BuildConstraintOptions(ParamKind kind) => new()
    {
        SoundLength = _wav?.DurationSeconds ?? 0,
        PushOthers = BlankBroom,
        MoveSMovesOthers = SetS == false && kind == ParamKind.S,
        MovePMovesOthers = SetP == false,
        AllowNegativeO = AllowNegativeO,
        IntegerMilliseconds = IntegerMilliseconds,
        LinkAllParams = FollowKind == kind,
    };

    /// <summary>
    /// 把 <paramref name="kind"/> 指定的参数移到 <paramref name="seconds"/>
    /// （F1–F5 / Alt+F1、Alt+F3 等主窗口按键路径调用）。
    /// 走与鼠标拖动相同的 <see cref="ParamConstraints"/> 约束；无 wav/条目时返回 false。
    /// 撤销点由这里压一次（<see cref="EditStarted"/>），调用方不要重复触发。
    /// </summary>
    public bool SetParamAt(double seconds, ParamKind kind)
    {
        if (_entry is null || _wav is null || _wav.DurationSeconds <= 0)
        {
            return false;
        }

        EditStarted?.Invoke();
        var values = ReadValues();
        var options = BuildConstraintOptions(kind);
        var result = ParamConstraints.Apply(ForConstraints(values, kind, seconds, options), kind, seconds, options);
        WriteValues(result, EffectivePositiveE, kind);
        EntryValuesChanged?.Invoke();
        InvalidateVisual();
        return true;
    }

    /// <summary>
    /// 中键播放：旧版 <c>$c bind Sl &lt;ButtonPress-2&gt; { playRange "" S }</c>（setParam.tcl:786）。
    /// <c>playRange</c> 的 start 参数为空串时命中不到 <c>paramS($ls,"")</c>，start 保持 0
    /// （proc-setParam.tcl:4546-4556），因此命中 S 本身（以及 S 线）都播放 <b>0..S</b>，而不是 S..E。
    /// 其它参数线保持旧版 S..O / S..P / S..C / S..E。
    /// </summary>
    private void PlayFromSTo(ParamKind kind)
    {
        var values = ReadValues();
        double left;
        double right;
        if (kind == ParamKind.S)
        {
            left = 0;
            right = values.S;
        }
        else
        {
            var target = kind switch
            {
                ParamKind.O => values.O,
                ParamKind.P => values.P,
                ParamKind.C => values.C,
                ParamKind.E => values.E,
                _ => values.S,
            };
            left = Math.Min(values.S, target);
            right = Math.Max(values.S, target);
        }

        if (right > left)
        {
            ClickPlayRangeRequested?.Invoke(left, right);
        }
    }

    private readonly ContextMenu _contextMenu;
    private MenuItem? _menuShowWave;
    private MenuItem? _menuShowSpectrum;
    private MenuItem? _menuShowPower;
    private MenuItem? _menuShowF0;
    private MenuItem? _menuSetSRelative;
    private MenuItem? _menuSetSAbsolute;
    private MenuItem? _menuSetPRelative;
    private MenuItem? _menuSetPAbsolute;
    private MenuItem? _menuAlwaysOnTop;

    /// <summary>
    /// 波形右键菜单，对齐旧版 <c>PopUpMenu</c>（proc-setParam.tcl:8776-8828）里能自包含的项：
    /// Time Zoom（7 档，全部以右键位置为锚点，proc-setParam.tcl:8819-8825）、
    /// S/P 相对/绝对（proc-setParam.tcl:8781-8782/8756-8771）、4 个面板勾选（8784-8791）、
    /// Always On Top（8793-8801）、Set Transparency Rate（8802）、Play S-E。
    /// Estimate/ZeroCross/Preferences 是弹窗入口，按任务要求本轮不放；plugin 级联明确不做。
    /// 文案保持英文常量，不经过 <see cref="LocalizationService"/>。
    /// </summary>
    private ContextMenu BuildContextMenu()
    {
        var menu = new ContextMenu();

        MenuItem AddItem(ItemsControl parent, string header, Action action)
        {
            var item = new MenuItem { Header = header };
            item.Click += (_, _) => action();
            parent.Items.Add(item);
            return item;
        }

        MenuItem AddToggle(ItemsControl parent, string header, bool isChecked, Action<bool> apply)
        {
            var item = new MenuItem
            {
                Header = header,
                ToggleType = MenuItemToggleType.CheckBox,
                IsChecked = isChecked,
            };
            item.Click += (_, _) => apply(item.IsChecked);
            parent.Items.Add(item);
            return item;
        }

        MenuItem AddRadio(MenuItem parent, string header, string group, bool isChecked, Action apply)
        {
            var item = new MenuItem
            {
                Header = header,
                ToggleType = MenuItemToggleType.Radio,
                GroupName = group,
                IsChecked = isChecked,
            };
            item.Click += (_, _) =>
            {
                if (item.IsChecked)
                {
                    apply();
                }
            };
            parent.Items.Add(item);
            return item;
        }

        // 1) Time Zoom 级联：旧版 zoomX 的缩放档位（proc-setParam.tcl:8819-8825，
        //    文案见 proc-text.tcl:377-383）。全部以右键位置 $x 为锚点。
        var zoom = new MenuItem { Header = "Time Zoom" };
        AddItem(zoom, "x1 (Always Show Whole Waveform)", () => ZoomTo(0, _contextAnchorSeconds));
        // Tcl 的 zoomX 100 是“此刻按整幅显示”：用略大于 1 的倍数让 ZoomTo 保留固定 pps，
        // 而不是退回 _fixedPps=null（那等于 Always Show Whole）。
        AddItem(zoom, "x1 (Show Whole Waveform)", () => ZoomToFactor(1.0001, _contextAnchorSeconds));
        AddItem(zoom, "x10", () => ZoomToFactor(10, _contextAnchorSeconds));
        AddItem(zoom, "x50", () => ZoomToFactor(50, _contextAnchorSeconds));
        AddItem(zoom, "x100", () => ZoomToFactor(100, _contextAnchorSeconds));
        AddItem(zoom, "x1000", () => ZoomToFactor(1000, _contextAnchorSeconds));
        AddItem(zoom, "x5000", () => ZoomToFactor(5000, _contextAnchorSeconds));
        AddItem(zoom, "x10000", () => ZoomToFactor(10000, _contextAnchorSeconds));
        AddItem(zoom, "Maximum Zoom", ZoomMaximumAtAnchor);
        menu.Items.Add(zoom);

        // 2) S/P 级联：旧版 v(setS)/v(setP) 的 0/1 单选（proc-setParam.tcl:8781-8782）。
        var sMenu = new MenuItem { Header = "When left blank is modified," };
        _menuSetSRelative = AddRadio(sMenu, "other parameters keep relative positions. (Shift+L)",
            "CanvasSetS", !SetS, () =>
            {
                SetS = false;
                InvalidateVisual();
                SetSPChanged?.Invoke();
            });
        _menuSetSAbsolute = AddRadio(sMenu, "other parameters keep their positions in the wav file. (Shift+L)",
            "CanvasSetS", SetS, () =>
            {
                SetS = true;
                InvalidateVisual();
                SetSPChanged?.Invoke();
            });
        menu.Items.Add(sMenu);

        var pMenu = new MenuItem { Header = "When preutterance is modified," };
        _menuSetPRelative = AddRadio(pMenu, "other parameters keep relative positions. (Shift+P)",
            "CanvasSetP", !SetP, () =>
            {
                SetP = false;
                InvalidateVisual();
                SetSPChanged?.Invoke();
            });
        _menuSetPAbsolute = AddRadio(pMenu, "other parameters keep their positions in the wav file. (Shift+P)",
            "CanvasSetP", SetP, () =>
            {
                SetP = true;
                InvalidateVisual();
                SetSPChanged?.Invoke();
            });
        menu.Items.Add(pMenu);

        // 3) 4 个面板显隐（proc-setParam.tcl:8784-8791）。
        menu.Items.Add(new Separator());
        _menuShowWave = AddToggle(menu, "Show Waveform", ShowWave, value =>
        {
            ShowWave = value;
            WaveHeight = value ? Math.Max(100, WaveHeight) : 0;
            InvalidateVisual();
            HeightRequested?.Invoke();
        });
        _menuShowSpectrum = AddToggle(menu, "Show Spectrum", ShowSpectrum, value =>
        {
            ShowSpectrum = value;
            SpectrumHeight = value ? DefaultSpecHeight : 0;
            SetPanelShown(value);
            InvalidateVisual();
            HeightRequested?.Invoke();
        });
        _menuShowPower = AddToggle(menu, "Show Power", ShowPower, value =>
        {
            ShowPower = value;
            PowerHeight = value ? DefaultPowHeight : 0;
            SetPanelShown(value);
            InvalidateVisual();
            HeightRequested?.Invoke();
        });
        _menuShowF0 = AddToggle(menu, "Show F0", ShowF0, value =>
        {
            ShowF0 = value;
            F0Height = value ? DefaultF0Height : 0;
            SetPanelShown(value);
            InvalidateVisual();
            HeightRequested?.Invoke();
        });

        // 4) Always On Top（proc-setParam.tcl:8793-8801）+ 透明度（8802）。
        menu.Items.Add(new Separator());
        _menuAlwaysOnTop = AddToggle(menu, "Always On Top", _alwaysOnTop, value =>
        {
            _alwaysOnTop = value;
            AlwaysOnTopRequested?.Invoke(value);
        });
        AddItem(menu, "Set Transparency Rate", () => AlphaSettingsRequested?.Invoke());

        menu.Items.Add(new Separator());
        AddItem(menu, "Play S-E", PlaySelection);

        menu.Opening += (_, _) => SyncContextMenu();
        return menu;
    }

    /// <summary>
    /// 右键请求。旧版 <c>$cYaxis &lt;ButtonRelease-3&gt;</c> 打开 BPM 窗（setParam.tcl:564-565），
    /// 波形上 <c>$c &lt;ButtonPress-3&gt;</c> 才弹 PopUpMenu（setParam.tcl:793/8776）。
    /// 因此这里手动区分，而不是把 <see cref="ContextMenu"/> 挂到属性上（属性无法区分区域）。
    /// </summary>
    private void OnCanvasContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (e.TryGetPosition(this, out var position))
        {
            _contextAnchorSeconds = _wav is null
                ? 0
                : Math.Clamp(SecondsAt(position.X), 0, _wav.DurationSeconds);

            if (IsYAxisHit(position))
            {
                BpmSettingsRequested?.Invoke();
                e.Handled = true;
                return;
            }
        }

        _contextMenu.Open(this);
        e.Handled = true;
    }

    private void ZoomMaximumAtAnchor()
    {
        if (_wav is null)
        {
            return;
        }

        ZoomTo(48000.0 / Math.Max(_wav.DurationSeconds, 1e-6), _contextAnchorSeconds);
    }

    /// <summary>打开右键菜单前同步勾选状态（主窗口菜单/快捷键也可能改过这些状态）。</summary>
    private void SyncContextMenu()
    {
        // Always On Top 的真实状态在 Window 上，菜单勾选跟它保持一致。
        if (TopLevel.GetTopLevel(this) is Window window)
        {
            _alwaysOnTop = window.Topmost;
        }

        _menuShowWave?.IsChecked = ShowWave;
        _menuShowSpectrum?.IsChecked = ShowSpectrum;
        _menuShowPower?.IsChecked = ShowPower;
        _menuShowF0?.IsChecked = ShowF0;
        _menuSetSRelative?.IsChecked = !SetS;
        _menuSetSAbsolute?.IsChecked = SetS;
        _menuSetPRelative?.IsChecked = !SetP;
        _menuSetPAbsolute?.IsChecked = SetP;
        _menuAlwaysOnTop?.IsChecked = _alwaysOnTop;
    }

    /// <summary>显隐面板后刷新分析（频谱/能量/F0 需要重新生成位图）。</summary>
    private void SetPanelShown(bool shown)
    {
        if (shown && _wav is not null && Bounds.Width > 0)
        {
            RefreshAnalysis();
        }
    }

    /// <summary>右键菜单“播放 S–E”：帧范围换算成秒后交给主窗口播放。</summary>
    private void PlaySelection()
    {
        var range = GetPlayRange();
        if (range is null || _wav is null)
        {
            return;
        }

        var rate = _wav.SampleRate;
        ClickPlayRangeRequested?.Invoke(range.Value.StartFrame / (double)rate, range.Value.EndFrame / (double)rate);
    }

    private ParamKind? HitTestParam(double x)
    {
        if (_entry is null || _wav is null)
        {
            return null;
        }

        var values = ReadValues();
        var pps = PixelsPerSecond;
        ParamKind? best = null;
        var bestDistance = 5.0;

        void Test(double seconds, ParamKind kind, bool present)
        {
            if (!present)
            {
                return;
            }

            var px = YAxisWidth + 1 + ((seconds - _scrollSeconds) * pps);
            var distance = Math.Abs(px - x);
            if (distance < bestDistance)
            {
                best = kind;
                bestDistance = distance;
            }
        }

        var entry = _entry;
        Test(values.S, ParamKind.S, !entry.S.IsEmpty);
        Test(values.C, ParamKind.C, !entry.C.IsEmpty);
        Test(values.P, ParamKind.P, !entry.P.IsEmpty);
        Test(values.O, ParamKind.O, !entry.O.IsEmpty);
        Test(values.E, ParamKind.E, !entry.E.IsEmpty);
        return best;
    }

    /// <summary>当前行 S/O/P/C/E 的绝对秒数（菜单 Ctrl+F1–F5 播放用）。</summary>
    public (double S, double O, double P, double C, double E)? GetParamTimes()
    {
        if (_entry is null || _wav is null || _wav.DurationSeconds <= 0)
        {
            return null;
        }

        var values = ReadValues();
        // C 为空时 ReadValues 用 +∞ 表示“无约束”（内部哨兵），不要泄漏给主窗口的
        // Math.Clamp/取帧计算；空字段对调用方按 NaN（= 无此参数）表达，由主窗口走默认值。
        static double FiniteOrNaN(double value) => double.IsFinite(value) ? value : double.NaN;
        return (values.S, values.O, values.P, FiniteOrNaN(values.C), values.E);
    }

    public (int StartFrame, int EndFrame)? GetPlayRange()
    {
        if (_entry is null || _wav is null || _wav.DurationSeconds <= 0)
        {
            return null;
        }

        var values = ReadValues();
        var start = (int)Math.Round(values.S * _wav.SampleRate);
        var end = (int)Math.Round(values.E * _wav.SampleRate);
        start = Math.Clamp(start, 0, Math.Max(_wav.FrameCount - 1, 0));
        end = Math.Clamp(end, start + 1, _wav.FrameCount);
        return (start, end);
    }
}



