using SetParam.Core.Audio;
using SetParam.Core.Dsp;
using Xunit;

namespace SetParam.Core.Tests;

public sealed class PowerAnalyzerTests
{
    [Fact]
    public void Compute_SilenceIsVeryLow()
    {
        var wav = new WavData(44100, 1, 4410, new float[4410], WavEncoding.Lin16);
        var power = PowerAnalyzer.Compute(wav);
        Assert.All(power, value => Assert.True(value < -100));
    }

    [Fact]
    public void Compute_SineHasExpectedMagnitude()
    {
        var samples = new float[44100];
        for (var i = 0; i < samples.Length; i++)
        {
            samples[i] = (float)(10000 * Math.Sin(2 * Math.PI * 1000 * i / 44100.0));
        }

        var wav = new WavData(44100, 1, samples.Length, samples, WavEncoding.Lin16);
        var power = PowerAnalyzer.Compute(wav);
        var middle = power[power.Length / 2];
        // 原始均方约 77 dB；汉宁窗再减约 4 dB，0.97 预加重在 1 kHz 再减约 17 dB。
        Assert.InRange(middle, 50, 60);
    }

    [Fact]
    public void Compute_FrameCountFollowsFrameLength()
    {
        var wav = new WavData(1000, 1, 1000, new float[1000], WavEncoding.Lin16);
        var power = PowerAnalyzer.Compute(wav, new PowerOptions { FrameSeconds = 0.01 });
        Assert.Equal(100, power.Length);
    }
}
