using SetParam.Core.Oto;

namespace SetParam.Core.Tests;

public class ParamConstraintsTests
{
    private static readonly ParamValues Values = new(S: 0.10, O: 0.12, P: 0.15, C: 0.20, E: 0.30);

    [Fact]
    public void MoveS_FollowsWithOtherOffsets()
    {
        var result = ParamConstraints.Apply(
            Values, ParamKind.S, 0.25,
            new ParamConstraintOptions { SoundLength = 1.0, PushOthers = true, MoveSMovesOthers = true });

        Assert.Equal(0.25, result.S, 10);
        Assert.Equal(0.27, result.O, 10);
        Assert.Equal(0.30, result.P, 10);
        Assert.Equal(0.35, result.C, 10);
        Assert.Equal(0.45, result.E, 10); // SetS=0 整体平移：E 也一起平移
    }

    [Fact]
    public void MoveS_StopsBeforeFileEnd()
    {
        var result = ParamConstraints.Apply(
            Values, ParamKind.S, 0.95,
            new ParamConstraintOptions { SoundLength = 1.0, PushOthers = false, MoveSMovesOthers = true });

        Assert.Equal(0.80, result.S, 10); // E-S=0.20，S 最大到 0.80
    }

    [Fact]
    public void MoveS_WholeRow_KeepsOffsets()
    {
        var rows = new ParamValues(S: 0.10, O: 0.20, P: 0.20, C: 0.20, E: 0.30);
        var result = ParamConstraints.Apply(
            rows, ParamKind.S, 0.20,
            new ParamConstraintOptions { SoundLength = 1.0, PushOthers = false, MoveSMovesOthers = false });

        Assert.Equal(0.20, result.S, 10);
        Assert.Equal(0.20, result.O, 10);
        Assert.Equal(0.20, result.P, 10);
        Assert.Equal(0.20, result.C, 10);
        Assert.Equal(0.30, result.E, 10); // 正 E 是距末尾，不跟 S 走
    }

    [Fact]
    public void MoveE_PushOthers_MovesThemLeft()
    {
        var result = ParamConstraints.Apply(
            Values, ParamKind.E, 0.18,
            new ParamConstraintOptions { SoundLength = 1.0, PushOthers = true });

        Assert.Equal(0.18, result.E, 10);
        Assert.Equal(0.18, result.C, 10);
        Assert.Equal(0.15, result.P, 10);
        Assert.Equal(0.10, result.S, 10); // S 本来就在 E 左边，不动
    }

    [Fact]
    public void MoveE_ClampOthers_StopsAtLargestParam()
    {
        var result = ParamConstraints.Apply(
            Values, ParamKind.E, 0.05,
            new ParamConstraintOptions { SoundLength = 1.0, PushOthers = false });

        Assert.Equal(0.20, result.E, 10); // 被 C=0.20 挡住
    }

    [Fact]
    public void MoveO_ClampsToS_WhenNegativeODisallowed()
    {
        var result = ParamConstraints.Apply(
            Values, ParamKind.O, 0.01,
            new ParamConstraintOptions { SoundLength = 1.0, AllowNegativeO = false });

        Assert.Equal(0.10, result.O, 10);
    }

    [Fact]
    public void MoveO_AllowsNegative_WhenConfigured()
    {
        var result = ParamConstraints.Apply(
            Values, ParamKind.O, 0.01,
            new ParamConstraintOptions { SoundLength = 1.0, AllowNegativeO = true });

        Assert.Equal(0.01, result.O, 10);
    }

    [Fact]
    public void MoveP_ClampsBetweenSAndC()
    {
        var below = ParamConstraints.Apply(Values, ParamKind.P, 0.01,
            new ParamConstraintOptions { SoundLength = 1.0 });
        Assert.Equal(0.10, below.P, 10);

        var above = ParamConstraints.Apply(Values, ParamKind.P, 0.90,
            new ParamConstraintOptions { SoundLength = 1.0 });
        Assert.Equal(0.20, above.P, 10);
    }

    [Fact]
    public void MoveC_ClampsToSAndE()
    {
        var left = ParamConstraints.Apply(Values, ParamKind.C, 0.01,
            new ParamConstraintOptions { SoundLength = 1.0 });
        Assert.Equal(0.15, left.C, 10); // 被 P=0.15 挡住

        var right = ParamConstraints.Apply(Values, ParamKind.C, 0.90,
            new ParamConstraintOptions { SoundLength = 1.0 });
        Assert.Equal(0.30, right.C, 10); // 被 E 挡住
    }

