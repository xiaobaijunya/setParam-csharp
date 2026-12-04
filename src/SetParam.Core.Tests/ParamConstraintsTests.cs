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
    public void MoveS_NegativeNotation_KeepsAbsoluteEdge_ValueShrinks()
    {
        // 记法只影响"写回时用哪个符号"，约束本身看绝对右边界：
        // 拖 S 时右边界不动，所以负记法的数值会变小（-200ms -> -100ms）。
        var values = Values with { E = 0.30, EIsRelativeToS = true };
        var result = ParamConstraints.Apply(
            values, ParamKind.S, 0.20,
            new ParamConstraintOptions { SoundLength = 1.0, PushOthers = true, MoveSMovesOthers = false });

        Assert.Equal(0.30, result.E, 10);
        Assert.True(result.EIsRelativeToS);
        Assert.Equal(-200, (values.S - values.E) * 1000, 10);
        Assert.Equal(-100, (result.S - result.E) * 1000, 10);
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
    public void MoveS_PositiveNotation_PushesE_WhenSPassesIt()
    {
        // blankBroom=true 且正记法（E=距末尾）时：S 向右越过 E 时，把 E 推到 S。
        var row = new ParamValues(S: 0.10, O: 0.10, P: 0.10, C: 0.10, E: 0.30, EIsRelativeToS: false);
        var result = ParamConstraints.Apply(
            row, ParamKind.S, 0.50,
            new ParamConstraintOptions { SoundLength = 1.0, PushOthers = true, MoveSMovesOthers = false });

        Assert.Equal(0.50, result.S, 10);
        Assert.Equal(0.50, result.E, 10);
        Assert.False(result.EIsRelativeToS);
    }

    [Fact]
    public void MoveS_WithoutBlankBroom_IsBlockedByAnyParamNotToItsRight()
    {
        // 旧版 blankBroom=false 分支直接对 C/E/P/O 逐个取 min，不按旧 S 过滤；
        // 因此原本在旧 S 左侧的参数也会挡住 S（旧断言 0.30 固化了“忽略左侧参数”的错误过滤）。
        var row = new ParamValues(S: 0.10, O: 0.05, P: 0.05, C: 0.05, E: 0.30, EIsRelativeToS: false);
        var result = ParamConstraints.Apply(
            row, ParamKind.S, 0.50,
            new ParamConstraintOptions { SoundLength = 1.0, PushOthers = false, MoveSMovesOthers = false });

        Assert.Equal(0.05, result.S, 10);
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
    public void MoveP_WithMovePMovesOthers_KeepsRelativePositions()
    {
        // 旧版 setP=0：整块平移（含右边界 E），相对位置关系不变。
        var result = ParamConstraints.Apply(
            Values, ParamKind.P, 0.20,
            new ParamConstraintOptions { SoundLength = 1.0, MovePMovesOthers = true });

        Assert.Equal(0.15, result.S, 10);
        Assert.Equal(0.17, result.O, 10);
        Assert.Equal(0.20, result.P, 10);
        Assert.Equal(0.25, result.C, 10);
        Assert.Equal(0.35, result.E, 10);   // E 跟着整块走（用户实测要求）
    }

    [Fact]
    public void MoveP_WithMovePMovesOthers_ClampsWholeBlockAtFileStart()
    {
        // P 往左拖过头时 S 不能为负，整块（含 E）按实际增量一起被夹住。
        var result = ParamConstraints.Apply(
            Values, ParamKind.P, 0.0,
            new ParamConstraintOptions { SoundLength = 1.0, MovePMovesOthers = true });

        Assert.Equal(0.0, result.S, 10);
        Assert.Equal(0.02, result.O, 10);
        Assert.Equal(0.05, result.P, 10);
        Assert.Equal(0.10, result.C, 10);
        Assert.Equal(0.20, result.E, 10);
    }

    [Fact]
    public void LinkAll_QuantizesToIntegerMilliseconds()
    {
        var result = ParamConstraints.Apply(
            Values, ParamKind.S, 0.1236,
            new ParamConstraintOptions
            {
                SoundLength = 1.0,
                LinkAllParams = true,
                IntegerMilliseconds = true,
            });

        Assert.Equal(0.124, result.S, 10);
        Assert.Equal(0.144, result.O, 10);
        Assert.Equal(0.174, result.P, 10);
        Assert.Equal(0.224, result.C, 10);
        Assert.Equal(0.324, result.E, 10);
    }

    [Fact]
    public void LinkAll_NeverDragsSBelowZero()
    {
        // 拖 E 到 0 时，旧实现会把整块左移并把 S 拖成负数；S/P/C/E 下界必须是 0。
        var result = ParamConstraints.Apply(
            Values, ParamKind.E, 0.0,
            new ParamConstraintOptions
            {
                SoundLength = 1.0,
                LinkAllParams = true,
                AllowNegativeO = true,
            });

        Assert.Equal(0.0, result.S, 10);
        Assert.Equal(0.2, result.E, 10);
        Assert.True(result.P >= 0 && result.C >= 0);
    }

    [Fact]
    public void MoveO_AllowsNegativeValueWithMinusO()
    {
        var result = ParamConstraints.Apply(
            Values, ParamKind.O, -0.05,
            new ParamConstraintOptions { SoundLength = 1.0, AllowNegativeO = true });

        Assert.Equal(-0.05, result.O, 10);
    }

    [Fact]
    public void MoveS_PushOthers_PushesParamsThatAreLeftOfOldS()
    {
        // 旧版 push 分支只比较“S 是否越过参数值”，不要求参数原本在旧 S 右边。
        var row = new ParamValues(S: 0.30, O: 0.28, P: 0.20, C: 0.25, E: 0.40);
        var result = ParamConstraints.Apply(
            row, ParamKind.S, 0.35,
            new ParamConstraintOptions { SoundLength = 1.0, PushOthers = true, MoveSMovesOthers = false });

        Assert.Equal(0.35, result.S, 10);
        Assert.Equal(0.35, result.O, 10);
        Assert.Equal(0.35, result.P, 10);
        Assert.Equal(0.35, result.C, 10);
        Assert.Equal(0.40, result.E, 10); // 本来就在 S 右边，未被越过
    }

    [Fact]
    public void RoundMilliseconds_UsesHalfAwayFromZero()
    {
        Assert.Equal(0.125, ParamConstraints.RoundMilliseconds(0.1245), 10);
        Assert.Equal(-0.125, ParamConstraints.RoundMilliseconds(-0.1245), 10);
    }

    // ---- 负记法（EIsRelativeToS = true）拖动 S：右边界跟 S 平移，相对长度不变 ----

    [Fact]
    public void MoveS_NegativeNotation_SPassesE_PushesEToS()
    {
        // S 越过右边界时（blankBroom=true）把右边界推到 S，写回 E=0，不会翻成正记法。
        var row = new ParamValues(S: 0.400, O: 0.400, P: 0.400, C: 0.400, E: 0.550, EIsRelativeToS: true);
        var result = ParamConstraints.Apply(
            row, ParamKind.S, 0.577,
            new ParamConstraintOptions { SoundLength = 1.5, PushOthers = true, MoveSMovesOthers = false });

        Assert.Equal(0.577, result.S, 10);
        Assert.Equal(0.577, result.E, 10);
        Assert.Equal(0, (result.S - result.E) * 1000, 10);
        Assert.True(result.EIsRelativeToS);
    }

    [Fact]
    public void MoveS_NegativeNotation_WithoutBlankBroom_IsBlockedByE()
    {
        // blankBroom=false：S 被右边界挡住（两种记法一致）。
        var row = new ParamValues(S: 0.400, O: 0.600, P: 0.600, C: 0.600, E: 0.550, EIsRelativeToS: true);
        var result = ParamConstraints.Apply(
            row, ParamKind.S, 0.577,
            new ParamConstraintOptions { SoundLength = 1.5, PushOthers = false, MoveSMovesOthers = false });

        Assert.Equal(0.550, result.S, 10);
        Assert.Equal(0.550, result.E, 10);
        Assert.Equal(0, (result.S - result.E) * 1000, 10);
    }

    [Fact]
    public void MoveS_NegativeNotation_IntegerMilliseconds_RoundsPushedEdge()
    {
        var row = new ParamValues(S: 0.400, O: 0.400, P: 0.400, C: 0.400, E: 0.550, EIsRelativeToS: true);
        var result = ParamConstraints.Apply(
            row, ParamKind.S, 0.5776,
            new ParamConstraintOptions
            {
                SoundLength = 1.5,
                PushOthers = true,
                MoveSMovesOthers = false,
                IntegerMilliseconds = true,
            });

        Assert.Equal(0.578, result.S, 10);
        Assert.Equal(0.578, result.E, 10);
        Assert.Equal(0, (result.S - result.E) * 1000, 10);
    }

    [Fact]
    public void MoveS_NegativeNotation_RepairsCorruptE_ThatIsLeftOfS()
    {
        // 损坏数据（E 在 S 左边）也不能让 eAbs < S：移动后至少夹到 S，写回 E=0 而不是正数。
        var row = new ParamValues(S: 0.400, O: 0.300, P: 0.300, C: 0.300, E: 0.300, EIsRelativeToS: true);
        var result = ParamConstraints.Apply(
            row, ParamKind.S, 0.450,
            new ParamConstraintOptions { SoundLength = 1.5, PushOthers = true, MoveSMovesOthers = false });

        Assert.Equal(0.450, result.S, 10);
        Assert.Equal(0.450, result.E, 10);
        Assert.Equal(0, (result.S - result.E) * 1000, 10);
    }

    [Fact]
    public void MoveE_NegativeNotation_NeverPlacesEBeforeS()
    {
        // 拖右线到 S 左边时，blankBroom=true 把 S 推到 E（结果 E==S），写回 E=0，不会翻成正记法。
        var row = new ParamValues(S: 0.400, O: 0.400, P: 0.400, C: 0.400, E: 0.550, EIsRelativeToS: true);
        var result = ParamConstraints.Apply(
            row, ParamKind.E, 0.200,
            new ParamConstraintOptions { SoundLength = 1.5, PushOthers = true });

        Assert.Equal(0.200, result.E, 10);
        Assert.Equal(0.200, result.S, 10);
        Assert.Equal(0, (result.S - result.E) * 1000, 10);
        Assert.True(result.EIsRelativeToS);
    }

    // ---- 正记法（E = 距文件末尾）：右边界不跟 S 走 ----

    [Fact]
    public void MoveS_PositiveNotation_SPassesE_PushesEToS()
    {
        var row = new ParamValues(S: 0.400, O: 0.400, P: 0.400, C: 0.400, E: 0.550);
        var result = ParamConstraints.Apply(
            row, ParamKind.S, 0.577,
            new ParamConstraintOptions { SoundLength = 1.5, PushOthers = true, MoveSMovesOthers = false });

        Assert.Equal(0.577, result.S, 10);
        Assert.Equal(0.577, result.E, 10); // E 被推到 S，绝对右边界不留在 0.550
        Assert.False(result.EIsRelativeToS);
    }

    [Fact]
    public void MoveS_PositiveNotation_WithoutBlankBroom_IsBlockedByE()
    {
        var row = new ParamValues(S: 0.400, O: 0.600, P: 0.600, C: 0.600, E: 0.550);
        var result = ParamConstraints.Apply(
            row, ParamKind.S, 0.577,
            new ParamConstraintOptions { SoundLength = 1.5, PushOthers = false, MoveSMovesOthers = false });

        Assert.Equal(0.550, result.S, 10);
        Assert.Equal(0.550, result.E, 10);
    }

    // ---- MoveP + setP=0：负记法下 S 平移时 E 也必须跟着平移 ----

    [Fact]
    public void MoveP_WithMovePMovesOthers_NegativeNotation_MovesWholeBlockIncludingE()
    {
        // 用户实测：勾选「其他参数也一起移动，保持相对位置关系」拖先行发声时右线不跟随。
        // 旧版 setP=0 是整块平移，右边界 E 也要跟着走；负记法下写回数值保持不变。
        var row = new ParamValues(S: 0.400, O: 0.450, P: 0.500, C: 0.600, E: 0.550, EIsRelativeToS: true);
        var result = ParamConstraints.Apply(
            row, ParamKind.P, 0.600,
            new ParamConstraintOptions { SoundLength = 1.5, MovePMovesOthers = true });

        Assert.Equal(0.500, result.S, 10);
        Assert.Equal(0.650, result.E, 10);   // 右边界跟着整块走
        Assert.Equal(-150, (result.S - result.E) * 1000, 10); // 相对长度不变
        Assert.True(result.EIsRelativeToS);
    }

    [Fact]
    public void MoveP_WithMovePMovesOthers_NegativeNotation_ClampsAtFileStart()
    {
        var row = new ParamValues(S: 0.100, O: 0.120, P: 0.200, C: 0.300, E: 0.250, EIsRelativeToS: true);
        var result = ParamConstraints.Apply(
            row, ParamKind.P, 0.000,
            new ParamConstraintOptions { SoundLength = 1.5, MovePMovesOthers = true });

        Assert.Equal(0.000, result.S, 10);
        // 整块被夹在文件头时 E 也一起挪（旧版整块夹住），相对长度仍是 150ms。
        Assert.Equal(0.150, result.E, 10);
        Assert.Equal(-150, (result.S - result.E) * 1000, 10);
    }
}
