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

    [Theory]
    [InlineData("na", new[] { "na" })]
    [InlineData("n", new[] { "n" })]
    [InlineData("ka", new[] { "ka" })]
    [InlineData("kya", new[] { "kya" })]
    public void Parse_RomanOnlyUppercaseNEndsMora(string input, string[] expected)
    {
        // 旧版 getMoraeRoman 只把 [aiueoN] 当元音；小写 n 是普通辅音（"na" 不能拆成 n/a）。
        Assert.Equal(expected, Morae.Parse(input));
    }

    [Fact]
    public void Parse_Mode1KeepsUnderscoreAsMora()
    {
        // 旧版 underScoreMode=1 不删除也不分割，'_' 在 isKana 列表里、且不在 notMora 里，
        // 因此会成为独立的一 mora（休止）。
        Assert.Equal(["あ", "_", "い"], Morae.Parse("あ_い", 1));
    }

    [Fact]
    public void Parse_LongVowelMarkIsOwnMora()
    {
        // 旧版 notMora 不含 'ー'，所以长音符不是小字，不并入前一个 mora。
        Assert.Equal(["あ", "ー"], Morae.Parse("あー"));
        Assert.True(Morae.IsMora('ー'));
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
