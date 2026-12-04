using SetParam.Core.Oto;

namespace SetParam.Core.Tests;

public class OtoValueTests
{
    [Theory]
    [InlineData(1.2345, 1.234)]
    [InlineData(1.2349, 1.234)]
    [InlineData(0.0009, 0.0)]
    [InlineData(-1.2345, -1.234)] // Tcl int() 向 0 截断，不是 floor
    [InlineData(50.0, 50.0)]
    public void Cut3_TruncatesTowardZero(double input, double expected)
    {
        Assert.Equal(expected, OtoMath.Cut3(input), precision: 10);
    }

    [Fact]
    public void Raw_IsPreservedExactly()
    {
        var value = new OtoValue("  -380.0 ");

        Assert.Equal("  -380.0 ", value.Raw);
        Assert.Equal(-380.0, value.Value, precision: 10);
    }

    [Fact]
    public void Empty_RawIsKeptEmpty_ButValueIsZero()
    {
        var value = new OtoValue(string.Empty);

        Assert.True(value.IsEmpty);
        Assert.Equal(string.Empty, value.Raw);
        Assert.Equal(0d, value.Value);
    }

    [Fact]
    public void NonNumeric_RawIsPreserved_ButValueIsZero()
    {
        var value = new OtoValue("-");

        Assert.Equal("-", value.Raw);
        Assert.Equal(0d, value.Value);
    }

    [Theory]
    [InlineData(50d, "50")]
    [InlineData(50.123456, "50.123")]
    [InlineData(-875d, "-875")]
    [InlineData(0d, "0")]
    public void FromValue_FormatsWithInvariantCulture(double input, string expected)
    {
        Assert.Equal(expected, OtoValue.FromValue(input).Raw);
    }

    [Fact]
    public void FromValue_TruncatesWithCut3LikeLegacySec2u()
    {
        // 旧版 sec2u 用 cut3（向 0 截断），不能四舍五入进 0.001。
        Assert.Equal("1.234", OtoValue.FromValue(1.2345).Raw);
        Assert.Equal(1.234, OtoValue.FromValue(1.2345).Value, precision: 10);
        Assert.Equal("-1.234", OtoValue.FromValue(-1.2345).Raw);
        Assert.Equal("0", OtoValue.FromValue(0.0009).Raw);
    }

    [Fact]
    public void FromValue_RejectsNaN()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => OtoValue.FromValue(double.NaN));
    }
}
