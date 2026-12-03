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
}
