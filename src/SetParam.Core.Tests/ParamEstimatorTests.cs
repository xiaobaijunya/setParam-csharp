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

    /// <summary>
    /// 静音 → 轻声有声段（200Hz，功率介于 uttLow 与 vLow 之间，或略高于 vLow）
    /// → 响母音段（2kHz）。<paramref name="quietAmplitude"/> 用来调轻声段功率。
    /// </summary>
    private static WavData BuildConsonantThenVowel(int rate = 16000, double quietAmplitude = 1200)
    {
        var total = (int)(rate * 0.8);
        var samples = new float[total];
        void Fill(double from, double to, double hz, double amplitude)
        {
            var start = (int)(from * rate);
            var end = (int)(to * rate);
            for (var i = start; i < end; i++)
            {
                samples[i] = (float)(amplitude * Math.Sin(2 * Math.PI * hz * (i - start) / rate));
            }
        }

        Fill(0.1, 0.3, 200, quietAmplitude); // 轻声（有声但功率低）
        Fill(0.3, 0.7, 2000, 8000);          // 母音
        return new WavData(rate, 1, total, samples, WavEncoding.Lin16);
    }

    [Fact]
    public void Estimate_OverlapPatterns_TableDrivenPrefixMatch()
    {
        var wav = BuildConsonantThenVowel();
        var options = new ParamEstimateOptions { OverlapPatterns = ["ka"] };

        var matched = ParamEstimator.Estimate(wav, "kakiku.wav", options);
        var unmatched = ParamEstimator.Estimate(wav, "a.wav", options);

        Assert.True(matched.P > matched.S + 0.02, "本用例需要 P 明显晚于 S，才能验证 O 的比例公式。");
        Assert.Equal(matched.S + ((matched.P - matched.S) * 0.4), matched.O, 6);
        Assert.Equal(unmatched.S, unmatched.O, 6);
    }

    [Fact]
    public void Estimate_FilterPatterns_ChangeNothingWhenNotMatched()
    {
        var wav = BuildConsonantThenVowel(quietAmplitude: 4000);
        var plain = ParamEstimator.Estimate(wav, "a.wav", new ParamEstimateOptions());
        var notMatched = ParamEstimator.Estimate(wav, "a.wav", new ParamEstimateOptions
        {
            HighPassPatterns = ["x"],
            HighPassCoefficients = [1.0, -1.0],
        });

        Assert.Equal(plain.P, notMatched.P, 6);
    }

    [Fact]
    public void Estimate_HighPassFilter_ShiftsPreUtteranceToVowelOnset()
    {
        // 旧版：命中 hpfPattern 时先 FIR 再重算功率定 P。
        // 轻声段功率略高于 vLow（40dB），被 [1,-1] 高通压到阈值以下后，
        // P 从 0.1s 移到母音起点 0.3s 附近。
        var wav = BuildConsonantThenVowel(quietAmplitude: 4000);
        var plain = ParamEstimator.Estimate(wav, "a.wav", new ParamEstimateOptions());
        var filtered = ParamEstimator.Estimate(wav, "a.wav", new ParamEstimateOptions
        {
            HighPassPatterns = ["a"],
            HighPassCoefficients = [1.0, -1.0],
        });

        Assert.InRange(plain.P, 0.05, 0.2);
        Assert.True(filtered.P > plain.P + 0.1,
            $"滤波后 P 应明显后移：plain={plain.P}, filtered={filtered.P}");
        Assert.InRange(filtered.P, 0.2, 0.45);
    }
}
