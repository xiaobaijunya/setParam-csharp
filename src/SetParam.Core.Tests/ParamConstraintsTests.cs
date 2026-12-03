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
        Assert.Equal(0.30, result.E, 10); // E 是距末尾，保持原位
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
        var result = ParamConstraints.Apply(
            Values, ParamKind.S, 0.20,
            new ParamConstraintOptions { SoundLength = 1.0, MoveSMovesOthers = false });

        Assert.Equal(0.20, result.S, 10);
        Assert.Equal(0.12, result.O, 10);
        Assert.Equal(0.15, result.P, 10);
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
        Assert.Equal(0.30, result.E, 10);
    }

    [Fact]
    public void RoundMilliseconds_UsesHalfAwayFromZero()
    {
        Assert.Equal(0.125, ParamConstraints.RoundMilliseconds(0.1245), 10);
        Assert.Equal(-0.125, ParamConstraints.RoundMilliseconds(-0.1245), 10);
    }
}
