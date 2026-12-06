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

    private static readonly ConditionalWeakTable<WavData, Dictionary<(double Min, double Max), double[]>>
        PreciseCache = new();

    // 旧版默认分析范围：f0(min)=60 / f0(max)=800（globalVar.tcl:146-147）。
    // 但当前写死值（pYIN 32.70–2093、自相关 80–2000）是既有行为，默认参数必须保持不变，
    // 由调用方显式传入设置值时才切换（见 EstimateF0Series / Render* 的 analysisMinHz/MaxHz）。
    private const double DefaultPyinMinHz = 32.70;
    private const double DefaultPyinMaxHz = 2093.0;
    private const double DefaultAutocorrelationMinHz = 80;
    private const double DefaultAutocorrelationMaxHz = 2000;
    private const double AnalysisFloorHz = 20;

    public static double[] Detect(
        WavData wav, double startSeconds, double lengthSeconds, int width,
        double? analysisMinHz = null, double? analysisMaxHz = null)
    {
        var track = GetPreciseTrack(wav, analysisMinHz, analysisMaxHz);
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
        bool showTargetLine = false, double targetHz = 0,
        double? analysisMinHz = null, double? analysisMaxHz = null)
    {
        var mono = BuildMono(wav);
        var (fmin, fmax) = ResolveAnalysisRange(
            analysisMinHz, analysisMaxHz, wav.SampleRate, DefaultAutocorrelationMinHz, DefaultAutocorrelationMaxHz);
        const int window = 1024;
        const int hop = 1024;
        var values = new List<double>();
        for (var start = 0; start + window <= mono.Length; start += hop)
        {
            values.Add(EstimateF0(mono, start, window, wav.SampleRate, fmin, fmax));
        }

        return RenderTrack(new Track(values.ToArray(), (double)hop / wav.SampleRate),
            startSeconds, lengthSeconds, width, height, minHz, maxHz, showToneLines, showTargetLine, targetHz);
    }

    public static byte[] Render(
        WavData wav, double startSeconds, double lengthSeconds, int width, int height,
        out double[] pitches, double? minHz = null, double? maxHz = null, bool showToneLines = false,
        bool showTargetLine = false, double targetHz = 0,
        double? analysisMinHz = null, double? analysisMaxHz = null)
    {
        var track = GetPreciseTrack(wav, analysisMinHz, analysisMaxHz);
        pitches = Detect(wav, startSeconds, lengthSeconds, width, analysisMinHz, analysisMaxHz);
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
        return EstimateF0(
            mono, start, window, wav.SampleRate, DefaultAutocorrelationMinHz, DefaultAutocorrelationMaxHz);
    }

    /// <summary>
    /// 按固定帧长输出整段 F0 序列（无声帧为 0），供 CV 参数推定使用。
    /// <paramref name="method"/> 对应设置里的 F0 算法："ESPS"/"pYIN"（默认）走既有的相关法，
    /// "AMDF" 走平均幅度差函数；两者都用归一化自相关/AMDF 的谷值估计基频。
    /// <para>
    /// <paramref name="minHz"/>/<paramref name="maxHz"/> 是旧版 <c>f0(min)/f0(max)</c> 的提取范围
    /// （proc-setParam.tcl:7952-7954 <c>-maxpitch $f0(max) -minpitch $f0(min)</c>）。
    /// 传 null 时保持既有默认（80–2000）；非 null 时按 20..(sr/2) 做 sanity clamp。
    /// </para>
    /// </summary>
    public static double[] EstimateF0Series(
        WavData wav,
        double frameSeconds = 0.002,
        double windowSeconds = 0.02,
        string method = "pYIN",
        double? minHz = null,
        double? maxHz = null)
    {
        ArgumentNullException.ThrowIfNull(wav);
        var mono = BuildMono(wav);
        var hop = Math.Max((int)Math.Round(frameSeconds * wav.SampleRate), 1);
        var window = Math.Clamp((int)Math.Round(windowSeconds * wav.SampleRate), 4, Math.Max(mono.Length, 4));
        var count = Math.Max((mono.Length + hop - 1) / hop, 1);
        var useAmdf = string.Equals(method, "AMDF", StringComparison.OrdinalIgnoreCase);
        var (fmin, fmax) = ResolveAnalysisRange(
            minHz, maxHz, wav.SampleRate, DefaultAutocorrelationMinHz, DefaultAutocorrelationMaxHz);
        var values = new double[count];
        for (var frame = 0; frame < count; frame++)
        {
            var start = Math.Clamp(frame * hop, 0, Math.Max(mono.Length - window, 0));
            values[frame] = useAmdf
                ? EstimateF0Amdf(mono, start, window, wav.SampleRate, fmin, fmax)
                : EstimateF0(mono, start, window, wav.SampleRate, fmin, fmax);
        }

        return values;
    }

    private static Track GetPreciseTrack(WavData wav, double? minHz = null, double? maxHz = null)
    {
        var (fmin, fmax) = ResolveAnalysisRange(
            minHz, maxHz, wav.SampleRate, DefaultPyinMinHz, DefaultPyinMaxHz);
        var cache = PreciseCache.GetOrCreateValue(wav);
        var frameSeconds = (double)Math.Max(1, (int)Math.Ceiling(wav.SampleRate * 0.005)) / wav.SampleRate;
        if (cache.TryGetValue((fmin, fmax), out var cached))
        {
            return new Track(cached, frameSeconds);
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
        config.fmin = fmin;
        config.fmax = fmax;
        config.nf = nf;
        config.w = nf / 3;
        config.trange = PyinConfig.Trange(config.nq, config.fmin, config.fmax);

        var values = x.Length >= nf ? Pyin.Analyze(config, x, x.Length, wav.SampleRate) : [];
        cache[(fmin, fmax)] = values;
        return new Track(values, frameSeconds);
    }

    /// <summary>
    /// 把调用方给的分析范围 clamp 到可实现的区间（20 Hz..Nyquist），
    /// 默认值由各算法各自传入，保证不传时行为与既有实现完全一致。
    /// </summary>
    private static (double Min, double Max) ResolveAnalysisRange(
        double? minHz, double? maxHz, int sampleRate, double defaultMin, double defaultMax)
    {
        var nyquist = Math.Max(sampleRate / 2.0, AnalysisFloorHz);
        var min = Math.Clamp(minHz ?? defaultMin, AnalysisFloorHz, nyquist);
        var max = Math.Clamp(maxHz ?? defaultMax, AnalysisFloorHz, nyquist);
        if (max <= min)
        {
            var expanded = Math.Min(nyquist, min * 2);
            if (expanded > min)
            {
                max = expanded;
            }
            else
            {
                min = Math.Max(AnalysisFloorHz, max / 2);
            }
        }

        return (min, Math.Max(max, min));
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

    private static double EstimateF0(
        double[] samples, int start, int window, int sampleRate, double fmin, double fmax)
    {
        var minLag = Math.Max(2, (int)(sampleRate / fmax));
        var maxLag = (int)(sampleRate / fmin);
        if (maxLag >= window)
        {
            maxLag = window - 1;
        }

        if (maxLag <= minLag + 1)
        {
            return 0;
        }

        var correlations = new double[maxLag + 1];
        var bestR = -2.0;
        var bestLag = minLag;
        for (var lag = minLag; lag <= maxLag; lag++)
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
            correlations[lag] = r;
            if (r > bestR)
            {
                bestR = r;
                bestLag = lag;
            }
        }

        // 取第一个足够强的局部相关峰。直接取“第一个 r>=0.9 的 lag”会因为周期的
        // 余弦形状提前十几 sample，导致基频偏高（200Hz 测成 214Hz）。
        for (var lag = minLag + 1; lag < maxLag; lag++)
        {
            if (correlations[lag] >= 0.9 &&
                correlations[lag] >= correlations[lag - 1] &&
                correlations[lag] > correlations[lag + 1])
            {
                return (double)sampleRate / lag;
            }
        }

        return bestR < 0.75 ? 0 : (double)sampleRate / bestLag;
    }

    /// <summary>
    /// AMDF（平均幅度差函数）基频估计：找使 Σ|x[i]-x[i+lag]|/count 最小的 lag。
    /// 只用于设置里选择 "AMDF" 时的预览/推定，实现简单但足以在纯音上给出正确 Hz。
    /// </summary>
    private static double EstimateF0Amdf(
        double[] samples, int start, int window, int sampleRate, double fmin, double fmax)
    {
        var minLag = Math.Max(2, (int)(sampleRate / fmax));
        var maxLag = Math.Min(window / 2, (int)(sampleRate / fmin));
        if (maxLag <= minLag)
        {
            return 0;
        }

        // 能量过低（静音）时判为无声，避免把噪声当基频。
        double energy = 0;
        for (var i = 0; i < window; i++)
        {
            energy += samples[start + i] * samples[start + i];
        }

        if (Math.Sqrt(energy / window) < 16)
        {
            return 0;
        }

        var best = double.MaxValue;
        var bestLag = minLag;
        var distances = new double[maxLag];
        for (var lag = minLag; lag < maxLag; lag++)
        {
            double sum = 0;
            var count = window - lag;
            for (var i = 0; i < count; i++)
            {
                sum += Math.Abs(samples[start + i] - samples[start + i + lag]);
            }

            distances[lag] = sum / count;
        }

        // 跳过 lag 很小处的“半周期”，在第一个明显下降后的局部谷值取最小。
        for (var lag = minLag + 1; lag < maxLag - 1; lag++)
        {
            var value = distances[lag];
            if (value > distances[lag - 1] || value > distances[lag + 1])
            {
                continue;
            }

            if (value < best)
            {
                best = value;
                bestLag = lag;
            }
        }

        if (best == double.MaxValue)
        {
            return 0;
        }

        var hz = (double)sampleRate / bestLag;
        return hz >= fmin && hz <= fmax ? hz : 0;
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