    [Fact]
    public void IntegerMilliseconds_RoundsAfterConstraints()
    {
        var result = ParamConstraints.Apply(
            Values, ParamKind.S, 0.1236,
            new ParamConstraintOptions
            {
                SoundLength = 1.0,
                PushOthers = true,
                MoveSMovesOthers = true,
                IntegerMilliseconds = true,
            });

        Assert.Equal(0.124, result.S, 10);
        Assert.Equal(0.144, result.O, 10);
        Assert.Equal(0.174, result.P, 10);
        Assert.Equal(0.224, result.C, 10);
        Assert.Equal(0.324, result.E, 10);
    }

    [Fact]
    public void MoveS_NegativeE_KeepsAbsoluteE_ButChangesStoredValue()
    {
        // 用户报告 1：右线为负数时移动左线，右线的数值没有改变。
        // 负 E 只是“相对 S 的写法”，绝对右边界必须留在原地；写回 oto 时 E = S - Eabs 会变。
        var values = Values with { E = 0.30, EIsRelativeToS = true };
        var result = ParamConstraints.Apply(
            values, ParamKind.S, 0.20,
            new ParamConstraintOptions { SoundLength = 1.0, PushOthers = true, MoveSMovesOthers = false });

        Assert.Equal(0.30, result.E, 10);
        Assert.True(result.EIsRelativeToS);
        Assert.Equal(-200, (values.S - values.E) * 1000, 10); // 原数值：E = S - Eabs
        Assert.Equal(-100, (result.S - result.E) * 1000, 10); // 新数值应随 S 改变
    }

    [Fact]
    public void MoveS_PositiveE_KeepsStoredValue()
    {
        // 正 E 是距末尾的长度，S 移动时绝对右边界和写回数值都不变。
        var result = ParamConstraints.Apply(
            Values, ParamKind.S, 0.20,
            new ParamConstraintOptions { SoundLength = 1.0, PushOthers = true, MoveSMovesOthers = false });

        Assert.Equal(0.30, result.E, 10);
        Assert.False(result.EIsRelativeToS);
        Assert.Equal(700, (1.0 - result.E) * 1000, 10); // (len - E) 不变
    }

    [Fact]
    public void MoveS_PushOthers_PushesE_WhenSPassesIt()
    {
        // blankBroom=true：S 向右越过 E 时，把 E 推到 S（而不是被截断或 E 不动）。
        var row = new ParamValues(S: 0.10, O: 0.10, P: 0.10, C: 0.10, E: 0.30, EIsRelativeToS: true);
        var result = ParamConstraints.Apply(
            row, ParamKind.S, 0.50,
            new ParamConstraintOptions { SoundLength = 1.0, PushOthers = true, MoveSMovesOthers = false });

        Assert.Equal(0.50, result.S, 10);
        Assert.Equal(0.50, result.E, 10);
    }

    [Fact]
    public void MoveS_WithoutBlankBroom_StopsAtE()
    {
        // blankBroom=false：S 被右侧最近的参数（此处为 E）挡住。
        var row = new ParamValues(S: 0.10, O: 0.05, P: 0.05, C: 0.05, E: 0.30, EIsRelativeToS: true);
        var result = ParamConstraints.Apply(
            row, ParamKind.S, 0.50,
            new ParamConstraintOptions { SoundLength = 1.0, PushOthers = false, MoveSMovesOthers = false });

        Assert.Equal(0.30, result.S, 10);
        Assert.Equal(0.30, result.E, 10);
    }

    [Fact]
    public void MoveS_WithoutBlankBroom_StopsAtNearestParam()
    {
        // 右侧最近的参数是 O=0.12，S 不能越过它。
        var result = ParamConstraints.Apply(
            Values, ParamKind.S, 0.50,
            new ParamConstraintOptions { SoundLength = 1.0, PushOthers = false, MoveSMovesOthers = false });

        Assert.Equal(0.12, result.S, 10);
        Assert.Equal(0.30, result.E, 10);
    }

    [Fact]
    public void RoundMilliseconds_UsesHalfAwayFromZero()
    {
        Assert.Equal(0.125, ParamConstraints.RoundMilliseconds(0.1245), 10);
        Assert.Equal(-0.125, ParamConstraints.RoundMilliseconds(-0.1245), 10);
    }
}
