namespace SetParam.Core.Audio;

/// <summary>
/// 旧版 <c>playUttTiming</c>（F8）的离线混音：
/// 节拍器 click + 当前行 S..E 片段，按先行发声位置对齐到最后一拍。
/// click 音在旧版是 guideBGM/click.wav；本实现用 1 kHz 衰减短音代替，
/// 混音位置/节拍长度/预拍数照旧版。
/// </summary>
public static class UttTimingMixer
{
    public static WavData Build(
        WavData source,
        double sSeconds,
        double eSeconds,
        double pSeconds,
        int preCount,
        double tempo,
        double mix = 0.5,
        int sampleRate = 0)
    {
        ArgumentNullException.ThrowIfNull(source);
        var rate = sampleRate > 0 ? sampleRate : source.SampleRate;
        var mono = AudioTools.ConvertToMono(source);
        var beat = Math.Max((int)Math.Round(rate * 60d / Math.Max(tempo, 1)), 1);
        var click = BuildClick(rate);
        var clickLength = click.Length;

        var s = Math.Clamp((int)Math.Round(sSeconds * rate), 0, Math.Max(mono.FrameCount - 1, 0));
        var e = Math.Clamp((int)Math.Round(eSeconds * rate), s, mono.FrameCount);
        var p = Math.Clamp((int)Math.Round(pSeconds * rate), 0, Math.Max(mono.FrameCount - 1, 0));
        var sandP = p - s;
        var pre = Math.Clamp(preCount, 0, 20);

        var mixStart = (pre * beat) - sandP + clickLength;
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

        s = Math.Clamp(s, 0, Math.Max(mono.FrameCount - 1, 0));
        e = Math.Clamp(e, s, mono.FrameCount);
        mixStart = Math.Max(mixStart, 0);
        var length = Math.Max((pre + 1) * beat, mixStart + (e - s)) + 16;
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

        for (var i = 0; i < e - s && mixStart + i < length; i++)
        {
            samples[mixStart + i] += mono.Samples[s + i] * voiceGain;
        }

        return new WavData(rate, 1, length, samples, WavEncoding.Lin16);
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
