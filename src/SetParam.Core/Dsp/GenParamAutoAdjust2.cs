using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using SetParam.Core.Oto;

namespace SetParam.Core.Dsp;

/// <summary>调用外部 modifyPre 工具的抽象，便于测试断言真实传入的 argv。</summary>
public interface IModifyPreRunner
{
    IReadOnlyList<double> Run(string toolPath, string workingDirectory, IReadOnlyList<string> arguments);
}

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
        => Apply(entries, wavDirectory, toolPath, options, targetMorae, underScoreMode, 0, null);

    /// <summary>
    /// <paramref name="wavLengthSeconds"/> 是当前 wav 的时长（秒）。传 0 时按 wav 头自动读取。
    /// modifyPre 的输入点是“从 wav 开头算的绝对秒数”，旧版公式为
    /// <c>paramS(E)*0.25 + paramS(P)*0.75</c>（<c>proc-setParam.tcl:3771</c>）。
    /// </summary>
    public static int Apply(
        IReadOnlyList<OtoEntry> entries,
        string wavDirectory,
        string toolPath,
        string options,
        string targetMorae,
        int underScoreMode,
        double wavLengthSeconds,
        IModifyPreRunner? runner = null)
    {
        if (entries.Count == 0 || !File.Exists(toolPath))
        {
            return 0;
        }

        runner ??= ProcessModifyPreRunner.Instance;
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
            var wavPath = Path.Combine(wavDirectory, group[0].FileName);
            if (group.Count == 0 || !File.Exists(wavPath))
            {
                start = end;
                continue;
            }

            var length = wavLengthSeconds > 0 ? wavLengthSeconds : TryReadWavDurationSeconds(wavPath);
            if (length <= 0)
            {
                start = end;
                continue;
            }

            // 传给工具的输入点是 0.25 绝对 E + 0.75 绝对 P。
            var points = BuildPoints(group, length);
            // 反推 S 时旧版减的是旧的绝对 P（不是上面的合成点，见 proc-setParam.tcl:3796）。
            var preAbs = group.Select(entry => (entry.S.Value / 1000d) + (entry.P.Value / 1000d)).ToList();
            var arguments = BuildArguments(options, wavPath, points);
            var newPoints = runner.Run(toolPath, toolDirectory, arguments);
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

                var delta = (newPoints[i] - preAbs[i]) * 1000;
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

    /// <summary>
    /// 构造传给 modifyPre 的点：<c>(eAbs * 0.25) + (pAbs * 0.75)</c>，单位是从 wav 开头算的秒。
    /// <c>pAbs = S/1000 + P/1000</c>；<c>eAbs = E &gt;= 0 ? L - E/1000 : S/1000 - E/1000</c>。
    /// E &lt; 0 是相对 S 的写法，E/1000 本身为负，所以 eAbs = S/1000 - E/1000 会落在 S 的右侧。
    /// </summary>
    public static List<double> BuildPoints(IReadOnlyList<OtoEntry> entries, double wavLengthSeconds)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var length = Math.Max(wavLengthSeconds, 0);
        var points = new List<double>(entries.Count);
        foreach (var entry in entries)
        {
            var s = entry.S.Value / 1000d;
            var pAbs = s + (entry.P.Value / 1000d);
            var eAbs = entry.E.Value >= 0
                ? length - (entry.E.Value / 1000d)
                : s - (entry.E.Value / 1000d);
            points.Add((eAbs * 0.25) + (pAbs * 0.75));
        }

        return points;
    }

    /// <summary>把选项串与 wav 路径、点列表拼成最终 argv（去掉当前 modifyPre 不支持的 -d）。</summary>
    public static List<string> BuildArguments(
        string options,
        string wavPath,
        IReadOnlyList<double> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        var args = new List<string>();
        var tokens = (options ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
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
        return args;
    }

    /// <summary>只读 wav 头计算时长；解析失败返回 0（调用方跳过该文件）。</summary>
    private static double TryReadWavDurationSeconds(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            if (stream.Length < 12)
            {
                return 0;
            }

            Span<byte> header = stackalloc byte[12];
            stream.ReadExactly(header);
            if (!header[..4].SequenceEqual("RIFF"u8) || !header[8..12].SequenceEqual("WAVE"u8))
            {
                return 0;
            }

            long offset = 12;
            ushort channels = 0;
            var sampleRate = 0;
            ushort bits = 0;
            long dataLength = -1;
            Span<byte> chunk = stackalloc byte[8];
            Span<byte> fmt = stackalloc byte[16];
            while (offset + 8 <= stream.Length)
            {
                stream.Position = offset;
                stream.ReadExactly(chunk);
                var id = Encoding.ASCII.GetString(chunk[..4]);
                var size = BinaryPrimitives.ReadUInt32LittleEndian(chunk[4..]);
                var dataStart = offset + 8;
                if (id == "fmt " && size >= 16 && dataStart + 16 <= stream.Length)
                {
                    stream.Position = dataStart;
                    stream.ReadExactly(fmt);
                    channels = BinaryPrimitives.ReadUInt16LittleEndian(fmt[2..]);
                    sampleRate = (int)BinaryPrimitives.ReadUInt32LittleEndian(fmt[4..]);
                    bits = BinaryPrimitives.ReadUInt16LittleEndian(fmt[14..]);
                }
                else if (id == "data")
                {
                    dataLength = Math.Min(size, stream.Length - dataStart);
                }

                offset = dataStart + size + (size & 1);
            }

            if (channels <= 0 || sampleRate <= 0 || bits <= 0 || dataLength < 0)
            {
                return 0;
            }

            var bytesPerFrame = channels * (bits / 8);
            return bytesPerFrame <= 0 ? 0 : (double)dataLength / bytesPerFrame / sampleRate;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException
                                       or ArgumentException or NotSupportedException)
        {
            return 0;
        }
    }

    private sealed class ProcessModifyPreRunner : IModifyPreRunner
    {
        public static ProcessModifyPreRunner Instance { get; } = new();

        public IReadOnlyList<double> Run(
            string toolPath,
            string workingDirectory,
            IReadOnlyList<string> arguments)
        {
            var startInfo = new ProcessStartInfo(toolPath)
            {
                WorkingDirectory = workingDirectory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            foreach (var arg in arguments)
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
}
