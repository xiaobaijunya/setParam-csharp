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

    // ---- EncodeWrite 完整矩阵：正/负记法 × S 在 E 左/右 × 整数毫秒 on/off × E=0 边界 ----

    [Theory]
    [InlineData(0.400, 0.550)]   // S 在绝对右边界左侧
    [InlineData(0.577, 0.550)]   // S 已被拖到右边界右侧
    public void EncodeWrite_PositiveNotation_IsDistanceFromFileEnd(double s, double e)
    {
        // 正记法与 S 无关，只由绝对右边界决定：1500ms - 550ms = 950ms。
        var encoded = RightBlankNotation.EncodeWrite(s, e, 1.5, positiveNotation: true, integerMilliseconds: false);
        Assert.Equal(950, encoded, 9);
        Assert.Equal(0.550, RightBlankNotation.DecodeWrite(encoded, s, 1.5, positiveNotation: true), 9);
    }

    [Fact]
    public void EncodeWrite_NegativeNotation_KeepsRelativeLength()
    {
        // `a,400,...,-150,...` 拖动 S 到 0.577 后，若右边界跟着 S 平移（0.727），
        // 写回依然是 -150：用户实测的“右空白被毁”不会发生。
        var encoded = RightBlankNotation.EncodeWrite(0.577, 0.727, 1.5, positiveNotation: false, integerMilliseconds: false);
        Assert.Equal(-150, encoded, 9);
        Assert.Equal(0.727, RightBlankNotation.DecodeWrite(encoded, 0.577, 1.5, positiveNotation: false), 9);
    }

    [Fact]
    public void EncodeWrite_NegativeNotation_ClampsPositiveResultToZero()
    {
        // 兜底：若调用方没有让 E 跟随 S（旧行为），S=0.577 > Eabs=0.550 时差值 +27ms。
        // 旧实现直接写入 +27 -> 下一次读回按正记法解释 -> 右边界跳到文件末尾。
        // EncodeWrite 必须把它夹成 0（右边界贴住 S），绝不写正数。
        var oldLogic = (0.577 - 0.550) * 1000;
        Assert.True(oldLogic > 0, "旧逻辑在这里会产生正数 E，本用例就是证明它必须被修复。");
        Assert.True(RightBlankNotation.ShouldWritePositive(true, oldLogic, fallbackPositive: false));

        var encoded = RightBlankNotation.EncodeWrite(0.577, 0.550, 1.5, positiveNotation: false, integerMilliseconds: false);
        Assert.Equal(0, encoded, 9);
        Assert.Equal(0.577, RightBlankNotation.DecodeWrite(encoded, 0.577, 1.5, positiveNotation: false), 9);
    }

    [Fact]
    public void EncodeWrite_NegativeNotation_ZeroRightBlank()
    {
        // E=0 边界：S 与右边界重合，编码为 0。
        Assert.Equal(0, RightBlankNotation.EncodeWrite(0.4, 0.4, 1.5, false, false), 9);
        // 右边界在 S 左边（损坏输入）仍然夹成 0，不会翻成正记法。
        var encoded = RightBlankNotation.EncodeWrite(0.4, 0.0, 1.5, positiveNotation: false, integerMilliseconds: false);
        Assert.Equal(0, encoded, 9);
    }

    [Theory]
    [InlineData(1.5004, 0.5504, 950)]     // 1500 - 550
    [InlineData(1.4996, 0.5496, 950)]     // 1500 - 550（四舍五入 AwayFromZero）
    public void EncodeWrite_PositiveNotation_IntegerMilliseconds(double wav, double e, double expected)
    {
        Assert.Equal(expected, RightBlankNotation.EncodeWrite(0.4, e, wav, true, true), 9);
    }

    [Fact]
    public void EncodeWrite_NegativeNotation_IntegerMilliseconds_RoundsBothSides()
    {
        // 400.4 -> 400，550.5 -> 551（AwayFromZero），所以是 -151 而不是 -150。
        var encoded = RightBlankNotation.EncodeWrite(0.4004, 0.5505, 1.5, positiveNotation: false, integerMilliseconds: true);
        Assert.Equal(-151, encoded, 9);

        var nonInteger = RightBlankNotation.EncodeWrite(0.4004, 0.5505, 1.5, positiveNotation: false, integerMilliseconds: false);
        Assert.Equal(-150.1, nonInteger, 9);
        Assert.False(RightBlankNotation.ShouldWritePositive(true, nonInteger, fallbackPositive: true));
    }

    [Fact]
    public void EncodeWrite_IntegerMilliseconds_UsesWavRoundedLength()
    {
        // 文件长 1.5004s：整数毫秒模式下按 1500ms 算，而不是 1500.4。
        Assert.Equal(950, RightBlankNotation.EncodeWrite(0.4, 0.55, 1.5004, true, true), 9);
        Assert.Equal(950.4, RightBlankNotation.EncodeWrite(0.4, 0.55, 1.5004, true, false), 9);
    }

    [Fact]
    public void EncodeWrite_IntegerMilliseconds_ClampUsesRoundedValues()
    {
        // 整数毫秒下 S=0.5766 -> 577，Eabs=0.5504 -> 550，差值 27 -> 夹成 0。
        Assert.Equal(0, RightBlankNotation.EncodeWrite(0.5766, 0.5504, 1.5, false, true), 9);
    }
}
