using SetParam.Core.Dsp;
using Xunit;

namespace SetParam.Core.Tests;

public sealed class EstimatePowerFiltersTests
{
    [Theory]
    [InlineData("が.wav", PowerFilterKind.HighPass)]   // が行默认 HPF
    [InlineData("な.wav", PowerFilterKind.HighPass)]
    [InlineData("ら.wav", PowerFilterKind.HighPass)]
    [InlineData("g.wav", PowerFilterKind.HighPass)]
    [InlineData("ざ.wav", PowerFilterKind.LowPass)]    // ざ/だ 行默认 LPF
    [InlineData("z.wav", PowerFilterKind.LowPass)]
    [InlineData("d.wav", PowerFilterKind.LowPass)]
    [InlineData("あ.wav", PowerFilterKind.None)]
    [InlineData("k.wav", PowerFilterKind.None)]
    [InlineData("", PowerFilterKind.None)]
    public void Select_UsesLegacyDefaultPatterns(string fileName, PowerFilterKind expected)
    {
        var actual = EstimatePowerFilters.Select(
            fileName,
            EstimatePowerFilters.DefaultLowPassPatterns,
            EstimatePowerFilters.DefaultHighPassPatterns);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Select_LowPassHasPriorityOverHighPass()
    {
        // 旧版先查 lpfPattern，再查 hpfPattern（proc-setParam.tcl:6125）。
        var kind = EstimatePowerFilters.Select("x.wav", ["x"], ["x"]);
        Assert.Equal(PowerFilterKind.LowPass, kind);
    }

    [Fact]
    public void Select_NullOrEmptyPatterns_DisablesFiltering()
    {
        Assert.Equal(PowerFilterKind.None, EstimatePowerFilters.Select("が.wav", null, null));
        Assert.Equal(PowerFilterKind.None, EstimatePowerFilters.Select("が.wav", [], []));
        Assert.Equal(PowerFilterKind.None, EstimatePowerFilters.Select(null, ["が"], ["が"]));
    }

    [Fact]
    public void FirstMora_IsTheFirstCharacterOnly()
        => Assert.Equal("き", EstimatePowerFilters.FirstMora("きゃ.wav"));

    [Fact]
    public void DefaultPatterns_MatchLegacyGlobalVarLists()
    {
        Assert.Contains("が", EstimatePowerFilters.DefaultHighPassPatterns);
        Assert.Contains("ヴ", EstimatePowerFilters.DefaultHighPassPatterns);
        Assert.Contains("r", EstimatePowerFilters.DefaultHighPassPatterns);
        Assert.Contains("ざ", EstimatePowerFilters.DefaultLowPassPatterns);
        Assert.Contains("d", EstimatePowerFilters.DefaultLowPassPatterns);
        Assert.DoesNotContain("あ", EstimatePowerFilters.DefaultHighPassPatterns);
        Assert.DoesNotContain("あ", EstimatePowerFilters.DefaultLowPassPatterns);
    }
}
