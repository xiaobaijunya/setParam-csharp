using System.Runtime.InteropServices;
using SetParam.Core.Audio;

namespace SetParam.Core.Dsp;

/// <summary>波形渲染参数。</summary>
public sealed class WaveformRenderOptions
{
    public required int Width { get; init; }

    public required int Height { get; init; }

    public int StartSample { get; init; }

    /// <summary>末样本（含）。-1 表示到文件末尾。</summary>
    public int EndSample { get; init; } = -1;

    /// <summary>
    /// 旧版 <c>-limit</c> / <c>v(waveScale)</c>：默认 32768（固定幅度），0 表示 autoscale。
    /// </summary>
    public double Limit { get; init; } = 32768d;

    /// <summary>true = 旧版 <c>-channel -1</c>：多声道相加后除以声道数。</summary>
    public bool MixChannels { get; init; } = true;

    /// <summary>不混单时选择的声道（0 起）。</summary>
    public int Channel { get; init; }

    public int ValidStart { get; init; }

    public uint Background { get; init; } = 0xFFFFFFFF;

    public uint WaveColor { get; init; } = 0xFF000000;

    public uint ZeroLineColor { get; init; } = 0xFF000000;

    public bool DrawZeroLine { get; init; } = true;
}

/// <summary>一列波形：DisplayWave 里的 (x0,y0) 与 (x1,y1) 两个幅度值。</summary>
public readonly record struct WaveformColumn(float Y0, float Y1);

/// <summary>渲染结果：BGRA8888 像素缓冲 + 本次使用的纵轴范围。</summary>
public sealed record WaveformRenderResult(
    byte[] Pixels,
    int Width,
    int Height,
    float MaxV,
    float MinV,
    float Scale,
    int StartSample,
    int EndSample);

/// <summary>
/// Snack <c>jkCanvWave.c</c> 的逐行移植（<c>ComputeWaveCoords</c> + <c>DisplayWave</c>）。
/// 关键约束：
/// - 每列取 <c>[ssmp + (int)(i*fraq), ssmp + (int)((i+1)*fraq)]</c>，<c>fraq</c> 用 float；
/// - <c>maxv/minv</c> 从文件全局极值起步，只增不减（粘滞）；
/// - scale = 2*max(maxv,-minv)/(height-2)，下限 1e-5；
/// - 每列画 3 点折线：(x,y0)→(x,y1)→(x+1,y1)；
/// - 坐标取整按 Tk_CanvasDrawableCoords：正数 +0.5、负数 -0.5 后截断。
/// </summary>
public static class WaveformRenderer
{
    /// <summary>
    /// 计算每列幅度。会像 Snack 一样更新 <see cref="WavData.MaxSample"/> / <see cref="WavData.MinSample"/>。
    /// </summary>
    public static WaveformColumn[] ComputeColumns(
        WavData wav,
        int width,
        int startSample,
        int endSample,
        double limit,
        out float maxv,
        out float minv,
        bool mixChannels = true,
        int channel = 0,
        int validStart = 0)
    {
        ArgumentNullException.ThrowIfNull(wav);
        if (width <= 0)
        {
            maxv = wav.MaxSample;
            minv = wav.MinSample;
            return [];
        }

        var lastSample = wav.FrameCount - 1;
        var ssmp = Math.Clamp(startSample, 0, Math.Max(lastSample, 0));
        var esmp = endSample < 0 ? lastSample : Math.Clamp(endSample, 0, lastSample);
        if (esmp < ssmp)
        {
            esmp = ssmp;
        }

        maxv = wav.MaxSample;
        minv = wav.MinSample;
        var columns = new WaveformColumn[width];

        for (var i = 0; i < width; i++)
        {
            var fraq = (float)(esmp - ssmp) / width;
            var start = ssmp + (int)(i * fraq) - validStart;
            var stop = ssmp + (int)((i + 1) * fraq) - validStart;

            var (wtop, wbot) = WaveMaxMin(wav, start, stop, mixChannels, channel, limit);

            if (maxv < wtop)
            {
                maxv = wtop;
            }

            if (minv > wbot)
            {
                minv = wbot;
            }

            if (i > 0 && columns[i - 1].Y1 <= wtop)
            {
                columns[i] = new WaveformColumn(wtop, wbot);
            }
            else
            {
                columns[i] = new WaveformColumn(wbot, wtop);
            }
        }

        // 旧版的粘滞极值：sound->maxsamp / minsamp 只增不减。
        if (maxv > wav.MaxSample)
        {
            wav.MaxSample = maxv;
        }

        if (minv < wav.MinSample)
        {
            wav.MinSample = minv;
        }

        if (limit > 0)
        {
            maxv = (float)limit;
            minv = (float)-limit;
        }

        return columns;
    }

