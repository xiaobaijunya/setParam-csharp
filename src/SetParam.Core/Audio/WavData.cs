namespace SetParam.Core.Audio;

/// <summary>Snack 的样本编码类型（决定显示时的归一化方式）。</summary>
public enum WavEncoding
{
    Lin8Offset,
    Lin8,
    Lin16,
    Lin24,
    Lin32,
    Float,
}

/// <summary>
/// 解码后的 WAV 数据：交错声道、原始幅度域（与 Snack 的 FSAMPLE 一致）。
/// 波形渲染直接使用这些值，不做归一化，以保证与旧版像素一致。
/// </summary>
public sealed class WavData
{
    public WavData(
        int sampleRate,
        int channels,
        int frameCount,
        float[] samples,
        WavEncoding encoding,
        int bitDepth = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(channels);
        ArgumentOutOfRangeException.ThrowIfNegative(frameCount);
        ArgumentNullException.ThrowIfNull(samples);

        if (samples.Length != (long)frameCount * channels)
        {
            throw new ArgumentException("样本数与帧数/声道数不匹配。", nameof(samples));
        }

        SampleRate = sampleRate;
        Channels = channels;
        FrameCount = frameCount;
        Samples = samples;
        Encoding = encoding;
        BitDepth = bitDepth > 0 ? bitDepth : encoding switch
        {
            WavEncoding.Lin8Offset or WavEncoding.Lin8 => 8,
            WavEncoding.Lin16 => 16,
            WavEncoding.Lin24 => 24,
            _ => 32,
        };

        float max = 0f;
        float min = 0f;
        foreach (var sample in samples)
        {
            if (sample > max)
            {
                max = sample;
            }

            if (sample < min)
            {
                min = sample;
            }
        }

        MaxSample = max;
        MinSample = min;
    }

    public int SampleRate { get; }

    public int Channels { get; }

    public int FrameCount { get; }

    /// <summary>交错样本（帧 0 声道 0、帧 0 声道 1、……）。</summary>
    public float[] Samples { get; }

    public WavEncoding Encoding { get; }

    /// <summary>源文件位深（Float 可为 32 或 64）；未显式给出时按 <see cref="Encoding"/> 推断。</summary>
    public int BitDepth { get; }

    public double DurationSeconds => (double)FrameCount / SampleRate;

    /// <summary>Snack <c>sound->maxsamp</c>：文件全局最大值；渲染过程会像 Snack 一样只增不减。</summary>
    public float MaxSample { get; internal set; }

    /// <summary>Snack <c>sound->minsamp</c>：文件全局最小值。</summary>
    public float MinSample { get; internal set; }
}
