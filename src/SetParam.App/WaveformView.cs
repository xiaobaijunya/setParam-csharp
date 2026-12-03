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

namespace SetParam.App;

/// <summary>
/// 波形控件：软件光栅到 WriteableBitmap（1:1、无插值），上面叠加参数线（S/C/E/P/O）。
/// 拖动参数线时调用 <see cref="ParamConstraints"/>；整数毫秒模式下每帧都按整数显示。
/// </summary>
public sealed class WaveformView : Control
{
    private static readonly (ParamKind Kind, Color Color)[] ParamStyles =
    [
        (ParamKind.S, Color.FromRgb(0x60, 0x00, 0x60)),   // S：暗紫
        (ParamKind.C, Color.FromRgb(0x80, 0x80, 0xFF)),   // C：淡蓝紫
        (ParamKind.P, Colors.Red),                        // P：红
        (ParamKind.O, Color.FromRgb(0x00, 0xCF, 0x00)),   // O：绿
        (ParamKind.E, Color.FromRgb(0x00, 0x00, 0x60)),   // E：暗蓝
    ];

    private WriteableBitmap? _bitmap;
    private WriteableBitmap? _spectrumBitmap;
    private WriteableBitmap? _pitchBitmap;
    private WavData? _wav;
    private string? _wavPath;
    private OtoEntry? _entry;
    private ParamKind? _dragKind;
    private double _startSeconds;
    private double _lengthSeconds;
    private double _totalSeconds;
    private int _analysisVersion;
    private bool _precisePitchReady;
    private WavData? _spectrumCacheWav;
    private byte[]? _spectrumFull;
    private int _spectrumFullWidth;
    private int _spectrumFullHeight;
    private string _spectrumCacheKey = string.Empty;

