using System.Globalization;
using System.Text;
using SetParam.Core.Audio;

namespace SetParam.Core.Dsp;

/// <summary>
/// 旧版 Estimator 的 FIR 预处理：<c>tools/hpf-2500-31.txt</c> / <c>tools/lpf-4000-31.txt</c>
/// 是 sox <c>fir</c> 的系数文本（每行一个系数，共 31 个）。
/// <para>
/// 旧版流程（proc-setParam.tcl:6140）：先用 sox 生成滤波后的临时 wav，再对滤波结果重算功率，
/// 用它来定“先行发声（P）”。这里用同一组系数做直接卷积（不归一化、不补偿群延迟），
/// 输出长度与输入相同（末尾补零），功率帧位置与旧版一致。
/// </para>
/// </summary>
public static class FirFilter
{
    /// <summary>解析 FIR 系数文本：按空白切分，逐个按不变文化解析为 double。</summary>
    /// <exception cref="FormatException">出现非数字 token。</exception>
    public static double[] ParseCoefficients(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        var tokens = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var coefficients = new double[tokens.Length];
        for (var i = 0; i < tokens.Length; i++)
        {
            if (!double.TryParse(tokens[i], NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            {
                throw new FormatException($"FIR 系数不是有效数字：{tokens[i]}");
            }

            coefficients[i] = value;
        }

        return coefficients;
    }

    /// <summary>读取系数文件（纯 ASCII；为兼容用户手工编辑，允许 UTF-8/BOM，非法字节按 CP932 解）。</summary>
    public static double[] LoadCoefficients(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        var bytes = File.ReadAllBytes(path);
        string text;
        try
        {
            text = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            text = Encoding.ASCII.GetString(bytes);
        }

        return ParseCoefficients(text);
    }

    /// <summary>直接卷积（FIR），零填充使输出长度与输入相同。</summary>
    public static float[] Apply(ReadOnlySpan<float> samples, IReadOnlyList<double> coefficients)
    {
        ArgumentNullException.ThrowIfNull(coefficients);
        var result = new float[samples.Length];
        if (samples.Length == 0 || coefficients.Count == 0)
        {
            samples.CopyTo(result);
            return result;
        }

        for (var n = 0; n < samples.Length; n++)
        {
            double sum = 0;
            for (var k = 0; k <= Math.Min(n, coefficients.Count - 1); k++)
            {
                sum += samples[n - k] * coefficients[k];
            }

            result[n] = (float)sum;
        }

        return result;
    }

    /// <summary>对整段 wav 的每个声道分别做 FIR，保持声道数/采样率/编码不变。</summary>
    public static WavData Apply(WavData wav, IReadOnlyList<double> coefficients)
    {
        ArgumentNullException.ThrowIfNull(wav);
        ArgumentNullException.ThrowIfNull(coefficients);
        var channels = wav.Channels;
        var frames = wav.FrameCount;
        var output = new float[wav.Samples.Length];

        if (channels == 1)
        {
            Apply(wav.Samples.AsSpan(), coefficients).CopyTo(output, 0);
        }
        else
        {
            var channel = new float[frames];
            var filtered = new float[frames];
            for (var ch = 0; ch < channels; ch++)
            {
                for (var i = 0; i < frames; i++)
                {
                    channel[i] = wav.Samples[(i * channels) + ch];
                }

                filtered = Apply(channel.AsSpan(), coefficients);
                for (var i = 0; i < frames; i++)
                {
                    output[(i * channels) + ch] = filtered[i];
                }
            }
        }

        return new WavData(wav.SampleRate, channels, frames, output, wav.Encoding, wav.BitDepth);
    }
}
