using SetParam.Core.Audio;
using SetParam.Core.Dsp;
using Xunit;

namespace SetParam.Core.Tests;

public sealed class ParamEstimatorTests
{
    [Fact]
    public void DefaultWindowMatchesLegacyPointZeroOneSeconds()
    {
        // 旧版 power(windowLength) / f0(windowLength) 都是 0.01s（globalVar.tcl:96,145）。
        Assert.Equal(0.01, new ParamEstimateOptions().WindowSeconds, 10);
    }

    [Fact]
    public void Estimate_FindsUtteranceBounds()
    {
        const int rate = 44100;
        var total = (int)(rate * 0.8);
        var samples = new float[total];
        var start = (int)(rate * 0.1);
        var end = (int)(rate * 0.6);
        for (var i = start; i < end; i++)
        {
            samples[i] = (float)(10000 * Math.Sin(2 * Math.PI * 440 * (i - start) / rate));
        }

        var wav = new WavData(rate, 1, total, samples, WavEncoding.Lin16);
        var result = ParamEstimator.Estimate(wav);

        Assert.InRange(result.S, 0.07, 0.13);
        Assert.InRange(result.E, 0.53, 0.65);
        Assert.True(result.C >= result.S + 0.0009);
        Assert.InRange(result.P, result.S, result.E);
        Assert.InRange(result.O, result.S, result.P + 1e-6);
    }
}
