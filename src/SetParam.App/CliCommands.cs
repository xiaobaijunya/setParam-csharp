using SetParam.Core.Audio;
using SetParam.Core.Dsp;
using SetParam.Core.Imaging;

namespace SetParam.App;

/// <summary>
/// 无窗口命令行工具：
/// <c>--render-wave wav --out bmp [--width N --height N --pps N --limit N]</c>
/// <c>--diff a.bmp b.bmp [--diff-out bmp]</c>
/// 结果写到 <c>--report</c> 指定的文本文件（缺省为输出文件同目录的 *.report.txt）。
/// </summary>
internal static class CliCommands
{
    public static bool TryRun(string[] args)
    {
        if (args.Contains("--render-wave", StringComparer.Ordinal))
        {
            return RunRender(args);
        }

        if (args.Contains("--diff", StringComparer.Ordinal))
        {
            return RunDiff(args);
        }

        return false;
    }

    private static bool RunRender(string[] args)
    {
        var wavPath = Option(args, "--render-wave");
        var outPath = Option(args, "--out");
        if (wavPath is null || outPath is null)
        {
            Environment.ExitCode = 2;
            return true;
        }

        var wav = WavDecoder.Read(wavPath);

        var width = IntOption(args, "--width", 800);
        var height = IntOption(args, "--height", 100);
        var limit = DoubleOption(args, "--limit", 32768);
        var pps = DoubleOption(args, "--pps", 0);
        if (pps > 0)
        {
            width = (int)(wav.DurationSeconds * pps);
        }

        var start = IntOption(args, "--start", 0);
        var end = IntOption(args, "--end", -1);

        var result = WaveformRenderer.Render(wav, new WaveformRenderOptions
        {
            Width = width,
            Height = height,
            StartSample = start,
            EndSample = end,
            Limit = limit,
            Background = 0xFFFFFFFF,
            WaveColor = 0xFF000000,
            ZeroLineColor = 0xFF000000,
        });

        BmpImage.WriteBgra32(outPath, result.Width, result.Height, result.Pixels);
        WriteReport(args, outPath,
            $"waveform wav={wavPath} out={outPath} width={result.Width} height={result.Height} " +
            $"samples={wav.FrameCount} rate={wav.SampleRate} channels={wav.Channels} " +
            $"maxv={result.MaxV} minv={result.MinV} scale={result.Scale}");

        return true;
    }

    private static bool RunDiff(string[] args)
    {
        var index = Array.FindIndex(args, a => a == "--diff");
        if (index < 0 || index + 2 >= args.Length)
        {
            Environment.ExitCode = 2;
            return true;
        }

        var left = args[index + 1];
        var right = args[index + 2];
        var diffOut = Option(args, "--diff-out");

        var result = PixelDiff.CompareFiles(left, right, diffOut);
        WriteReport(args, diffOut ?? right,
            $"diff left={left} right={right} size={result.Width}x{result.Height} " +
            $"different={result.DifferentPixels}/{result.TotalPixels} ratio={result.DifferenceRatio:P4} " +
            $"bbox=({result.MinX},{result.MinY})-({result.MaxX},{result.MaxY})");

        return true;
    }

    private static void WriteReport(string[] args, string fallbackBase, string text)
    {
        var report = Option(args, "--report")
            ?? Path.ChangeExtension(fallbackBase, ".report.txt");
        var dir = Path.GetDirectoryName(report);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        File.WriteAllText(report, text + Environment.NewLine);
    }

    private static string? Option(string[] args, string name)
    {
        var index = Array.FindIndex(args, a => a == name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }

    private static int IntOption(string[] args, string name, int fallback)
        => int.TryParse(Option(args, name), out var value) ? value : fallback;

    private static double DoubleOption(string[] args, string name, double fallback)
        => double.TryParse(Option(args, name), System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var value) ? value : fallback;
}
