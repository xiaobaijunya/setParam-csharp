using SetParam.Core.Dsp;
using SetParam.Core.Oto;
using Xunit;

namespace SetParam.Core.Tests;

public sealed class GenParamAutoAdjust2Tests
{
    [Fact]
    public void Apply_RunsModifyPreWhenFixtureIsAvailable()
    {
        var root = FindRepositoryRoot();
        var tool = root is null ? null : Path.Combine(root, "src", "SetParam.App", "tools", "modifyPre.exe");
        var wav = root is null ? null : Path.Combine(root, "sandbox-run", "voicebank", "test.wav");
        if (root is null || tool is null || wav is null || !File.Exists(tool) || !File.Exists(wav))
        {
            return;
        }

        var entry = new OtoEntry("test.wav", "a test",
            OtoValue.FromValue(0), OtoValue.FromValue(0), OtoValue.FromValue(650),
            OtoValue.FromValue(300), OtoValue.FromValue(0));
        var applied = GenParamAutoAdjust2.Apply(
            [entry], Path.GetDirectoryName(wav)!, tool, GenParamAutoAdjust2.DefaultOptions, "", 0);

        Assert.Equal(1, applied);
    }

    private static string? FindRepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "src", "SetParam.App")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        return null;
    }
}