    public static WaveformRenderResult Render(WavData wav, WaveformRenderOptions options)
    {
        ArgumentNullException.ThrowIfNull(wav);
        ArgumentNullException.ThrowIfNull(options);

        var width = Math.Max(options.Width, 0);
        var height = Math.Max(options.Height, 0);
        if (width == 0 || height == 0)
        {
            return new WaveformRenderResult([], width, height, 0, 0, 1f, options.StartSample, options.EndSample);
        }

        var columns = ComputeColumns(
            wav,
            width,
            options.StartSample,
            options.EndSample,
            options.Limit,
            out var maxv,
            out var minv,
            options.MixChannels,
            options.Channel,
            options.ValidStart);

        var scale = 1_000_000f;
        if (height > 2)
        {
            scale = 2 * ((maxv > -minv) ? maxv : -minv) / (float)(height - 2);
        }

        if (scale < 0.00001f)
        {
            scale = 0.00001f;
        }

        var pixels = new byte[width * height * 4];
        var buffer = MemoryMarshal.Cast<byte, uint>(pixels.AsSpan());
        buffer.Fill(options.Background);

        var ym = height / 2;
        for (var i = 0; i < width; i++)
        {
            var y0 = TkRound(ym - (columns[i].Y0 / scale));
            var y1 = TkRound(ym - (columns[i].Y1 / scale));

            DrawVertical(buffer, width, height, i, y0, y1, options.WaveColor);

            // 3 点折线的第三点：(x1+1, y1)，只在绘制区内才落像素。
            SetPixel(buffer, width, height, i + 1, y1, options.WaveColor);
        }

        if (options.DrawZeroLine)
        {
            for (var x = 0; x < width; x++)
            {
                SetPixel(buffer, width, height, x, ym, options.ZeroLineColor);
            }
        }

        return new WaveformRenderResult(
            pixels,
            width,
            height,
            maxv,
            minv,
            scale,
            Math.Clamp(options.StartSample, 0, Math.Max(wav.FrameCount - 1, 0)),
            options.EndSample < 0 ? Math.Max(wav.FrameCount - 1, 0) : Math.Clamp(options.EndSample, 0, Math.Max(wav.FrameCount - 1, 0)));
    }

    private static (float Max, float Min) WaveMaxMin(
        WavData wav,
        int start,
        int stop,
        bool mixChannels,
        int channel,
        double limit)
    {
        // 与 Snack WaveMaxMin 完全一致的提前返回条件（包含 stop == 0 这个怪癖）。
        if (start < 0 || stop > wav.FrameCount - 1 || stop == 0)
        {
            return (0f, 0f);
        }

        var nchan = wav.Channels;
        var chan = mixChannels ? 0 : Math.Clamp(channel, 0, nchan - 1);
        var maxval = -8388608f;
        var minval = 8388607f;

        var startIndex = (start * nchan) + chan;
        var stopIndex = (stop * nchan) + chan + nchan - 1;
        const int inc = 1;

        for (var index = startIndex; index <= stopIndex; index += nchan * inc)
        {
            var val = wav.Samples[index];
            if (mixChannels && nchan > 1)
            {
                for (var j = 1; j < nchan; j++)
                {
                    val += wav.Samples[index + j];
                }

                val /= nchan;
            }

            if (val > maxval)
            {
                maxval = val;
            }

            if (val < minval)
            {
                minval = val;
            }
        }

        if (limit > 0)
        {
            if (maxval > limit)
            {
                maxval = (float)limit;
            }

            if (minval < -limit)
            {
                minval = (float)-limit;
            }
        }

        return (maxval, minval);
    }

    private static int TkRound(float value)
        => value > 0 ? (int)(value + 0.5f) : (int)(value - 0.5f);

    private static void DrawVertical(Span<uint> buffer, int width, int height, int x, int y0, int y1, uint color)
    {
        if (x < 0 || x >= width)
        {
            return;
        }

        var from = Math.Min(y0, y1);
        var to = Math.Max(y0, y1);
        if (to < 0 || from >= height)
        {
            return;
        }

        from = Math.Max(from, 0);
        to = Math.Min(to, height - 1);
        var offset = from * width + x;
        for (var y = from; y <= to; y++, offset += width)
        {
            buffer[offset] = color;
        }
    }

    private static void SetPixel(Span<uint> buffer, int width, int height, int x, int y, uint color)
    {
        if ((uint)x >= (uint)width || (uint)y >= (uint)height)
        {
            return;
        }

        buffer[(y * width) + x] = color;
    }
}
