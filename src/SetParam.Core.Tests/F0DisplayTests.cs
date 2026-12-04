using SetParam.Core.Dsp;
using Xunit;

namespace SetParam.Core.Tests;

public sealed class F0DisplayTests
{
    [Fact]
    public void ComputeRange_UsesFixedRangeWhenFixRangeIsSet()
    {
        var (min, max) = F0Display.ComputeRange([150, 250], 60, 400, fixRange: true);

        Assert.Equal(60, min);
        Assert.Equal(400, max);
    }

    [Fact]
    public void ComputeRange_AdaptsWithTenPercentMarginWhenNotFixed()
    {
        // min=200 max=400，余量 = 200*0.1 = 20 → [180, 420]
        var (min, max) = F0Display.ComputeRange([200, 300, 400], 60, 400, fixRange: false);

        Assert.Equal(180, min, 10);
        Assert.Equal(420, max, 10);
    }

    [Fact]
    public void ComputeRange_FallsBackToFixedRangeWithoutVoicedFrames()
    {
        var (min, max) = F0Display.ComputeRange([0, 0], 60, 400, fixRange: false);

        Assert.Equal(60, min);
        Assert.Equal(400, max);
    }

    [Fact]
    public void ComputeRange_IgnoresUnvoicedFrames()
    {
        var (min, max) = F0Display.ComputeRange([0, 200, 0, 400, 0], 60, 400, fixRange: false);

        Assert.Equal(180, min, 10);
        Assert.Equal(420, max, 10);
    }

    [Theory]
    [InlineData(0x50C0F0u, true, 0x8050C0F0u)]
    [InlineData(0xFFFFF0u, false, 0xFFFFFFF0u)]
    [InlineData(0x123456u, true, 0x80123456u)]
    public void ToneLineArgb_KeepsAlphaPerKeyType(uint rgb, bool blackKey, uint expected)
    {
        Assert.Equal(expected, F0Display.ToneLineArgb(rgb, blackKey));
    }
}
