using SetParam.Core.Oto;

namespace SetParam.Core.Tests;

public class ParamLinkTests
{
    private static readonly ParamValues Values = new(S: 0.10, O: 0.12, P: 0.15, C: 0.20, E: 0.30);

    [Fact]
    public void LinkAll_ShiftsEveryParameterBySameDelta()
    {
        var result = ParamConstraints.Apply(
            Values, ParamKind.P, 0.20,
            new ParamConstraintOptions { SoundLength = 1.0, LinkAllParams = true });

        Assert.Equal(0.15, result.S, 10);
        Assert.Equal(0.17, result.O, 10);
        Assert.Equal(0.20, result.P, 10);
        Assert.Equal(0.25, result.C, 10);
        Assert.Equal(0.35, result.E, 10);
    }

    [Fact]
    public void LinkAll_ClampsToFileBounds()
    {
        var result = ParamConstraints.Apply(
            Values, ParamKind.S, 0.0,
            new ParamConstraintOptions { SoundLength = 0.35, LinkAllParams = true });

        // 整体最多左移 0.10（S 到 0），E 从 0.30 → 0.20。
        Assert.Equal(0.0, result.S, 10);
        Assert.Equal(0.02, result.O, 10);
        Assert.Equal(0.05, result.P, 10);
        Assert.Equal(0.10, result.C, 10);
        Assert.Equal(0.20, result.E, 10);
    }

    [Fact]
    public void LinkAll_IntegerMode_UsesIntegerDeltaAndKeepsSpacing()
    {
        var result = ParamConstraints.Apply(
            Values, ParamKind.P, 0.156,
            new ParamConstraintOptions
            {
                SoundLength = 1.0,
                LinkAllParams = true,
                IntegerMilliseconds = true,
            });

        // delta = 0.006 → 取整 0.006；各线间隔保持不变。
        Assert.Equal(0.106, result.S, 10);
        Assert.Equal(0.126, result.O, 10);
        Assert.Equal(0.156, result.P, 10);
        Assert.Equal(0.206, result.C, 10);
        Assert.Equal(0.306, result.E, 10);
    }
}
