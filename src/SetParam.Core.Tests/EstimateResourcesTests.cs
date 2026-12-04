using SetParam.Core.Dsp;
using SetParam.Core.Oto;
using Xunit;

namespace SetParam.Core.Tests;

public sealed class EstimateResourcesTests
{
    private static string NewTempDir()
    {
        var dir = Path.Combine(Path.GetTempPath(), "setparam-estres-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    [Fact]
    public void Load_ReadsHpfLpfCoefficientsAndOverlapPatterns()
    {
        var dir = NewTempDir();
        try
        {
            File.WriteAllText(Path.Combine(dir, "hpf-2500-31.txt"), "0.25\n0.5\n0.25\n");
            File.WriteAllText(Path.Combine(dir, "lpf-4000-31.txt"), "1 -2 1\n");
            File.WriteAllBytes(
                Path.Combine(dir, "estimate-ovlPattern.txt"),
                OtoEncodings.ShiftJis.GetBytes("が な\n ga na\n"));

            var resources = EstimateResources.Load(dir);

            Assert.Equal(new[] { 0.25, 0.5, 0.25 }, resources.HighPassCoefficients);
            Assert.Equal(new[] { 1d, -2d, 1d }, resources.LowPassCoefficients);
            Assert.NotNull(resources.OverlapPatterns);
            Assert.True(OverlapPatternMatcher.IsTarget("が.wav", resources.OverlapPatterns));
            Assert.False(OverlapPatternMatcher.IsTarget("あ.wav", resources.OverlapPatterns));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Load_ExplicitPatternFileOverridesDefault()
    {
        var dir = NewTempDir();
        try
        {
            File.WriteAllText(Path.Combine(dir, "hpf-2500-31.txt"), "0.5\n");
            File.WriteAllText(Path.Combine(dir, "other-ovl.txt"), "ka ki\n");

            var resources = EstimateResources.Load(dir, Path.Combine(dir, "other-ovl.txt"));

            Assert.Equal(new[] { 0.5 }, resources.HighPassCoefficients);
            Assert.Empty(resources.LowPassCoefficients);
            Assert.Equal(new[] { "ka", "ki" }, resources.OverlapPatterns);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Load_MissingDirectory_ReturnsEmptyResourcesWithoutThrowing()
    {
        var missing = Path.Combine(Path.GetTempPath(), "setparam-missing-" + Guid.NewGuid().ToString("N"));

        var resources = EstimateResources.Load(missing);

        Assert.Empty(resources.HighPassCoefficients);
        Assert.Empty(resources.LowPassCoefficients);
        Assert.Null(resources.OverlapPatterns);
    }

    [Fact]
    public void Load_EmptyDirectoryAndEmptyArgument_ReturnsEmptyResources()
    {
        var dir = NewTempDir();
        try
        {
            var resources = EstimateResources.Load(dir);

            Assert.Empty(resources.HighPassCoefficients);
            Assert.Empty(resources.LowPassCoefficients);
            Assert.Null(resources.OverlapPatterns);

            Assert.Empty(EstimateResources.Load(string.Empty).HighPassCoefficients);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Load_CorruptCoefficientFile_FallsBackToEmptyArray()
    {
        var dir = NewTempDir();
        try
        {
            File.WriteAllText(Path.Combine(dir, "hpf-2500-31.txt"), "not-a-number\n");

            var resources = EstimateResources.Load(dir);

            Assert.Empty(resources.HighPassCoefficients);
            Assert.Empty(resources.LowPassCoefficients);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Empty_HasNoResources()
    {
        Assert.Empty(EstimateResources.Empty.HighPassCoefficients);
        Assert.Empty(EstimateResources.Empty.LowPassCoefficients);
        Assert.Null(EstimateResources.Empty.OverlapPatterns);
    }
}
