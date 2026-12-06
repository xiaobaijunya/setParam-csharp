using SetParam.Core.Oto;
using Xunit;

namespace SetParam.Core.Tests;

public sealed class AliasToolsTests
{
    [Theory]
    [InlineData("a あ", "a あ", "")]
    [InlineData("か", "か", "")]
    [InlineData("_ka", "", "_ka")]
    [InlineData("a_b", "a", "_b")]
    public void ParseOtomei_SplitsNameAndSuffix(string input, string expectedOtomei, string expectedSuffix)
    {
        var (otomei, suffix) = AliasTools.ParseOtomei(input);
        Assert.Equal(expectedOtomei, otomei);
        Assert.Equal(expectedSuffix, suffix);
    }

    [Fact]
    public void ApplyRule_ReplacesAllPlaceholders()
    {
        var entry = new OtoEntry
        {
            FileName = "_ka.wav",
            Alias = "ka",
        };

        var result = AliasTools.ApplyRule("%m %s %a %f", entry, 0, 0);

        Assert.Contains("ka", result);
        Assert.Contains("_ka", result);
        Assert.DoesNotContain("%", result);
    }

    /// <summary>
    /// 旧版 doTransAlias 只在 transRule 为空时直接返回（proc-setParam.tcl:1983）；
    /// "%a" 仍是有效规则，删前后 N 字后应改变别名（主窗口曾错误地对 "%a" 提前 return）。
    /// </summary>
    [Fact]
    public void ApplyRule_PercentA_AppliesDeletePrefixAndSuffix()
    {
        var entry = new OtoEntry
        {
            FileName = "kappa.wav",
            Alias = "kappa",
        };

        var result = AliasTools.ApplyRule("%a", entry, deletePrefix: 2, deleteSuffix: 1);

        Assert.Equal("pp", result);
    }

    [Theory]
    [InlineData("a", "a", true)]
    [InlineData("a", "aC4", true)]
    [InlineData("a", "a あ", true)]
    [InlineData("a", "あ", false)]
    [InlineData("a", "ab", true)]
    [InlineData("a", "aあ", false)]
    public void MatchesLyric_FollowsUstRules(string lyric, string alias, bool expected)
    {
        Assert.Equal(expected, AliasTools.MatchesLyric(lyric, alias));
    }

    [Fact]
    public void TryResolveSerial_HandlesDuplicates()
    {
        var counts = new Dictionary<string, int>();
        Assert.True(AliasTools.TryResolveSerial("a%r", "a", 0, counts, out var first));
        Assert.Equal("a", first);
        Assert.True(AliasTools.TryResolveSerial("a%r", "a", 0, counts, out var second));
        Assert.Equal("a2", second);
        Assert.True(AliasTools.TryResolveSerial("a%r", "a", 3, counts, out var third));
        Assert.Equal("a3", third);
    }

    [Fact]
    public void TryResolveSerial_RejectsOverLimit()
    {
        var counts = new Dictionary<string, int>();
        AliasTools.TryResolveSerial("a%r", "a", 2, counts, out _);
        AliasTools.TryResolveSerial("a%r", "a", 2, counts, out _);
        Assert.False(AliasTools.TryResolveSerial("a%r", "a", 2, counts, out _));
    }
}
