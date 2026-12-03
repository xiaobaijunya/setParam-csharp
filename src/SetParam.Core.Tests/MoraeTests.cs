using SetParam.Core.Oto;
using Xunit;

namespace SetParam.Core.Tests;

public sealed class MoraeTests
{
    [Fact]
    public void Parse_KanaWithUnderscoreIgnored()
    {
        Assert.Equal(["か", "き", "く"], Morae.Parse("か_き_く"));
    }

    [Fact]
    public void Parse_SmallKanaStaysWithPreviousMora()
    {
        Assert.Equal(["きゃ", "きゅ"], Morae.Parse("きゃ_きゅ"));
    }

    [Fact]
    public void Parse_RomanSplitsAtVowels()
    {
        Assert.Equal(["ka", "ki", "ku"], Morae.Parse("kakiku"));
    }

    [Fact]
    public void Parse_Mode2KeepsUnderscoreAsDelimiter()
    {
        Assert.Equal(["", "a", "b"], Morae.Parse("_a_b", 2));
    }

    [Theory]
    [InlineData("きゃ", "a")]
    [InlineData("し", "i")]
    [InlineData("ん", "n")]
    [InlineData("_", "-")]
    public void Vowel_MapsLastCharacter(string mora, string expected)
    {
        Assert.Equal(expected, Morae.Vowel(mora));
    }

    [Fact]
    public void RenAlias_UsesPreviousVowel()
    {
        Assert.Equal("a い", Morae.RenAlias(["あ", "い"], 1));
        Assert.Equal("- あ", Morae.RenAlias(["あ"], 0));
    }
}
