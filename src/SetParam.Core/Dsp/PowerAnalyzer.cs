using SetParam.Core.Audio;

namespace SetParam.Core.Dsp;

public sealed class PowerOptions
{
    /// <summary>旧版 power(frameLength)，默认 0.02 s。</summary>
    public double FrameSeconds { get; init; } = 0.02;

    /// <summary>旧版 power(windowLength)，默认 0.01 s。</summary>
    public double WindowSeconds { get; init; } = 0.01;

    /// <summary>旧版 power(preemphasis)，默认 0.97。</summary>
    public double PreEmphasis { get; init; } = 0.97;

    public string Window { get; init; } = "Hanning";
}

/// <summary>
/// 旧版 Snack <c>snd power</c> 的移植：
/// 逐帧预加重 → 加窗 → 均方 → <c>10*log10(meanSquare)</c>（原始幅度域，满幅约 90 dB）。
/// 供功率面板和 CV 参数自动推定共用。
/// </summary>
public static class PowerAnalyzer
{
    /// <summary>
    /// 计算功率序列（dB）。<paramref name="startSeconds"/> / <paramref name="endSeconds"/>
    /// 对应旧版 Snack <c>power -start/-end</c>：第 0 帧从 <paramref name="startSeconds"/> 起算；
    /// <paramref name="endSeconds"/> 为 NaN（默认）时算到文件末尾。
    /// </summary>
    public static double[] Compute(
        WavData wav,
        PowerOptions? options = null,
        double startSeconds = 0,
        double endSeconds = double.NaN)
    {
        ArgumentNullException.ThrowIfNull(wav);
        options ??= new PowerOptions();
        var hop = Math.Max((int)Math.Round(options.FrameSeconds * wav.SampleRate), 1);
        var windowLength = Math.Max((int)Math.Round(options.WindowSeconds * wav.SampleRate), 2);
        var window = BuildWindow(options.Window, windowLength);

        var startSample = Math.Clamp(
            (int)Math.Round(Math.Max(startSeconds, 0) * wav.SampleRate),
            0,
            Math.Max(wav.FrameCount, 0));
        var endSample = double.IsNaN(endSeconds)
            ? wav.FrameCount
            : Math.Clamp((int)Math.Round(endSeconds * wav.SampleRate), startSample, wav.FrameCount);
        var frameCount = Math.Max(endSample - startSample, 0);
        var frames = Math.Max((frameCount + hop - 1) / hop, 1);
        var values = new double[frames];
        var channels = wav.Channels;
        var preEmphasis = Math.Clamp(options.PreEmphasis, 0, 1);

        for (var frame = 0; frame < frames; frame++)
        {
            var start = startSample + (frame * hop);
            double sum = 0;
            var previous = 0.0;
            for (var i = 0; i < windowLength; i++)
            {
                var index = start + i;
                var sample = 0.0;
                if ((uint)index < (uint)wav.FrameCount)
                {
                    for (var ch = 0; ch < channels; ch++)
                    {
                        sample += wav.Samples[(index * channels) + ch];
                    }

                    sample /= channels;
                }

                var emphasized = sample - (preEmphasis * previous);
                previous = sample;
                var windowed = emphasized * window[i];
                sum += windowed * windowed;
            }

            var meanSquare = sum / windowLength;
            values[frame] = 10 * Math.Log10(Math.Max(meanSquare, 1e-20));
        }

        return values;
    }

    private static double[] BuildWindow(string kind, int length)
    {
        var window = new double[length];
        for (var i = 0; i < length; i++)
        {
            var x = 2 * Math.PI * i / Math.Max(length - 1, 1);
            window[i] = kind switch
            {
                "Hamming" => 0.54 - (0.46 * Math.Cos(x)),
                "Hanning" => 0.5 - (0.5 * Math.Cos(x)),
                "Blackman" => 0.42 - (0.5 * Math.Cos(x)) + (0.08 * Math.Cos(2 * x)),
                "Bartlett" => 1 - Math.Abs((2.0 * i / Math.Max(length - 1, 1)) - 1),
                _ => 1,
            };
        }

        return window;
    }
}
