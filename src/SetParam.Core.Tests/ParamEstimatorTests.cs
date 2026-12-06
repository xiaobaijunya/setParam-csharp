using SetParam.Core.Audio;
using SetParam.Core.Dsp;
using SetParam.Core.Oto;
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

    private static WavData BuildSineWithSilence(int rate = 16000)
    {
        // 0..0.2s 静音 + 0.2..0.8s 440Hz 正弦（幅度 8000）。
        var total = (int)(rate * 0.8);
        var samples = new float[total];
        var start = (int)(rate * 0.2);
        for (var i = start; i < total; i++)
        {
            samples[i] = (float)(8000 * Math.Sin(2 * Math.PI * 440 * (i - start) / rate));
        }

        return new WavData(rate, 1, total, samples, WavEncoding.Lin16);
    }

    [Fact]
    public void PreEstimate_WritesThresholdsAndWindowFromStatistics()
    {
        // 旧版 preEstimateParam（proc-setParam.tcl:5561-5636）：
        // window=cut3(2.5/f0cnt)；uttHigh=(pwCnt+pwLeft)/2；uttKeep=(max-min)*4；
        // uttLow=0.9*pwLeft+0.1*uttHigh；vLow=pwCnt*4/5。
        var wav = BuildSineWithSilence();
        var result = ParamEstimator.PreEstimateDetailed(wav);

        Assert.InRange(result.CentralF0Hz, 430, 450);
        Assert.Equal(OtoMath.Cut3(2.5 / result.CentralF0Hz), result.Options.WindowSeconds, 10);

        if (result.CenterPowerDb > result.LeftPowerDb)
        {
            Assert.Equal(
                OtoMath.Cut3((result.CenterPowerDb + result.LeftPowerDb) / 2.0),
                result.Options.UttHighDb,
                10);
        }

        if (result.CenterMaxPowerDb > result.CenterMinPowerDb)
        {
            Assert.Equal(
                OtoMath.Cut3((result.CenterMaxPowerDb - result.CenterMinPowerDb) * 4.0),
                result.Options.UttKeepDb,
                10);
        }

        Assert.Equal(
            OtoMath.Cut3((0.9 * result.LeftPowerDb) + (0.1 * result.Options.UttHighDb)),
            result.Options.UttLowDb,
            10);
        Assert.Equal(OtoMath.Cut3(result.CenterPowerDb * 4.0 / 5.0), result.Options.VLowDb, 10);

        // 合理范围：阈值落在左端功率与中央平均功率之间。
        // （数字静音的功率是 -200dB 下限，Tcl 也会把左端平均拉得很低；
        //  这里只验证 Tcl 公式的单调关系，不假设真实录音的绝对 dB 范围。）
        Assert.True(result.LeftPowerDb < result.CenterPowerDb);
        Assert.InRange(result.Options.WindowSeconds, 0.004, 0.007);
        Assert.True(result.Options.UttHighDb > result.LeftPowerDb);
        Assert.True(result.Options.UttHighDb < result.CenterPowerDb);
        Assert.True(result.Options.VLowDb < result.CenterPowerDb);
        Assert.True(result.Options.UttLowDb < result.Options.UttHighDb);
    }

    [Fact]
    public void PreEstimate_Disabled_ReturnsBaseOptionsUnchanged()
    {
        var wav = BuildSineWithSilence();
        var baseOptions = new ParamEstimateOptions
        {
            UttHighDb = 31,
            UttLowDb = 21,
            UttKeepDb = 7,
            VLowDb = 44,
            WindowSeconds = 0.02,
        };

        var result = ParamEstimator.PreEstimate(wav, baseOptions, enabled: false);

        Assert.Same(baseOptions, result);
        Assert.Equal(31, result.UttHighDb);
        Assert.Equal(0.02, result.WindowSeconds, 10);
    }

    [Fact]
    public void Estimate_UseExistingS_AnchorsPToOldS()
    {
        // 旧版 estimate(S)=0 时 paramS(S) 保持 oto 旧值（:6189 跳过 S 搜索），
        // 后续 vot/C/P 都用这个旧 S 作基准（:6271-6272/6292/6301）。
        var wav = BuildSineWithSilence();
        var existing = new EstimatedParams(0.5, wav.DurationSeconds, 0.001, 0, 0);
        var options = new ParamEstimateOptions { UseExistingS = true };

        var fromOldS = ParamEstimator.Estimate(wav, "a.wav", options, existing);
        var recomputed = ParamEstimator.Estimate(wav, "a.wav");

        Assert.Equal(0.5, fromOldS.S, 10);
        Assert.Equal(0.5, fromOldS.P, 6);          // P 从旧 S=0.5s 开始搜索，落在 0.5s
        Assert.True(fromOldS.P - fromOldS.S < 0.05);
        Assert.InRange(recomputed.S, 0.0, 0.2);    // 全量重算时 S 在静音/发声边界
        Assert.InRange(recomputed.P, 0.05, 0.2);   // 该基准下 P 明显更早
    }

    [Fact]
    public void Estimate_AllUseExisting_ReturnsExistingValues()
    {
        var wav = BuildSineWithSilence();
        var existing = new EstimatedParams(0.2, 0.7, 0.05, 0.1, 0.02);
        var options = new ParamEstimateOptions
        {
            UseExistingS = true,
            UseExistingE = true,
            UseExistingC = true,
            UseExistingP = true,
            UseExistingO = true,
        };

        var result = ParamEstimator.Estimate(wav, "a.wav", options, existing);

        Assert.Equal(existing, result);
    }

    [Fact]
    public void Estimate_UseExistingP_AnchorsOverlapToOldP()
    {
        // 旧版 estimate(P)=0 & estimate(O)=1：O 用 oto 里已有的 P（:6354-6357）。
        var wav = BuildSineWithSilence();
        var existing = new EstimatedParams(0.1, 0.8, 0.05, 0.4, 0);
        var options = new ParamEstimateOptions
        {
            UseExistingS = true,
            UseExistingP = true,
            OverlapPatterns = ["a"],
        };

        var result = ParamEstimator.Estimate(wav, "a.wav", options, existing);

        Assert.Equal(0.1, result.S, 10);
        Assert.Equal(0.4, result.P, 10);
        Assert.Equal(0.1 + ((0.4 - 0.1) * 0.4), result.O, 10);
    }
}