    public WaveformView()
    {
        RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.None);
        ClipToBounds = true;
        LocalizationService.LanguageChanged += (_, _) => InvalidateVisual();
    }

    public string? WavPath => _wavPath;

    public WavData? Wav => _wav;

    public OtoEntry? Entry => _entry;

    /// <summary>整数毫秒模式：拖动过程中也按 1 ms 取整，显示值 = 实际保存值。</summary>
    public bool IntegerMilliseconds { get; set; }

    /// <summary>自选一根“跟随线”：拖动别的线时，这根线按同样位移跟着走。</summary>
    public ParamKind? FollowKind { get; set; }

    /// <summary>F0 面板显示范围（Hz）；<see cref="F0AutoRange"/> 为 true 时忽略。</summary>
    public double F0MinHz { get; set; } = 60;

    public double F0MaxHz { get; set; } = 400;

    public bool F0AutoRange { get; set; }

    /// <summary>波形纵轴最大值（旧版 waveScale，0=自动）。</summary>
    public int WaveScale { get; set; } = 32768;

    public SpectrogramOptions SpectrumOptions { get; set; } = new();

    public bool F0ShowToneLines { get; set; }

    public bool F0ShowTargetLine { get; set; }

    public double F0TargetHz { get; set; } = 440;

    /// <summary>参数值被拖动修改后触发（用于刷新信息栏 / 表格）。</summary>
    public event Action? EntryValuesChanged;

    /// <summary>一次拖动开始前触发（用于撤销快照）。</summary>
    public event Action? EditStarted;

    public void LoadWav(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        _wavPath = path;
        _wav = WavDecoder.Read(path);
        _totalSeconds = _wav.DurationSeconds;
        _startSeconds = 0;
        _lengthSeconds = _totalSeconds;
        _precisePitchReady = false;
        _spectrumCacheWav = null;
        _spectrumFull = null;
        RebuildBitmap();
        RebuildAnalysis();
        InvalidateVisual();
    }

    /// <summary>按比例缩放视图（factor&lt;1 放大）。</summary>
    public void ZoomBy(double factor)
    {
        if (_wav is null || _totalSeconds <= 0)
        {
            return;
        }

        var anchor = _startSeconds + (_lengthSeconds / 2);
        var newLength = Math.Clamp(_lengthSeconds * factor, 0.02, _totalSeconds);
        _startSeconds = Math.Clamp(anchor - (newLength / 2), 0, Math.Max(_totalSeconds - newLength, 0));
        _lengthSeconds = newLength;
        RebuildAll();
    }

    public void ResetView()
    {
        if (_wav is null)
        {
            return;
        }

        _startSeconds = 0;
        _lengthSeconds = _totalSeconds;
        RebuildAll();
    }

    private void RebuildAll()
    {
        RebuildBitmap();
        RebuildAnalysis();
        InvalidateVisual();
    }

    public void SetEntry(OtoEntry? entry)
    {
        _entry = entry;
        InvalidateVisual();
    }

    /// <summary>表格编辑后刷新参数线与数值。</summary>
    public void RefreshEntry() => InvalidateVisual();

    /// <summary>F0 范围等变化后重算频谱/音高面板。</summary>
    public void RefreshAnalysis() => RebuildAnalysis();

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        RebuildAll();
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

        if (_bitmap is null)
        {
            context.FillRectangle(Brushes.White, new Rect(0, 0, width, height));
            return;
        }

        GetPanelHeights(height, out var waveHeight, out var spectrumHeight, out var pitchHeight, out var rulerHeight);
        var spectrumTop = waveHeight + rulerHeight;
        var pitchTop = spectrumTop + spectrumHeight;

        context.FillRectangle(Brushes.White, new Rect(0, 0, width, height));
        context.DrawImage(_bitmap, new Rect(0, 0, _bitmap.PixelSize.Width, _bitmap.PixelSize.Height),
            new Rect(0, 0, width, waveHeight));

        if (_spectrumBitmap is not null)
        {
            context.DrawImage(_spectrumBitmap,
                new Rect(0, 0, _spectrumBitmap.PixelSize.Width, _spectrumBitmap.PixelSize.Height),
                new Rect(0, spectrumTop, width, spectrumHeight));
        }

        if (_pitchBitmap is not null)
        {
            context.DrawImage(_pitchBitmap,
                new Rect(0, 0, _pitchBitmap.PixelSize.Width, _pitchBitmap.PixelSize.Height),
                new Rect(0, pitchTop, width, pitchHeight));
        }

        DrawRuler(context, width, waveHeight, rulerHeight);
        DrawParamLines(context, width, waveHeight);
        DrawPanelTitles(context, width, waveHeight, spectrumTop, pitchTop);
        if (!F0AutoRange)
        {
            DrawPianoLabels(context, pitchTop, pitchHeight);
        }
    }

    private void DrawPianoLabels(DrawingContext context, double top, double height)
    {
        var low = Math.Log2(Math.Max(F0MinHz, 20) / 440) * 12 + 69;
        var high = Math.Log2(Math.Max(F0MaxHz, 20) / 440) * 12 + 69;
        if (high <= low || height <= 0)
        {
            return;
        }

        var brush = new SolidColorBrush(Color.FromRgb(0x30, 0x30, 0x30));
        for (var midi = (int)Math.Ceiling(low); midi <= (int)Math.Floor(high); midi++)
        {
            if (midi % 12 != 0)
            {
                continue;
            }

            var y = top + height - 1 - ((midi - low) / (high - low) * (height - 6));
            var text = new FormattedText($"C{midi / 12 - 1}", CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface("Segoe UI"), 8, brush);
            context.FillRectangle(Brushes.White, new Rect(1, y - 6, text.Width + 3, 11));
            context.DrawText(text, new Point(2, y - 6));
        }
    }

    private void DrawPanelTitles(DrawingContext context, double width, double waveHeight, double spectrumTop, double pitchTop)
    {
        var brush = new SolidColorBrush(Color.FromArgb(160, 60, 60, 60));
        context.DrawText(new FormattedText(T("Waveform"), CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), 10, brush), new Point(6, 4));
        context.DrawText(new FormattedText(T("Spectrum"), CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), 10, brush), new Point(6, spectrumTop + 2));
        context.DrawText(new FormattedText("F0", CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface("Segoe UI"), 10, brush), new Point(6, pitchTop + 2));
    }

    private void DrawRuler(DrawingContext context, double width, double top, double rulerHeight)
    {
        if (_wav is null || _lengthSeconds <= 0)
        {
            return;
        }

        var pen = new Pen(new SolidColorBrush(Color.FromRgb(0x88, 0x88, 0x88)), 1);
        context.DrawLine(pen, new Point(0, top), new Point(width, top));
        var brush = new SolidColorBrush(Color.FromRgb(0x55, 0x55, 0x55));
        var step = NiceStep(_lengthSeconds);
        var start = Math.Ceiling(_startSeconds / step) * step;
        for (var t = start; t <= _startSeconds + _lengthSeconds + 1e-9; t += step)
        {
            var x = (t - _startSeconds) / _lengthSeconds * width;
            context.DrawLine(pen, new Point(x, top), new Point(x, top + 6));
            var text = new FormattedText(t.ToString("0.###"), CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface("Segoe UI"), 10, brush);
            if (x + text.Width < width)
            {
                context.DrawText(text, new Point(x + 2, top + 5));
            }
        }
    }

    private static double NiceStep(double length)
    {
        var raw = length / 8;
        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(Math.Max(raw, 1e-6))));
        var normalized = raw / magnitude;
        var factor = normalized <= 1 ? 1 : normalized <= 2 ? 2 : normalized <= 5 ? 5 : 10;
        return factor * magnitude;
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (_wav is null || Bounds.Width <= 0 || _totalSeconds <= 0)
        {
            return;
        }

        var position = e.GetPosition(this);
        var fraction = Math.Clamp(position.X / Bounds.Width, 0, 1);
        var anchor = _startSeconds + (fraction * _lengthSeconds);
        var factor = e.Delta.Y > 0 ? 0.8 : 1.25;
        var newLength = Math.Clamp(_lengthSeconds * factor, 0.02, _totalSeconds);
        _startSeconds = Math.Clamp(anchor - (fraction * newLength), 0, Math.Max(_totalSeconds - newLength, 0));
        _lengthSeconds = newLength;
        RebuildAll();
        e.Handled = true;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (_entry is null || _wav is null || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        var x = e.GetPosition(this).X;
        var hit = HitTestParam(x, Bounds.Width);
        if (hit is null)
        {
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
        if (_dragKind is null || _entry is null || _wav is null || Bounds.Width <= 0)
        {
            return;
        }

        var x = e.GetPosition(this).X;
        var seconds = Math.Clamp(
            _startSeconds + (x / Bounds.Width * _lengthSeconds),
            _startSeconds,
            _startSeconds + _lengthSeconds);
        var values = ReadValues();
        var linkAll = FollowKind == _dragKind;
        var result = ParamConstraints.Apply(
            values,
            _dragKind.Value,
            seconds,
            new ParamConstraintOptions
            {
                SoundLength = _wav.DurationSeconds,
                PushOthers = true,
                MoveSMovesOthers = false,
                AllowNegativeO = false,
                IntegerMilliseconds = IntegerMilliseconds,
                LinkAllParams = linkAll,
            });

        WriteValues(result, _entry.E.Value >= 0);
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

    private void DrawParamLines(DrawingContext context, double width, double waveHeight)
    {
        if (_entry is null || _wav is null || _lengthSeconds <= 0)
        {
            return;
        }

        var values = ReadValues();

        // 旧版 RedrawParam：S 浅绿、C 淡蓝、E 浅黄区域。
        double MapX(double seconds) => (seconds - _startSeconds) / _lengthSeconds * width;
        var sx = MapX(values.S);
        var cx = MapX(values.C);
        var ex = MapX(values.E);

        context.FillRectangle(new SolidColorBrush(Color.FromArgb(90, 0xA0, 0xFF, 0xA0)), new Rect(0, 0, Math.Clamp(sx, 0, width), waveHeight));
        context.FillRectangle(new SolidColorBrush(Color.FromArgb(70, 0xFF, 0xFF, 0xA0)), new Rect(Math.Clamp(ex, 0, width), 0, Math.Max(width - Math.Clamp(ex, 0, width), 0), waveHeight));
        context.FillRectangle(new SolidColorBrush(Color.FromArgb(60, 0x80, 0x80, 0xFF)), new Rect(Math.Clamp(sx, 0, width), 0, Math.Max(Math.Clamp(cx, 0, width) - Math.Clamp(sx, 0, width), 0), waveHeight));

        // 旧版 setParamNameY：S/E 在最上，O/P 依次向下，C 在中间；线从各自 y 到面板底部。
        var fontSize = 12.0;
        var mid = waveHeight / 2.0;
        var gap = Math.Max((mid - fontSize) / 3.0, 2.0);
        double StartY(ParamKind kind) => kind switch
        {
            ParamKind.S or ParamKind.E => fontSize,
            ParamKind.O => fontSize + gap,
            ParamKind.P => fontSize + (gap * 2),
            ParamKind.C => mid,
            _ => fontSize,
        };

        foreach (var (kind, color) in ParamStyles)
        {
            var x = MapX(ReadKind(values, kind));
            if (x < 0 || x > width)
            {
                continue;
            }

            var y0 = StartY(kind);
            var brush = new SolidColorBrush(color);
            context.DrawLine(new Pen(brush, 1), new Point(x, y0), new Point(x, waveHeight));

            // 旧版标签：L / Ovl / Pre / Con / R（英文文案；i18n 后续接 message 表）。
            var label = kind switch
            {
                ParamKind.S => "L",
                ParamKind.O => "Ovl",
                ParamKind.P => "Pre",
                ParamKind.C => "Con",
                ParamKind.E => "R",
                _ => string.Empty,
            };
            var text = new FormattedText(
                T(label),
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                new Typeface("Segoe UI"),
                11,
                brush);
            context.DrawText(text, new Point(x + 2, Math.Max(y0 - 14, 0)));

            // 旧版 setS=0 / setP=0 的三角标记；现在 S/P 始终画，之后接模式开关。
            if (kind is ParamKind.S or ParamKind.P)
            {
                var triangle = new StreamGeometry();
                using (var g = triangle.Open())
                {
                    g.BeginFigure(new Point(x - 5, 0), isFilled: true);
                    g.LineTo(new Point(x + 5, 0));
                    g.LineTo(new Point(x, 9));
                    g.EndFigure(true);
                }

                context.DrawGeometry(brush, null, triangle);
            }
        }
    }

    private ParamKind? HitTestParam(double x, double width)
    {
        if (_entry is null || _wav is null || _wav.DurationSeconds <= 0)
        {
            return null;
        }

        var values = ReadValues();
        ParamKind? best = null;
        var bestDistance = 7.0;

        foreach (var (kind, _) in ParamStyles)
        {
            var seconds = kind switch
            {
                ParamKind.S => values.S,
                ParamKind.C => values.C,
                ParamKind.P => values.P,
                ParamKind.O => values.O,
                ParamKind.E => values.E,
                _ => 0,
            };
            var distance = Math.Abs((((seconds - _startSeconds) / _lengthSeconds) * width) - x);
            if (distance < bestDistance)
            {
                best = kind;
                bestDistance = distance;
            }
        }

        return best;
    }

    private static double ReadKind(ParamValues values, ParamKind kind) => kind switch
    {
        ParamKind.S => values.S,
        ParamKind.O => values.O,
        ParamKind.P => values.P,
        ParamKind.C => values.C,
        ParamKind.E => values.E,
        _ => values.S,
    };

    private static ParamValues ShiftKind(ParamValues values, ParamKind kind, double delta, double length)
    {
        double Clamp(double value) => Math.Clamp(value + delta, 0, length);
        return kind switch
        {
            ParamKind.S => values with { S = Clamp(values.S) },
            ParamKind.O => values with { O = Clamp(values.O) },
            ParamKind.P => values with { P = Clamp(values.P) },
            ParamKind.C => values with { C = Clamp(values.C) },
            ParamKind.E => values with { E = Clamp(values.E) },
            _ => values,
        };
    }

    private ParamValues ReadValues()
    {
        var entry = _entry!;
        var length = _wav?.DurationSeconds ?? 0;
        var s = entry.S.Value / 1000d;
        var o = s + (entry.O.Value / 1000d);
        var p = s + (entry.P.Value / 1000d);
        var c = s + (entry.C.Value / 1000d);
        var e = entry.E.Value >= 0
            ? length - (entry.E.Value / 1000d)
            : s + (entry.E.Value / -1000d);
        return new ParamValues(s, o, p, c, e, entry.E.Value < 0);
    }

    private void WriteValues(ParamValues values, bool positiveE)
    {
        var entry = _entry!;
        entry.S = OtoValue.FromValue(values.S * 1000d);
        entry.O = OtoValue.FromValue((values.O - values.S) * 1000d);
        entry.P = OtoValue.FromValue((values.P - values.S) * 1000d);
        entry.C = OtoValue.FromValue((values.C - values.S) * 1000d);
        entry.E = OtoValue.FromValue(
            positiveE ? (_wav!.DurationSeconds - values.E) * 1000d : (values.S - values.E) * 1000d);
    }

    /// <summary>当前行 S..E 的采样区间（用于区间试听）。</summary>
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

    private void GetPanelHeights(double height, out int waveHeight, out int spectrumHeight, out int pitchHeight, out int rulerHeight)
    {
        rulerHeight = 22;
        var content = Math.Max((int)Math.Round(height) - rulerHeight, 1);
        waveHeight = Math.Max((int)(content * 0.56), 1);
        spectrumHeight = Math.Max((int)(content * 0.28), 1);
        pitchHeight = Math.Max(content - waveHeight - spectrumHeight, 1);
    }

    private void RebuildBitmap()
    {
        if (_wav is null)
        {
            return;
        }

        var pixelWidth = (int)Math.Round(Bounds.Width);
        if (pixelWidth <= 0 || Bounds.Height <= 0)
        {
            return;
        }

        GetPanelHeights(Bounds.Height, out var waveHeight, out _, out _, out _);
        var startSample = Math.Clamp((int)(_startSeconds * _wav.SampleRate), 0, Math.Max(_wav.FrameCount - 1, 0));
        var endSample = Math.Clamp((int)((_startSeconds + _lengthSeconds) * _wav.SampleRate) - 1, startSample, Math.Max(_wav.FrameCount - 1, 0));

        var result = WaveformRenderer.Render(_wav, new WaveformRenderOptions
        {
            Width = pixelWidth,
            Height = waveHeight,
            StartSample = startSample,
            EndSample = endSample,
            Limit = WaveScale,
            Background = 0xFFFFFFFF,
            WaveColor = 0xFF000000,
            ZeroLineColor = 0xFF000000,
        });

        ReplaceBitmap(ref _bitmap, result.Pixels, result.Width, result.Height);
        InvalidateVisual();
    }

    private async void RebuildAnalysis()
    {
        if (_wav is null)
        {
            return;
        }

        var version = ++_analysisVersion;
        var wav = _wav;
        var start = _startSeconds;
        var length = _lengthSeconds;
        var width = (int)Math.Round(Bounds.Width);
        if (width <= 0 || Bounds.Height <= 0)
        {
            return;
        }

        GetPanelHeights(Bounds.Height, out _, out var spectrumHeight, out var pitchHeight, out _);
        if (spectrumHeight <= 0 || pitchHeight <= 0)
        {
            return;
        }

        if (!_precisePitchReady)
        {
            var fastPitch = await Task.Run(() => PitchRenderer.RenderFast(wav, start, length, width, pitchHeight,
                F0AutoRange ? null : F0MinHz, F0AutoRange ? null : F0MaxHz,
                F0ShowToneLines, F0ShowTargetLine, F0TargetHz));
            if (version != _analysisVersion)
            {
                return;
            }

            ReplaceBitmap(ref _pitchBitmap, fastPitch, width, pitchHeight);
            InvalidateVisual();
        }

        var spectrumKey = SpectrumCacheKey();
        var cacheValid = _spectrumCacheWav == wav &&
                         _spectrumFull is not null &&
                         _spectrumFullHeight == spectrumHeight &&
                         _spectrumCacheKey == spectrumKey;
        var fullWidth = cacheValid
            ? _spectrumFullWidth
            : Math.Clamp((int)(wav.DurationSeconds * 100), 400, 2000);

        if (!cacheValid)
        {
            var full = await Task.Run(() => SpectrogramRenderer.Render(
                wav, 0, wav.DurationSeconds, fullWidth, spectrumHeight, SpectrumOptions));
            if (version != _analysisVersion)
            {
                return;
            }

            _spectrumFull = full;
            _spectrumFullWidth = fullWidth;
            _spectrumFullHeight = spectrumHeight;
            _spectrumCacheWav = wav;
            _spectrumCacheKey = spectrumKey;
        }

        var spectrum = CropSpectrum(_spectrumFull!, _spectrumFullWidth, spectrumHeight,
            _startSeconds, _lengthSeconds, wav.DurationSeconds, width);

        var pitch = await Task.Run(() => PitchRenderer.Render(wav, start, length, width, pitchHeight, out _,
            F0AutoRange ? null : F0MinHz, F0AutoRange ? null : F0MaxHz,
            F0ShowToneLines, F0ShowTargetLine, F0TargetHz));

        if (version != _analysisVersion)
        {
            return;
        }

        _precisePitchReady = true;
        ReplaceBitmap(ref _spectrumBitmap, spectrum, width, spectrumHeight);
        ReplaceBitmap(ref _pitchBitmap, pitch, width, pitchHeight);
        InvalidateVisual();
    }

    private string SpectrumCacheKey()
        => $"{SpectrumOptions.FftLength}/{SpectrumOptions.WindowLength}/{SpectrumOptions.Window}/" +
           $"{SpectrumOptions.TopFrequency}/{SpectrumOptions.PreEmphasis}/" +
           $"{SpectrumOptions.Brightness}/{SpectrumOptions.Contrast}/{SpectrumOptions.Colormap}";

    private static byte[] CropSpectrum(
        byte[] source, int sourceWidth, int height,
        double startSeconds, double lengthSeconds, double totalSeconds, int width)
    {
        var result = new byte[width * height * 4];
        if (sourceWidth <= 0 || totalSeconds <= 0 || lengthSeconds <= 0)
        {
            return result;
        }

        var rowBytes = width * 4;
        for (var x = 0; x < width; x++)
        {
            var seconds = startSeconds + (lengthSeconds * x / Math.Max(width, 1));
            var sourceX = Math.Clamp((int)(seconds / totalSeconds * sourceWidth), 0, sourceWidth - 1);
            for (var y = 0; y < height; y++)
            {
                var sourceOffset = ((y * sourceWidth) + sourceX) * 4;
                var targetOffset = (y * rowBytes) + (x * 4);
                result[targetOffset] = source[sourceOffset];
                result[targetOffset + 1] = source[sourceOffset + 1];
                result[targetOffset + 2] = source[sourceOffset + 2];
                result[targetOffset + 3] = source[sourceOffset + 3];
            }
        }

        return result;
    }
    private static void ReplaceBitmap(ref WriteableBitmap? target, byte[] pixels, int width, int height)
    {
        if (width <= 0 || height <= 0)
        {
            return;
        }

        var bitmap = new WriteableBitmap(
            new PixelSize(width, height),
            new Vector(96, 96),
            PixelFormat.Bgra8888,
            AlphaFormat.Premul);

        using (var buffer = bitmap.Lock())
        {
            var sourceStride = width * 4;
            for (var y = 0; y < height; y++)
            {
                Marshal.Copy(pixels, y * sourceStride, IntPtr.Add(buffer.Address, y * buffer.RowBytes), sourceStride);
            }
        }

        var old = target;
        target = bitmap;
        old?.Dispose();
    }
}
