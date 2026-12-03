using System.Runtime.CompilerServices;
using SetParam.Core.Audio;

namespace SetParam.Core.Dsp;

/// <summary>
/// pYIN（libpyin C# 移植）+ MPM 快速预览的 F0 渲染。
/// 快速预览先立即出低精度曲线，随后 pYIN 精确结果替换。
/// 渲染参考旧版：蓝色 3×3 点、按本文件 min/max 自适应纵轴。
/// </summary>
public static class PitchRenderer
{
    private sealed record Track(double[] Values, double FrameSeconds)
    {
        public double TimeAt(int index) => index * FrameSeconds;
    }

    private static readonly ConditionalWeakTable<WavData, double[]> PreciseCache = new();

    public static double[] Detect(WavData wav, double startSeconds, double lengthSeconds, int width)
    {
        var track = GetPreciseTrack(wav);
        var result = new double[width];
        if (width <= 0)
        {
            return result;
        }

        for (var i = 0; i < track.Values.Length; i++)
        {
            var time = track.TimeAt(i);
            if (time < startSeconds || time > startSeconds + lengthSeconds)
            {
                continue;
            }

            var x = (int)((time - startSeconds) / lengthSeconds * width);
            if ((uint)x < (uint)width)
            {
                result[x] = track.Values[i];
            }
        }

        return result;
    }

    public static byte[] RenderFast(
        WavData wav, double startSeconds, double lengthSeconds, int width, int height,
        double? minHz = null, double? maxHz = null, bool showToneLines = false,
        bool showTargetLine = false, double targetHz = 0)
    {
        var mono = BuildMono(wav);
        const int window = 1024;
        const int hop = 1024;
        var values = new List<double>();
        for (var start = 0; start + window <= mono.Length; start += hop)
        {
            values.Add(EstimateF0(mono, start, window, wav.SampleRate));
        }

        return RenderTrack(new Track(values.ToArray(), (double)hop / wav.SampleRate),
            startSeconds, lengthSeconds, width, height, minHz, maxHz, showToneLines, showTargetLine, targetHz);
    }

    public static byte[] Render(
        WavData wav, double startSeconds, double lengthSeconds, int width, int height,
        out double[] pitches, double? minHz = null, double? maxHz = null, bool showToneLines = false,
        bool showTargetLine = false, double targetHz = 0)
    {
        var track = GetPreciseTrack(wav);
        pitches = Detect(wav, startSeconds, lengthSeconds, width);
        return RenderTrack(track, startSeconds, lengthSeconds, width, height, minHz, maxHz,
            showToneLines, showTargetLine, targetHz);
    }

    /// <summary>
    /// 单点 F0 估计（zeroCross 用）。窗口默认 10ms，与旧版 Snack
    /// <c>pitch -framelength 0.01 -windowlength 0.01 -maxpitch 800</c> 的帧长一致。
    /// </summary>
    public static double EstimateF0At(WavData wav, int startSample, double windowSeconds = 0.01)
    {
        ArgumentNullException.ThrowIfNull(wav);
        var mono = BuildMono(wav);
        var window = Math.Clamp((int)Math.Round(windowSeconds * wav.SampleRate), 4, Math.Max(wav.FrameCount, 4));
        var start = Math.Clamp(startSample, 0, Math.Max(mono.Length - window, 0));
        return EstimateF0(mono, start, window, wav.SampleRate);
    }

    /// <summary>按固定帧长输出整段 F0 序列（无声帧为 0），供 CV 参数推定使用。</summary>
    public static double[] EstimateF0Series(WavData wav, double frameSeconds = 0.002, double windowSeconds = 0.02)
    {
        ArgumentNullException.ThrowIfNull(wav);
        var mono = BuildMono(wav);
        var hop = Math.Max((int)Math.Round(frameSeconds * wav.SampleRate), 1);
        var window = Math.Clamp((int)Math.Round(windowSeconds * wav.SampleRate), 4, Math.Max(mono.Length, 4));
        var count = Math.Max((mono.Length + hop - 1) / hop, 1);
        var values = new double[count];
        for (var frame = 0; frame < count; frame++)
        {
            var start = Math.Clamp(frame * hop, 0, Math.Max(mono.Length - window, 0));
            values[frame] = EstimateF0(mono, start, window, wav.SampleRate);
        }

        return values;
    }

