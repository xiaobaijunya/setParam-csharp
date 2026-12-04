using SetParam.Core.Audio;
using SetParam.Core.Dsp;
using SetParam.Core.Oto;
using Xunit;

namespace SetParam.Core.Tests;

public sealed class GenParamGeneratorTests
{
    private static OtoEntry Entry(string fileName)
        => new(fileName, string.Empty, OtoValue.Zero, OtoValue.Zero, OtoValue.Zero, OtoValue.Zero, OtoValue.Zero);

    [Fact]
    public void Generate_CreatesOneRowPerMoraAtBeatInterval()
    {
        var source = new List<OtoEntry> { Entry("kakiku.wav") };
        var options = new GenParamOptions
        {
            Bpm = 100,
            Start = 0,
            PreUtterance = 100,
            Consonant = 200,
            RightBlank = 300,
            Overlap = 50,
            Suffix = "C4",
            AutoAdjustRen = false,
        };

        var result = GenParamGenerator.Generate(source, options);

        Assert.Equal(3, result.Count);
        Assert.Equal("- kaC4", result[0].Alias);
        Assert.Equal("a kiC4", result[1].Alias);
        Assert.Equal("i kuC4", result[2].Alias);
        Assert.Equal(0, result[0].S.Value, 3);
        Assert.Equal(600, result[1].S.Value, 3);
        Assert.Equal(1200, result[2].S.Value, 3);
        Assert.Equal(100, result[0].P.Value, 3);
        Assert.Equal(200, result[0].C.Value, 3);
    }

    [Fact]
    public void Generate_HonorsAliasPriorityOrder()
    {
        var source = new List<OtoEntry> { Entry("a.wav"), Entry("ka.wav") };
        var options = new GenParamOptions
        {
            Bpm = 100,
            Start = 0,
            AutoAdjustRen = false,
            FileOrder = ["ka"],
        };

        var result = GenParamGenerator.Generate(source, options);

        Assert.Equal("- ka", result[0].Alias);
        Assert.Equal("- a", result[1].Alias);
    }

    [Fact]
    public void Generate_AddsDuplicateSerialWhenRequested()
    {
        var source = new List<OtoEntry> { Entry("a.wav"), Entry("_a.wav") };
        var options = new GenParamOptions
        {
            Bpm = 100,
            Start = 0,
            Suffix = string.Empty,
            UseAliasMax = true,
            AliasMax = 0,
            AutoAdjustRen = false,
        };

        var result = GenParamGenerator.Generate(source, options);

        Assert.Equal(2, result.Count);
        Assert.Equal("- a", result[0].Alias);
        Assert.Equal("- a2", result[1].Alias);
    }

    [Fact]
    public void ClampStartToZero_MovesRelativeParams_ToKeepAbsolutePositions()
    {
        // 旧版 setSto0（proc-setParam.tcl:3480）：S<0 时 E-=S、C+=S、P+=S、O+=S（下限 0）、S=0。
        var entry = new OtoEntry("a.wav", "a",
            OtoValue.FromValue(-20), OtoValue.FromValue(200), OtoValue.FromValue(-150),
            OtoValue.FromValue(300), OtoValue.FromValue(-5));

        Assert.True(GenParamGenerator.ClampStartToZero(entry));

        Assert.Equal(0, entry.S.Value, 6);
        Assert.Equal(-130, entry.E.Value, 6);   // 绝对右边界 = S - E/1000 保持不变
        Assert.Equal(180, entry.C.Value, 6);
        Assert.Equal(280, entry.P.Value, 6);
        Assert.Equal(0, entry.O.Value, 6);      // O 被夹到 0
    }

    [Fact]
    public void ClampStartToZero_NonNegativeStart_IsNoOp()
    {
        var entry = new OtoEntry("a.wav", "a",
            OtoValue.FromValue(10), OtoValue.FromValue(200), OtoValue.FromValue(-150),
            OtoValue.FromValue(300), OtoValue.FromValue(5));

        Assert.False(GenParamGenerator.ClampStartToZero(entry));
        Assert.Equal(10, entry.S.Value, 6);
        Assert.Equal(-150, entry.E.Value, 6);
    }

