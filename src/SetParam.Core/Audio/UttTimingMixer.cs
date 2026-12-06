namespace SetParam.Core.Audio;

/// <summary>
/// 旧版 <c>playUttTiming</c>（F8）的离线混音：
/// 节拍器 click + 各行 S..E 片段，按先行发声位置对齐到最后一拍。
/// click 音在旧版是 guideBGM/click.wav；本实现优先用 <see cref="LoadClickSamples"/> 载入的
/// click.wav 样本，载入失败时退回 1 kHz 衰减短音，混音位置/节拍长度/预拍数照旧版。
/// </summary>
public static class UttTimingMixer
{
    /// <summary>旧版 playUttTiming 一次最多试听 20 行（proc-setParam.tcl:2937）。</summary>
    public const int MaxRows = 20;

    public static WavData Build(
        WavData source,
        double sSeconds,
        double eSeconds,
        double pSeconds,
        int preCount,
        double tempo,
        double mix = 0.5,
        int sampleRate = 0,
        double beatSeconds = 0)
        => BuildMulti(source, [(sSeconds, eSeconds, pSeconds)], preCount, tempo, mix, sampleRate, null, beatSeconds);

    /// <summary>
    /// 单行混音，允许显式传入 click 样本（旧版 uttTiming(clickSnd) 的采样）。
    /// <paramref name="clickSamples"/> 为 null/空时退回合成短音。
    /// </summary>
    public static WavData Build(
        WavData source,
        double sSeconds,
        double eSeconds,
        double pSeconds,
        int preCount,
        double tempo,
        double mix,
        int sampleRate,
        float[]? clickSamples,
        double beatSeconds = 0)
        => BuildMulti(source, [(sSeconds, eSeconds, pSeconds)], preCount, tempo, mix, sampleRate, clickSamples, beatSeconds);

    /// <summary>
    /// 多行混音。严格照旧版循环：
    /// 逐行 crop S..E（E&lt;=S 时该行没有声音）、按 <c>preCount * beat - (P-S)</c> 对齐，
    /// S..P 超过一拍/半拍时截成最后一拍/半拍；超过 <see cref="MaxRows"/> 行截断。
    /// click 音长度决定对齐偏移（旧版 <c>[sndUtt length]</c>）。
    /// <para>
    /// <paramref name="beatSeconds"/> 对应旧版 <c>beatLength = int(sampleRate * 60 / tempo)</c>
    /// （proc-setParam.tcl:2896）。click 会像 <c>oneClick crop 0 [beatLength-1]</c>（:2897/:2903）
    /// 一样裁到一拍以内：超出部分截掉，不足一拍则原样保留。传 0（默认）时由
    /// <paramref name="tempo"/> 推出一拍，保持既有调用行为。
    /// </para>
    /// </summary>
    public static WavData BuildMulti(
        WavData source,
        IReadOnlyList<(double S, double E, double P)> rows,
        int preCount,
        double tempo,
        double mix = 0.5,
        int sampleRate = 0,
        float[]? clickSamples = null,
        double beatSeconds = 0)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(rows);
        var rate = sampleRate > 0 ? sampleRate : source.SampleRate;
        var mono = AudioTools.ConvertToMono(source);
        var beat = beatSeconds > 0
            ? Math.Max((int)Math.Round(rate * beatSeconds), 1)
            : Math.Max((int)Math.Round(rate * 60d / Math.Max(tempo, 1)), 1);
        var click = clickSamples is { Length: > 0 } ? clickSamples : BuildClick(rate);
        // 旧版 clickSnd.crop 0 [beatLength-1]：结束下标包含，所以长度恰为一拍。
        // 比一拍短的 click 保持原长（crop 的 end 超出时不再补静音）。
        if (click.Length > beat)
        {
            click = click[..beat];
        }

        var clickLength = click.Length;
        var pre = Math.Clamp(preCount, 0, MaxRows);
        var lastFrame = Math.Max(mono.FrameCount - 1, 0);