    private static Track GetPreciseTrack(WavData wav)
    {
        if (PreciseCache.TryGetValue(wav, out var cached))
        {
            return new Track(cached, (double)Math.Max(1, (int)Math.Ceiling(wav.SampleRate * 0.005)) / wav.SampleRate);
        }

        var mono = BuildMono(wav);
        var x = new double[mono.Length];
        for (var i = 0; i < mono.Length; i++)
        {
            x[i] = mono[i] / 32768.0;
        }

        var nhop = Math.Max(1, (int)Math.Ceiling(wav.SampleRate * 0.005));
        var nf = Math.Max(512, (int)Math.Ceiling(wav.SampleRate * 0.025));
        var config = PyinConfig.Init(nhop);
        config.fmin = 32.70;
        config.fmax = 2093.0;
        config.nf = nf;
        config.w = nf / 3;
        config.trange = PyinConfig.Trange(config.nq, config.fmin, config.fmax);

        var values = x.Length >= nf ? Pyin.Analyze(config, x, x.Length, wav.SampleRate) : [];
        PreciseCache.AddOrUpdate(wav, values);
        return new Track(values, (double)nhop / wav.SampleRate);
    }

    private static byte[] RenderTrack(
        Track track, double startSeconds, double lengthSeconds, int width, int height,
        double? minHz, double? maxHz, bool showToneLines, bool showTargetLine, double targetHz)
    {
        var pixels = new byte[width * height * 4];
        var buffer = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(pixels.AsSpan());
        buffer.Fill(0xFFFFFFFF);
        if (width <= 0 || height <= 0 || lengthSeconds <= 0)
        {
            return pixels;
        }

        const int keyWidth = 64;
        var plotWidth = Math.Max(width - keyWidth, 1);

        if (minHz is null || maxHz is null)
        {
            var min = double.MaxValue;
            var max = 0.0;
            for (var i = 0; i < track.Values.Length; i++)
            {
                var hz = track.Values[i];
                if (hz <= 0)
                {
                    continue;
                }

                var time = track.TimeAt(i);
                if (time < startSeconds || time > startSeconds + lengthSeconds)
                {
                    continue;
                }

                min = Math.Min(min, hz);
                max = Math.Max(max, hz);
            }

            if (max <= 0 || min > max)
            {
                return pixels;
            }

            minHz = Math.Max(min - 20, 30);
            maxHz = max + 20;
        }

        var low = Math.Max(minHz.Value, 20);
        var high = Math.Max(maxHz.Value, low + 10);
        var lowMidi = Midi(low);
        var highMidi = Midi(high);
        if (highMidi - lowMidi < 1)
        {
            highMidi = lowMidi + 1;
        }

        // 钢琴键（参考旧版 semitone 模式）。
        var keyBrush = 0xFFFFFFFFu;
        var blackBrush = 0xFF505050u;
        var lineBrush = 0xFF888888u;
        for (var midi = (int)Math.Floor(lowMidi); midi <= (int)Math.Ceiling(highMidi); midi++)
        {
            var y0 = MidiToY(midi, lowMidi, highMidi, height);
            var y1 = MidiToY(midi + 1, lowMidi, highMidi, height);
            var top = Math.Min(y0, y1);
            var bottom = Math.Max(y0, y1);
            var isBlack = (midi % 12) is 1 or 3 or 6 or 8 or 10;
            for (var y = Math.Max(top, 0); y <= Math.Min(bottom, height - 1); y++)
            {
                for (var x = 0; x < keyWidth; x++)
                {
                    buffer[(y * width) + x] = isBlack && x < (keyWidth * 2 / 3) ? blackBrush : keyBrush;
                }
            }

            var lineY = Math.Clamp(top, 0, height - 1);
            for (var x = 0; x < keyWidth; x++)
            {
                buffer[(lineY * width) + x] = lineBrush;
            }

            if (midi % 12 == 0 && top >= 8 && top < height - 2)
            {
                var label = $"C{midi / 12 - 1}";
                WriteLabel(buffer, width, height, 2, top - 7, label, 0xFF303030);
            }
        }

        const uint blue = 0xFF0000FF;
        if (showToneLines)
        {
            for (var midi = (int)Math.Ceiling(lowMidi); midi <= (int)Math.Floor(highMidi); midi++)
            {
                var y = MidiToY(midi, lowMidi, highMidi, height);
                var color = (midi % 12) is 1 or 3 or 6 or 8 or 10 ? 0xFFF0C050u : 0xFFA0C0F0u;
                for (var x = keyWidth; x < width; x++)
                {
                    buffer[(y * width) + x] = color;
                }
            }
        }

        if (showTargetLine && targetHz > 0)
        {
            var y = MidiToY(Midi(targetHz), lowMidi, highMidi, height);
            for (var x = keyWidth; x < width; x++)
            {
                buffer[(y * width) + x] = 0xFF0000FF;
            }
        }

        for (var i = 0; i < track.Values.Length; i++)
        {
            var hz = track.Values[i];
            if (hz <= 0)
            {
                continue;
            }

            var time = track.TimeAt(i);
            if (time < startSeconds || time > startSeconds + lengthSeconds)
            {
                continue;
            }

            var x = keyWidth + (int)((time - startSeconds) / lengthSeconds * plotWidth);
            var y = MidiToY(Midi(hz), lowMidi, highMidi, height);
            if ((uint)x >= (uint)width)
            {
                continue;
            }

            for (var dy = -1; dy <= 1; dy++)
            {
                for (var dx = -1; dx <= 1; dx++)
                {
                    var px = x + dx;
                    var py = y + dy;
                    if ((uint)px < (uint)width && (uint)py < (uint)height)
                    {
                        buffer[(py * width) + px] = blue;
                    }
                }
            }
        }

        return pixels;
    }

