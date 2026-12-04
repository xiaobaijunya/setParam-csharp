using SetParam.Core.Dsp;
using SetParam.Core.Oto;
using Xunit;

namespace SetParam.Core.Tests;

public sealed class OverlapPatternMatcherTests
{
    private const string Sample =
        "がい ぎ ぐ\r\n" +
        "ga   gi gu\n" +
        "\n" +
        "ら り る れ ろ\nra ri ru re ro\n";

    [Fact]
    public void ParseTokens_SplitsOnAnyWhitespace_AndDropsEmpty()
    {
        var tokens = OverlapPatternMatcher.ParseTokens(Sample);

        Assert.Equal(
            new[] { "がい", "ぎ", "ぐ", "ga", "gi", "gu", "ら", "り", "る", "れ", "ろ", "ra", "ri", "ru", "re", "ro" },
            tokens);
    }

    [Theory]
    [InlineData("kakiku", true)]
    [InlineData("ka", true)]
    [InlineData("shiw", true)]
    [InlineData("a", false)]
    [InlineData("Ka", false)]     // 旧版 string first 区分大小写
    [InlineData("", false)]
    public void IsTarget_UsesOrdinalPrefixMatch(string fileName, bool expected)
    {
        Assert.Equal(expected, OverlapPatternMatcher.IsTarget(fileName, ["ka", "shi"]));
    }

    [Fact]
    public void IsTarget_EmptyPatternList_IsAlwaysFalse()
    {
        Assert.False(OverlapPatternMatcher.IsTarget("kakiku", []));
        Assert.False(OverlapPatternMatcher.IsTarget("kakiku", null));
        Assert.False(OverlapPatternMatcher.IsTarget(null, ["ka"]));
    }

    [Fact]
    public void TryMatchPrefix_ReturnsFirstHit()
    {
        Assert.True(OverlapPatternMatcher.TryMatchPrefix("shiw", ["ka", "shi", "sh"], out var matched));
        Assert.Equal("shi", matched);

        Assert.False(OverlapPatternMatcher.TryMatchPrefix("a", ["ka"], out matched));
        Assert.Equal(string.Empty, matched);
    }

    [Fact]
    public void ParseTable_MapsPrefixToItself()
    {
        var table = OverlapPatternMatcher.ParseTable("が な\nna\n");

        Assert.Equal(3, table.Count);
        Assert.Equal("が", table["が"]);
        Assert.Equal("na", table["na"]);
    }

    [Fact]
    public void ComputeOverlap_AppliesRatioOnlyWhenPrefixMatches()
    {
        // 旧版：O = S + (P - S) * ovl，只在前缀命中 estimate-ovlPattern.txt 时应用。
        Assert.Equal(0.18, OverlapPatternMatcher.ComputeOverlap(0.1, 0.3, "kakiku", ["ka"], 0.4), 10);
        Assert.Equal(0.1, OverlapPatternMatcher.ComputeOverlap(0.1, 0.3, "a", ["ka"], 0.4), 10);
        Assert.Equal(0.1, OverlapPatternMatcher.ComputeOverlap(0.1, 0.1, "ka", ["ka"], 0.4), 10);
    }

    [Fact]
    public void Load_ReadsShiftJisPatternFile()
    {
        var dir = Path.Combine(Path.GetTempPath(), "setparam-ovl-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "estimate-ovlPattern.txt");
        try
        {
            // 参考文件 estimate-ovlPattern.txt 是 CP932（Shift-JIS）。
            File.WriteAllBytes(path, OtoEncodings.ShiftJis.GetBytes("が な ば\n ga na ba\n"));

            var tokens = OverlapPatternMatcher.Load(path);
            Assert.Equal(new[] { "が", "な", "ば", "ga", "na", "ba" }, tokens);
            Assert.True(OverlapPatternMatcher.IsTarget("が.wav", tokens));
            Assert.False(OverlapPatternMatcher.IsTarget("あ.wav", tokens));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