        var clips = new List<(int Start, int End, int MixStart)>();
        var count = Math.Min(rows.Count, MaxRows);
        for (var i = 0; i < count; i++)
        {
            var (sSeconds, eSeconds, pSeconds) = rows[i];
            var s = Math.Clamp((int)Math.Round(sSeconds * rate), 0, lastFrame);
            var e = Math.Clamp((int)Math.Round(eSeconds * rate), s, mono.FrameCount);
            var p = Math.Clamp((int)Math.Round(pSeconds * rate), 0, lastFrame);
            var sandP = p - s;
            var mixStart = (pre * beat) - sandP + clickLength;

            // S～P 超过一拍/半拍时，只截最后一拍/半拍参与对齐。
            if (sandP > beat)
            {
                mixStart = ((pre - 1) * beat) + clickLength;
                s = p - beat;
            }
            else if (sandP > beat / 2)
            {
                mixStart = ((pre - 1) * beat) + (beat / 2) + clickLength;
                s = p - (beat / 2);
            }

            s = Math.Clamp(s, 0, lastFrame);
            e = Math.Clamp(e, s, mono.FrameCount);
            mixStart = Math.Max(mixStart, 0);
            clips.Add((s, e, mixStart));
        }

        var length = (pre + 1) * beat;
        foreach (var (start, end, mixStart) in clips)
        {
            length = Math.Max(length, mixStart + (end - start));
        }

        length += 16;
        var samples = new float[length];
        var clickGain = (float)Math.Clamp(1 - mix, 0, 1);
        var voiceGain = (float)Math.Clamp(mix, 0, 1);

        for (var beatIndex = 0; beatIndex <= pre; beatIndex++)
        {
            var offset = beatIndex * beat;
            for (var i = 0; i < clickLength && offset + i < length; i++)
            {
                samples[offset + i] += click[i] * clickGain;
            }
        }

        foreach (var (start, end, mixStart) in clips)
        {
            for (var i = 0; i < end - start && mixStart + i < length; i++)
            {
                samples[mixStart + i] += mono.Samples[start + i] * voiceGain;
            }
        }

        return new WavData(rate, 1, length, samples, WavEncoding.Lin16);
    }

    /// <summary>
    /// 读取旧版 <c>uttTiming(clickSnd)</c> 的 click.wav：转单声道并线性重采样到
    /// <paramref name="sampleRate"/>。文件不存在/为空/读失败都返回 <c>null</c>，
    /// 调用方据此退回合成短音（旧版此时会先让用户设置 click 音）。
    /// <para>
    /// <paramref name="beatSeconds"/> &gt; 0 时按 <c>crop 0 [beatLength-1]</c>
    /// （proc-setParam.tcl:2897/2903）把样本裁到一拍以内；不足一拍保持原长。
    /// 传 0 时返回完整样本，由 <see cref="BuildMulti"/> 再按实际 tempo 裁剪。
    /// </para>
    /// </summary>
    public static float[]? LoadClickSamples(string? path, int sampleRate, double beatSeconds = 0)
    {
        if (string.IsNullOrWhiteSpace(path) || sampleRate <= 0)
        {
            return null;
        }

        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            var wav = WavDecoder.Read(path);
            var mono = AudioTools.ConvertToMono(wav);
            if (mono.FrameCount <= 0)
            {
                return null;
            }

            var samples = mono.SampleRate == sampleRate
                ? (float[])mono.Samples.Clone()
                : ResampleLinear(mono.Samples, mono.SampleRate, sampleRate);
            if (beatSeconds > 0)
            {
                var beat = Math.Max((int)Math.Round(sampleRate * beatSeconds), 1);
                if (samples.Length > beat)
                {
                    Array.Resize(ref samples, beat);
                }
            }

            return samples;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                       or InvalidDataException or ArgumentException
                                       or NotSupportedException or System.Security.SecurityException)
        {
            return null;
        }
    }

    /// <summary>线性插值重采样（单声道）。输出长度按采样率比例四舍五入，至少 1 帧。</summary>
    private static float[] ResampleLinear(float[] input, int sourceRate, int targetRate)
    {
        if (input.Length == 0)
        {
            return [];
        }

        var length = Math.Max((int)Math.Round(input.Length * (double)targetRate / sourceRate), 1);
        var output = new float[length];
        var step = (double)sourceRate / targetRate;
        for (var i = 0; i < length; i++)
        {
            var position = i * step;
            var index = (int)position;
            if (index >= input.Length)
            {
                output[i] = input[^1];
                continue;
            }

            var fraction = position - index;
            output[i] = index + 1 < input.Length
                ? (float)((input[index] * (1 - fraction)) + (input[index + 1] * fraction))
                : input[index];
        }

        return output;
    }

    private static float[] BuildClick(int sampleRate)
    {
        var length = Math.Max((int)(sampleRate * 0.03), 8);
        var click = new float[length];
        for (var i = 0; i < length; i++)
        {
            var t = (double)i / sampleRate;
            var envelope = Math.Exp(-t / 0.008);
            click[i] = (float)(8000 * Math.Sin(2 * Math.PI * 1000 * t) * envelope);
        }

        return click;
    }
}