    private static double Midi(double hz) => 69 + (12 * Math.Log2(hz / 440));

    private static int MidiToY(double midi, double lowMidi, double highMidi, int height)
        => Math.Clamp((int)(height - 1 - ((midi - lowMidi) / (highMidi - lowMidi) * (height - 2))), 0, height - 1);

    /// <summary>极简 3×5 像素字体，只用于钢琴键上的 C 音标签。</summary>
    private static void WriteLabel(Span<uint> buffer, int width, int height, int x, int y, string text, uint color)
    {
        foreach (var ch in text)
        {
            for (var dy = 0; dy < 5; dy++)
            {
                for (var dx = 0; dx < 3; dx++)
                {
                    if (((Glyph(ch) >> (dy * 3 + dx)) & 1) == 0)
                    {
                        continue;
                    }

                    var px = x + dx;
                    var py = y + dy;
                    if ((uint)px < (uint)width && (uint)py < (uint)height)
                    {
                        buffer[(py * width) + px] = color;
                    }
                }
            }

            x += 4;
        }
    }

    private static int Glyph(char ch) => ch switch
    {
        'C' => 0b111_101_101_101_111,
        '0' => 0b111_101_101_101_111,
        '1' => 0b010_110_010_010_111,
        '2' => 0b111_001_111_100_111,
        '3' => 0b111_001_111_001_111,
        '4' => 0b101_101_111_001_001,
        '5' => 0b111_100_111_001_111,
        '6' => 0b111_100_111_101_111,
        '7' => 0b111_001_010_010_010,
        '8' => 0b111_101_111_101_111,
        '9' => 0b111_101_111_001_111,
        _ => 0,
    };

    private static double EstimateF0(double[] samples, int start, int window, int sampleRate)
    {
        const double fmin = 80;
        const double fmax = 2000;
        var minLag = Math.Max(2, (int)(sampleRate / fmax));
        var maxLag = (int)(sampleRate / fmin);
        if (maxLag >= window)
        {
            maxLag = window - 1;
        }

        var bestR = -2.0;
        var bestLag = minLag;
        for (var lag = minLag; lag < maxLag; lag++)
        {
            double num = 0, den1 = 0, den2 = 0;
            var count = window - lag;
            for (var i = 0; i < count; i++)
            {
                double a = samples[start + i];
                double b = samples[start + i + lag];
                num += a * b;
                den1 += a * a;
                den2 += b * b;
            }

            var r = num / Math.Sqrt(Math.Max(den1 * den2, 1e-12));
            // 取第一个足够强的相关峰，避免倍周期（octave）错误。
            if (r >= 0.9)
            {
                return (double)sampleRate / lag;
            }

            if (r > bestR)
            {
                bestR = r;
                bestLag = lag;
            }
        }

        return bestR < 0.75 ? 0 : (double)sampleRate / bestLag;
    }

    private static double[] BuildMono(WavData wav)
    {
        var mono = new double[wav.FrameCount];
        for (var i = 0; i < mono.Length; i++)
        {
            var sum = 0.0;
            for (var ch = 0; ch < wav.Channels; ch++)
            {
                sum += wav.Samples[(i * wav.Channels) + ch];
            }

            mono[i] = sum / wav.Channels;
        }

        return mono;
    }
}
