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
    private double[] _powerValues = [];
    private double _powerMin;
    private double _powerMax;
    private int _waveRenderedWidth;
    private int _waveRenderedHeight;
    private double _scrollSeconds;
    private double? _fixedPps;
    private ParamKind? _dragKind;
    private int _analysisVersion;
    private string _spectrumKey = string.Empty;

    public ParamCanvas()
    {
        ClipToBounds = true;
        Focusable = true;
        LocalizationService.LanguageChanged += (_, _) => InvalidateVisual();
    }

    public string? WavPath => _wavPath;

    public WavData? Wav => _wav;

    public OtoEntry? Entry => _entry;

    public int WaveHeight { get; set; } = 100;

    public int SpectrumHeight { get; set; }

    public int PowerHeight { get; set; }

    public int F0Height { get; set; }

    public bool ShowWave { get; set; } = true;

    public bool ShowSpectrum { get; set; }

    public bool ShowPower { get; set; }

    public bool ShowF0 { get; set; }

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

    /// <summary>半音横线颜色（旧版 v(toneLineColor)）；黑键 0x80、白键不透明。</summary>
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

    public int TotalHeight => WaveHeight + SpectrumHeight + PowerHeight + F0Height + TimeHeight;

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
        _fixedPps = null;
        _powerValues = [];
        _pitchValues = [];
        _pitchSourceWav = null;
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
        var newPps = Math.Clamp(oldPps * (zoomIn ? 1.25 : 0.8), 1, 100000);
        _fixedPps = newPps;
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
        _fixedPps = pps <= 0 ? null : pps;
        var view = PlotWidth / PixelsPerSecond;
        _scrollSeconds = Math.Clamp(anchor - (view / 2), 0, Math.Max(_wav.DurationSeconds - view, 0));
        RebuildBitmap();
        InvalidateVisual();
        ViewChanged?.Invoke();
    }

    public void ScrollBy(double seconds)
    {
        ScrollSeconds = _scrollSeconds + seconds;
    }

    public void ScrollToStart() => ScrollSeconds = 0;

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
            if (_specBitmap is not null)
            {
                context.DrawImage(_specBitmap,
                    new Rect(0, 0, _specBitmap.PixelSize.Width, _specBitmap.PixelSize.Height),
                    new Rect(plotLeft, y, plotWidth, SpectrumHeight));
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
        var ylow = WaveHeight + SpectrumHeight + PowerHeight + F0Height;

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

        var pen = new Pen(new SolidColorBrush(PowerColor), 1);
        var count = Math.Max(_powerValues.Length, 1);
        Point? previous = null;
        for (var i = 0; i < _powerValues.Length; i++)
        {
            var db = _powerValues[i];
            var x = plotLeft + ((double)i / count * plotWidth);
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

        // 旧版 f0(showToneLine)：每个半音一条横线，黑键 0x80 透明度 + 白键不透明，
        // RGB 使用设置里的 ToneLineColor。
        if (F0ShowToneLines)
        {
            var rgb = ((uint)ToneLineColor.R << 16) | ((uint)ToneLineColor.G << 8) | ToneLineColor.B;
            for (var semitone = Math.Ceiling(min); semitone <= max; semitone++)
            {
                var y = MapY(semitone);
                var pitchClass = ((int)semitone % 12 + 12) % 12;
                var isBlackKey = pitchClass is 1 or 3 or 6 or 8 or 10;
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
        DrawRightText(context, maxLabel, (int)top + 4, Ink, 8);
        var middle = (min + max) / 2;
        DrawRightText(context, F0UseSemitone ? SemitoneName(middle) : ((int)middle).ToString(CultureInfo.InvariantCulture),
            (int)(top + (height / 2)) - 5, Ink, 8);
        DrawRightText(context, minLabel, (int)(top + height) - 12, Ink, 8);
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
        if (ShowSpectrum || ShowF0)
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
                             string.Equals(_pitchMethod, F0Method, StringComparison.OrdinalIgnoreCase);
            if (!cacheValid)
            {
                var frame = F0FrameSeconds;
                var window = F0WindowSeconds;
                var method = F0Method;
                var series = await Task.Run(() => PitchRenderer.EstimateF0Series(wav, frame, window, method));
                if (version != _analysisVersion)
                {
                    return;
                }

                _pitchValues = series;
                _pitchFrameCount = series.Length;
                _pitchSourceWav = wav;
                _pitchFrameSeconds = frame;
                _pitchWindowSeconds = window;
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
        var c = s + (entry.C.Value / 1000d);
        var e = entry.E.Value >= 0 ? length - (entry.E.Value / 1000d) : s + (entry.E.Value / -1000d);
        return new ParamValues(s, o, p, c, e, entry.E.Value < 0);
    }

    private void WriteValues(ParamValues values, bool positiveE)
    {
        var entry = _entry!;

        // 整数毫秒模式下按毫秒取整：否则 "O = 90ms" 会因为 (0.49-0.40)*1000 = 89.999… 掉成 89.999。
        double ToMs(double seconds) => IntegerMilliseconds
            ? Math.Round(seconds * 1000d, MidpointRounding.AwayFromZero)
            : seconds * 1000d;

        var sMs = ToMs(values.S);
        entry.S = OtoValue.FromValue(sMs);
        entry.O = OtoValue.FromValue(ToMs(values.O) - sMs);
        entry.P = OtoValue.FromValue(ToMs(values.P) - sMs);
        entry.C = OtoValue.FromValue(ToMs(values.C) - sMs);
        var eMs = ToMs(values.E);
        entry.E = OtoValue.FromValue(positiveE
            ? Math.Round(_wav!.DurationSeconds * 1000d) - eMs
            : sMs - eMs);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (_entry is null || _wav is null)
        {
            return;
        }

        var point = e.GetCurrentPoint(this);
        if (!point.Properties.IsLeftButtonPressed)
        {
            return;
        }

        var hit = HitTestParam(point.Position.X);
        if (hit is null)
        {
            var seconds = _scrollSeconds + ((point.Position.X - YAxisWidth - 1) / PixelsPerSecond);
            if (TimingAdjustMode)
            {
                EditStarted?.Invoke();
                var values = ReadValues();
                var result = ParamConstraints.Apply(values, ParamKind.P, seconds, new ParamConstraintOptions
                {
                    SoundLength = _wav.DurationSeconds,
                    PushOthers = BlankBroom,
                    MoveSMovesOthers = false,
                    AllowNegativeO = AllowNegativeO,
                    IntegerMilliseconds = IntegerMilliseconds,
                });
                WriteValues(result, EffectivePositiveE);
                EntryValuesChanged?.Invoke();
                InvalidateVisual();
                e.Handled = true;
                return;
            }

            if (ClickPlayRangeMode)
            {
                var values = ReadValues();
                var left = 0d;
                var right = _wav.DurationSeconds;
                foreach (var candidate in new[] { values.S, values.O, values.P, values.C, values.E })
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
        EditStarted?.Invoke();
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_dragKind is null || _entry is null || _wav is null)
        {
            return;
        }

        var x = e.GetPosition(this).X;
        var seconds = _scrollSeconds + ((x - YAxisWidth - 1) / PixelsPerSecond);
        seconds = Math.Clamp(seconds, 0, _wav.DurationSeconds);
        var values = ReadValues();
        var linkAll = FollowKind == _dragKind;
        var result = ParamConstraints.Apply(values, _dragKind.Value, seconds, new ParamConstraintOptions
        {
            SoundLength = _wav.DurationSeconds,
            PushOthers = BlankBroom,
            MoveSMovesOthers = SetS == false && _dragKind == ParamKind.S,
            AllowNegativeO = AllowNegativeO,
            IntegerMilliseconds = IntegerMilliseconds,
            LinkAllParams = linkAll,
        });

        WriteValues(result, EffectivePositiveE);
        EntryValuesChanged?.Invoke();
        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_dragKind is not null)
        {
            _dragKind = null;
            e.Pointer.Capture(null);
        }
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            var anchor = _scrollSeconds + ((e.GetPosition(this).X - YAxisWidth) / PixelsPerSecond);
            Zoom(e.Delta.Y > 0, anchor);
            e.Handled = true;
        }
        else if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            ScrollBy(-e.Delta.Y * (ViewSeconds / 10));
            e.Handled = true;
        }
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
        return (values.S, values.O, values.P, values.C, values.E);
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



