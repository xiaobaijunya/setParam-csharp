namespace SetParam.Core.Audio;

/// <summary>
/// 旧版音频工具的最小实现：
/// - <c>removeDCall</c>：Snack IIR 滤波器 numerator "0.99 -0.99"、denominator "1 -0.99"；
/// - <c>convertMonoAll</c>：多声道取平均变单声道。
/// 都是原地修改样本数组，调用方负责写回。
/// </summary>
public static class AudioTools
{
    /// <summary>旧版 removeDCall 的 IIR：y[n] = 0.99*x[n] - 0.99*x[n-1] + 0.99*y[n-1]。</summary>
    public static void RemoveDc(WavData wav)
    {
        ArgumentNullException.ThrowIfNull(wav);
        var channels = wav.Channels;
        var samples = wav.Samples;
        for (var ch = 0; ch < channels; ch++)
        {
            var previousX = 0f;
            var previousY = 0f;
            for (var frame = 0; frame < wav.FrameCount; frame++)
            {
                var index = (frame * channels) + ch;
                var x = samples[index];
                var y = (0.99f * x) - (0.99f * previousX) + (0.99f * previousY);
                samples[index] = y;
                previousX = x;
                previousY = y;
            }
        }

        RecomputeMinMax(wav);
    }

    /// <summary>多声道平均成单声道。已经是单声道时返回原对象。</summary>
    public static WavData ConvertToMono(WavData wav)
    {
        ArgumentNullException.ThrowIfNull(wav);
        if (wav.Channels == 1)
        {
            return wav;
        }

        var channels = wav.Channels;
        var mono = new float[wav.FrameCount];
        for (var frame = 0; frame < wav.FrameCount; frame++)
        {
            var sum = 0f;
            for (var ch = 0; ch < channels; ch++)
            {
                sum += wav.Samples[(frame * channels) + ch];
            }

            mono[frame] = sum / channels;
        }

        return new WavData(wav.SampleRate, 1, wav.FrameCount, mono, wav.Encoding, wav.BitDepth);
    }

    /// <summary>截取 [startFrame, endFrame) 并返回新对象。空 wav 返回空对象（不抛异常）。</summary>
    public static WavData Trim(WavData wav, int startFrame, int endFrame)
    {
        ArgumentNullException.ThrowIfNull(wav);
        if (wav.FrameCount == 0)
        {
            return new WavData(wav.SampleRate, wav.Channels, 0, [], wav.Encoding, wav.BitDepth);
        }

        startFrame = Math.Clamp(startFrame, 0, wav.FrameCount - 1);
        endFrame = Math.Clamp(endFrame, startFrame + 1, wav.FrameCount);
        var frames = endFrame - startFrame;
        var channels = wav.Channels;
        var samples = new float[frames * channels];
        Array.Copy(wav.Samples, startFrame * channels, samples, 0, samples.Length);
        return new WavData(wav.SampleRate, channels, frames, samples, wav.Encoding, wav.BitDepth);
    }

    /// <summary>
    /// 旧版 doZeroCross 的搜索：在 [sample-half, sample+half] 内找最大瞬时值，
    /// 返回该最大值之前最近的一次“上穿零”（前一帧 &lt;= 0 且当前 &gt; 0）。
    /// 只取第 0 声道，和旧版 <c>sWork sample</c> 的用法一致。
    /// </summary>
    public static int FindUpwardZeroCrossing(WavData wav, int sample, int halfRangeSamples)
    {
        ArgumentNullException.ThrowIfNull(wav);
        if (wav.FrameCount == 0)
        {
            return 0;
        }

        var channels = wav.Channels;
        var start = Math.Clamp(sample - halfRangeSamples, 0, wav.FrameCount - 1);
        var end = Math.Clamp(sample + halfRangeSamples, start + 1, wav.FrameCount);
        var max = wav.Samples[start * channels];
        var zeroCrossing = start;
        var maxZeroCrossing = start;
        for (var i = start + 1; i < end; i++)
        {
            var previous = wav.Samples[(i - 1) * channels];
            var current = wav.Samples[i * channels];
            if (previous <= 0 && current > 0)
            {
                zeroCrossing = i - 1;
            }

            if (current > max)
            {
                max = current;
                maxZeroCrossing = zeroCrossing;
            }
        }

        return maxZeroCrossing;
    }

    private static void RecomputeMinMax(WavData wav)
    {
        var max = 0f;
        var min = 0f;
        foreach (var sample in wav.Samples)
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

        wav.MaxSample = max;
        wav.MinSample = min;
    }
}