    [Fact]
    public void Generate_NegativeStart_ClampsOnlyThatRow_AndKeepsTimeline()
    {
        // 旧版只改 paramU，不把 S 时间轴改成 0：下一 mora 仍按负时间轴 + 一拍推进。
        var source = new List<OtoEntry> { Entry("kakiku.wav") };
        var options = new GenParamOptions
        {
            Bpm = 60,
            Start = -100,
            PreUtterance = 100,
            Consonant = 200,
            RightBlank = -150,
            Overlap = 0,
            AutoAdjustRen = false,
        };

        var result = GenParamGenerator.Generate(source, options);

        Assert.Equal(3, result.Count);
        Assert.Equal(0, result[0].S.Value, 6);
        Assert.Equal(-50, result[0].E.Value, 6);   // E - S = -150 - (-100)
        Assert.Equal(100, result[0].C.Value, 6);   // C + S
        Assert.Equal(0, result[0].P.Value, 6);     // P + S
        Assert.Equal(0, result[0].O.Value, 6);
        Assert.Equal(900, result[1].S.Value, 6);   // 时间轴未归零：-100 + 1000
    }

    [Fact]
    public void Generate_CanDisableSetSto0()
    {
        var source = new List<OtoEntry> { Entry("ka.wav") };
        var options = new GenParamOptions
        {
            Bpm = 60,
            Start = -100,
            AutoAdjustRen = false,
            ClampStartToZero = false,
        };

        var result = GenParamGenerator.Generate(source, options);

        Assert.Equal(-100, result[0].S.Value, 6);
    }

    [Fact]
    public void FindPowerDip_PicksFirstCrossing()
        => Assert.Equal(5, GenParamGenerator.FindPowerDip([90, 90, 80, 60, 70, 85, 90], 75));

    [Fact]
    public void FindPowerDip_PicksDeepestCrossing()
        // 两处穿越时取“穿越前凹陷更深”的那处（第二处 40 < 第一处 60）。
        => Assert.Equal(5, GenParamGenerator.FindPowerDip([90, 60, 90, 90, 40, 90], 75));

    [Fact]
    public void FindPowerDip_NoCrossing_ReturnsMinusOne()
        => Assert.Equal(-1, GenParamGenerator.FindPowerDip([10, 20, 30], 75));

    [Fact]
    public void AutoAdjustRen_UsesPowerDipAfterVoicedOnset()
    {
        // 结构：静音 → 有声段(0.1) → 功率凹陷(0.2~0.3) → 更响的有声段。
        // 只用 F0 的有声起点会返回 0.1（差 -200ms）；补上旧版第二段后应落在 0.3 附近。
        const int rate = 16000;
        var total = rate;
        var samples = new float[total];
        void Tone(double from, double to, double hz)
        {
            var start = (int)(from * rate);
            var end = (int)(to * rate);
            for (var i = start; i < end; i++)
            {
                samples[i] = (float)(8000 * Math.Sin(2 * Math.PI * hz * (i - start) / rate));
            }
        }

        Tone(0.1, 0.2, 200);
        Tone(0.2, 0.3, 200);
        for (var i = (int)(0.2 * rate); i < (int)(0.3 * rate); i++)
        {
            samples[i] *= 0.005f; // 凹陷：约 -46dB
        }

        Tone(0.3, 0.6, 200);
        for (var i = (int)(0.3 * rate); i < (int)(0.6 * rate); i++)
        {
            samples[i] *= 1.5f;
        }

        var wav = new WavData(rate, 1, total, samples, WavEncoding.Lin16);

        var delta = GenParamGenerator.AutoAdjustRen(wav, 0.3, 0.25);

        Assert.InRange(delta, -0.05, 0.05); // 旧逻辑（只取 F0 起点）会给出约 -0.2
    }
}
