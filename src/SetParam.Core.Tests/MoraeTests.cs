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

    // ---- 与 Tcl getMorae/isKana/isMora/getVowel 逐字对齐（proc-setParam.tcl:3830-3947）----

    [Theory]
    [InlineData("ゃん", new[] { "ん" })]    // 小字打头时 lreplace 空表 = 丢弃 ゃ（:3850-3855）
    [InlineData("ゔぁ", new string[0])]      // ゔ 不在 isKana 显式表；ぁ 无前接 mora → 全丢
    [InlineData("あ゛", new[] { "あ゛" })]    // ゛ 在 isKana、在 notMora → 并入前 mora
    [InlineData("ヵ", new string[0])]        // ヵ 不在 isKana 显式表
    [InlineData("°", new string[0])]         // ° 在 isKana 但在 notMora → 空表时丢弃
    [InlineData("kan", new[] { "ka", "n" })] // getMoraeRoman 只把 [aiueoN] 当元音
    public void Parse_MatchesTclCharacterTables(string input, string[] expected)
    {
        Assert.Equal(expected, Morae.Parse(input));
    }

    [Fact]
    public void Vowel_LowercaseN_IsIntentionalCorrection()
    {
        // 旧版 vN 只有大写 N（:3901），小写 n 返回空串。
        // 这里保留 C# 的既有行为（把 n 也当拨音），由主智能体在文档中标注为“有意修正”。
        Assert.Equal("n", Morae.Vowel("n"));
        Assert.Equal("n", Morae.Vowel("N"));
        Assert.Equal("n", Morae.Vowel("ん"));
        Assert.Equal("n a", Morae.RenAlias(["ka", "n", "a"], 2));
    }

    [Theory]
    [InlineData('ー', true)]
    [InlineData('・', true)]
    [InlineData('_', true)]
    [InlineData('゛', true)]
    [InlineData('°', true)]
    [InlineData('ゔ', false)]
    [InlineData('ゕ', false)]
    [InlineData('ゖ', false)]
    [InlineData('ゝ', false)]
    [InlineData('ゞ', false)]
    [InlineData('ヵ', false)]
    [InlineData('ヶ', false)]
    public void IsKana_MatchesTclExplicitTable(char c, bool expected)
    {
        Assert.Equal(expected, Morae.IsKana(c));
    }

    [Fact]
    public void IsMora_MatchesTclNotMoraSemanticsForAnyCharacter()
    {
        // 旧版 isMora 对任意字符只查 notMora 表：非假名也不为 0（:3940-3946）。
        Assert.False(Morae.IsMora('っ'));
        Assert.False(Morae.IsMora('゛'));
        Assert.False(Morae.IsMora('°'));
        Assert.True(Morae.IsMora('ー'));
        Assert.True(Morae.IsMora('ゔ'));
        Assert.True(Morae.IsMora('a'));
    }
}
