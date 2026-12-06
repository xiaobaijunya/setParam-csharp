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
        Assert.True(EstimateResources.Empty.IsEmpty);
    }

    [Fact]
    public void Load_RepositoryToolFiles_ReadsBundledResources()
    {
        // 三个资源文件必须随包发行（旧版 tools/hpf-*.txt、tools/lpf-*.txt、
        // estimate-ovlPattern.txt；proc-setParam.tcl:6083/6128/6132）。
        var tools = FindRepositoryAppTools();
        Assert.NotNull(tools);

        var resources = EstimateResources.Load(tools!);

        Assert.Equal(31, resources.HighPassCoefficients.Count);
        Assert.Equal(31, resources.LowPassCoefficients.Count);
        Assert.NotNull(resources.OverlapPatterns);
        Assert.NotEmpty(resources.OverlapPatterns);
        Assert.False(resources.IsEmpty);
        Assert.Empty(resources.Warnings);
        Assert.True(OverlapPatternMatcher.IsTarget("いぇ.wav", resources.OverlapPatterns));
    }

    [Fact]
    public void Load_ProbesToolsSubdirectoryOfGivenDirectory()
    {
        // 现有 MainWindow 调用是 Load(AppContext.BaseDirectory)，资源在 BaseDirectory\tools，
        // 因此 Load 必须自动再探测“给定目录\tools”。
        var parent = NewTempDir();
        try
        {
            var tools = Path.Combine(parent, "tools");
            Directory.CreateDirectory(tools);
            File.WriteAllText(Path.Combine(tools, "hpf-2500-31.txt"), "0.5\n");
            File.WriteAllText(Path.Combine(tools, "lpf-4000-31.txt"), "0.25\n");
            File.WriteAllText(Path.Combine(tools, "estimate-ovlPattern.txt"), "ka\n");

            var resources = EstimateResources.Load(parent);

            Assert.Equal(new[] { 0.5 }, resources.HighPassCoefficients);
            Assert.Equal(new[] { 0.25 }, resources.LowPassCoefficients);
            Assert.Equal(new[] { "ka" }, resources.OverlapPatterns);
            Assert.Empty(resources.Warnings);
        }
        finally
        {
            Directory.Delete(parent, recursive: true);
        }
    }

    [Fact]
    public void Load_MissingResources_IsEmptyAndReportsWarnings()
    {
        var dir = NewTempDir();
        try
        {
            var resources = EstimateResources.Load(dir);

            Assert.True(resources.IsEmpty);
            Assert.NotEmpty(resources.Warnings);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    private static string? FindRepositoryAppTools()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var directory = new DirectoryInfo(start);
            while (directory is not null)
            {
                var candidate = Path.Combine(directory.FullName, "src", "SetParam.App", "tools");
                if (File.Exists(Path.Combine(candidate, "hpf-2500-31.txt")))
                {
                    return candidate;
                }

                directory = directory.Parent;
            }
        }

        return null;
    }
}
