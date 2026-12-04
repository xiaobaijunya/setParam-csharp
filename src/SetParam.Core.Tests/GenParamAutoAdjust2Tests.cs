using SetParam.Core.Dsp;
using SetParam.Core.Oto;
using Xunit;

namespace SetParam.Core.Tests;

public sealed class GenParamAutoAdjust2Tests
{
    private sealed class CapturingRunner : IModifyPreRunner
    {
        private readonly IReadOnlyList<double> _result;

        public CapturingRunner(params double[] result) => _result = result;

        public List<string>? ToolPath { get; private set; }

        public List<string>? Arguments { get; private set; }

        public IReadOnlyList<double> Run(string toolPath, string workingDirectory, IReadOnlyList<string> arguments)
        {
            ToolPath = [toolPath, workingDirectory];
            Arguments = [.. arguments];
            return _result;
        }
    }

    private static OtoEntry Entry(double s, double p, double e, string alias = "a test")
        => new("test.wav", alias,
            OtoValue.FromValue(s),
            OtoValue.FromValue(0),
            OtoValue.FromValue(e),
            OtoValue.FromValue(p),
            OtoValue.FromValue(0));

    [Fact]
    public void BuildPoints_UsesAbsoluteSecondsFromWavStart()
    {
        // S=100ms, P=200ms → pAbs=0.3s；E=500ms 正数 → eAbs=2-0.5=1.5s。
        // point = 1.5*0.25 + 0.3*0.75 = 0.6
        var positive = GenParamAutoAdjust2.BuildPoints([Entry(100, 200, 500)], 2.0);
        Assert.Equal(0.6, positive[0], 10);
    }

    [Fact]
    public void BuildPoints_HandlesNegativeEAsRelativeToS()
    {
        // E=-100ms 是相对 S 的写法：eAbs = 0.1 - (-0.1) = 0.2s。
        // point = 0.2*0.25 + 0.3*0.75 = 0.275
        var negative = GenParamAutoAdjust2.BuildPoints([Entry(100, 200, -100)], 2.0);
        Assert.Equal(0.275, negative[0], 10);
    }

    [Fact]
    public void Apply_PassesAbsolutePointArgumentsAndRecomputesS()
    {
        var root = Path.Combine(Path.GetTempPath(), $"setparam-mfcc-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        var wavPath = Path.Combine(root, "test.wav");
        var tool = Path.Combine(root, "modifyPre.exe");
        try
        {
            // 2 秒静音；Apply 会读 wav 头得到时长，再传给工具绝对秒数。
            File.WriteAllBytes(wavPath, WavTestData.Pcm16(new short[2 * 44100]));
            File.WriteAllBytes(tool, []);

            var runner = new CapturingRunner(0.32);
            var entry = Entry(100, 200, 500);
            var applied = GenParamAutoAdjust2.Apply(
                [entry], root, tool, GenParamAutoAdjust2.DefaultOptions, "", 0, 0, runner);

            Assert.Equal(1, applied);
            Assert.NotNull(runner.Arguments);
            // 实际 argv：选项… + wav 路径 + 0.25*eAbs + 0.75*pAbs
            Assert.Equal(wavPath, runner.Arguments![^2]);
            Assert.Equal("0.6", runner.Arguments[^1]);
            Assert.Contains("-s1", runner.Arguments);
            // S 的增量是 newPre - oldPabs = 0.32 - 0.30 ≈ 0.02s → S≈120ms
            Assert.InRange(entry.S.Value, 119.9, 120.1);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Apply_ReadsWavDurationWhenNotProvided()
    {
        var root = Path.Combine(Path.GetTempPath(), $"setparam-mfcc-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            File.WriteAllBytes(Path.Combine(root, "test.wav"),
                WavTestData.Pcm16(new short[2 * 44100]));
            var tool = Path.Combine(root, "modifyPre.exe");
            File.WriteAllBytes(tool, []);

            var points = GenParamAutoAdjust2.BuildPoints([Entry(100, 200, 500)], 2.0);
            Assert.Equal(0.6, points[0], 10);

            var runner = new CapturingRunner(0.6);
            var applied = GenParamAutoAdjust2.Apply(
                [Entry(100, 200, 500)], root, tool, "", "", 0, 0, runner);
            Assert.Equal(1, applied);
            Assert.Equal("0.6", runner.Arguments![^1]);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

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
