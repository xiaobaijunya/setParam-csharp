using SetParam.Core.Audio;
using SetParam.Core.Dsp;
using Xunit;

namespace SetParam.Core.Tests;

public sealed class PitchMethodTests
{
    private static WavData Sine(double hertz, int sampleRate = 44100, double seconds = 0.5, double amplitude = 10000)
    {
        var count = (int)(sampleRate * seconds);
        var samples = new float[count];
        for (var i = 0; i < count; i++)
        {
            samples[i] = (float)(amplitude * Math.Sin(2 * Math.PI * hertz * i / sampleRate));
        }

        return new WavData(sampleRate, 1, count, samples, WavEncoding.Lin16);
    }

    [Theory]
    [InlineData("ESPS")]
    [InlineData("AMDF")]
    public void EstimateF0Series_Detects200HzOnSine(string method)
    {
        var wav = Sine(200);
        var values = PitchRenderer.EstimateF0Series(wav, 0.01, 0.02, method);

        var voiced = values.Where(v => v > 0).ToArray();
        Assert.NotEmpty(voiced);
        // 允许 ±5%。
        Assert.All(voiced, hz => Assert.InRange(hz, 190, 210));
    }

    [Fact]
    public void EstimateF0Series_AmdfReturnsZeroForSilence()
    {
        var wav = new WavData(44100, 1, 44100, new float[44100], WavEncoding.Lin16);
        Assert.All(PitchRenderer.EstimateF0Series(wav, 0.01, 0.02, "AMDF"), hz => Assert.Equal(0, hz));
    }
}
