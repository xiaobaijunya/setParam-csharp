using System.Diagnostics;
using System.Globalization;
using SetParam.Core.Oto;

namespace SetParam.Core.Dsp;

/// <summary>
/// 旧版 <c>autoAdjustRen2</c>：调用随旧版发行的 <c>tools/modifyPre.exe</c>，
/// 按 MFCC 重新估计每个 mora 的母音起点，再反推 S。
/// </summary>
public static class GenParamAutoAdjust2
{
    public const string DefaultOptions = "-s1 200 -s2 10 -l 2048 -p 128 -m 30 -t 1.0";

    public static int Apply(
        IReadOnlyList<OtoEntry> entries,
        string wavDirectory,
        string toolPath,
        string options,
        string targetMorae,
        int underScoreMode)
    {
        if (entries.Count == 0 || !File.Exists(toolPath))
        {
            return 0;
        }

        var toolDirectory = Path.GetDirectoryName(toolPath) ?? ".";
        var pattern = targetMorae.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var applied = 0;

        for (var start = 0; start < entries.Count;)
        {
            var end = start;
            while (end < entries.Count &&
                   string.Equals(entries[end].FileName, entries[start].FileName, StringComparison.Ordinal))
            {
                end++;
            }

            var group = entries.Skip(start).Take(end - start).ToList();
            var points = group
                .Select(entry => entry.P.Value * 0.75 + entry.E.Value * 0.25)
                .ToList();
            if (points.Count == 0)
            {
                start = end;
                continue;
            }

            var wavPath = Path.Combine(wavDirectory, group[0].FileName);
            if (!File.Exists(wavPath))
            {
                start = end;
                continue;
            }

            var newPoints = RunTool(toolPath, toolDirectory, options, wavPath, points);
            if (newPoints.Count != points.Count)
            {
                start = end;
                continue;
            }

            for (var i = 0; i < group.Count; i++)
            {
                var entry = group[i];
                var parts = entry.Alias.Split(' ', 2);
                if (parts.Length < 2)
                {
                    continue;
                }

                var morae = Morae.Parse(parts[1], underScoreMode);
                if (morae.Count == 0)
                {
                    continue;
                }

                var pre = parts[0];
                var mora = morae[0];
                if (pattern.Length > 0 &&
                    (pre == "-" || !pattern.Contains(mora, StringComparer.Ordinal) ||
                     string.Equals(pre, Morae.Vowel(mora), StringComparison.Ordinal)))
                {
                    continue;
                }

                var delta = (newPoints[i] - points[i]) * 1000;
                var newS = OtoMath.Cut3(entry.S.Value + delta);
                if (newS >= 0)
                {
                    entry.S = OtoValue.FromValue(newS);
                }
                else
                {
                    entry.S = OtoValue.FromValue(0);
                    entry.P = OtoValue.FromValue(OtoMath.Cut3(entry.P.Value + newS));
                }

                applied++;
            }

            start = end;
        }

        return applied;
    }

    private static List<double> RunTool(
        string toolPath,
        string workingDirectory,
        string options,
        string wavPath,
        IReadOnlyList<double> points)
    {
        var args = new List<string>();
        var tokens = options.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < tokens.Length; i++)
        {
            if (string.Equals(tokens[i], "-d", StringComparison.OrdinalIgnoreCase))
            {
                // 旧默认值里的 "-d tools" 是调试输出目录；当前 modifyPre 不支持。
                if (i + 1 < tokens.Length && !tokens[i + 1].StartsWith('-'))
                {
                    i++;
                }

                continue;
            }

            args.Add(tokens[i]);
        }

        args.Add(wavPath);
        args.AddRange(points.Select(point => point.ToString("0.######", CultureInfo.InvariantCulture)));

        var startInfo = new ProcessStartInfo(toolPath)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var arg in args)
        {
            startInfo.ArgumentList.Add(arg);
        }

        using var process = Process.Start(startInfo);
        if (process is null)
        {
            return [];
        }

        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit(120000);
        var result = new List<double>();
        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            if (double.TryParse(line.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
            {
                result.Add(value);
            }
        }

        return result;
    }
}
