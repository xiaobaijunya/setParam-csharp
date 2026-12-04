using SetParam.Core.Oto;

namespace SetParam.Core.Tests;

/// <summary>
/// BUG-41 回归：拖动/点击后负记法的右空白被翻成正数。
/// 写回 E 时应跟随条目当前记法，而不是只看全局开关。
/// </summary>
public class RightBlankNotationTests
{
    [Theory]
    [InlineData(-150, true, false)]   // 负值 -> 负记法
    [InlineData(150, false, true)]    // 正值 -> 正记法
    public void ShouldWritePositive_FollowsExistingValue(double current, bool fallback, bool expected)
        => Assert.Equal(expected, RightBlankNotation.ShouldWritePositive(true, current, fallback));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ShouldWritePositive_FallsBackWhenValueIsEmptyOrZero(bool fallback)
    {
        Assert.Equal(fallback, RightBlankNotation.ShouldWritePositive(false, -150, fallback));
        Assert.Equal(fallback, RightBlankNotation.ShouldWritePositive(true, 0, fallback));
    }

    [Fact]
    public void Detect_AllNegative_ReturnsNegative()
    {
        Assert.False(RightBlankNotation.Detect([-150, -200, 0]));
    }

    [Fact]
    public void Detect_AllPositiveOrZero_ReturnsPositive()
    {
        Assert.True(RightBlankNotation.Detect([150, 0, 320]));
    }

    [Fact]
    public void Detect_MixedSigns_ReturnsNull()
    {
        Assert.Null(RightBlankNotation.Detect([-150, 200]));
    }

    [Fact]
    public void Detect_AllZeroOrEmpty_ReturnsNull()
    {
        Assert.Null(RightBlankNotation.Detect([0, 0]));
        Assert.Null(RightBlankNotation.Detect([]));
    }
}
