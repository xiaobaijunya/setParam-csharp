using SetParam.Core.Audio;
using SetParam.Core.Oto;

namespace SetParam.Core.Dsp;

public sealed class GenParamOptions
{
    public double Bpm { get; init; } = 100;

    /// <summary>旧版 genParam(S)。</summary>
    public double Start { get; init; }

    /// <summary>"msec" 或 "bpm"。</summary>
    public string StartUnit { get; init; } = "msec";

    public double Overlap { get; init; }
    public double PreUtterance { get; init; }
    public double Consonant { get; init; }
    public double RightBlank { get; init; }
    public string Suffix { get; init; } = string.Empty;
    public bool UseAliasMax { get; init; }
    public int AliasMax { get; init; }
    public int UnderScoreMode { get; init; }
    public bool AutoAdjustRen { get; init; } = true;
    public double SearchRangeSeconds { get; init; } = 0.3;

    /// <summary>旧版 sortRecList：优先处理的 wav 文件名（不含扩展名）。</summary>
    public IReadOnlyList<string>? FileOrder { get; init; }
}

/// <summary>
/// 旧版 <c>doGenParam</c> 的 VCV 生成主体：
/// 每个 wav 按 1 拍间隔排 mora，别名是“前母音 + 空格 + 当前 mora”，
/// 可选按实际发声起点修正 S。
/// </summary>
public static class GenParamGenerator
{
    public static List<OtoEntry> Generate(
        IReadOnlyList<OtoEntry> source,
        GenParamOptions options,
        Func<string, WavData?>? wavProvider = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        var beatMs = 60000.0 / Math.Max(options.Bpm, 1);
        var start = string.Equals(options.StartUnit, "msec", StringComparison.OrdinalIgnoreCase)
            ? options.Start
            : options.Start * beatMs;

        var byFileId = new Dictionary<string, OtoEntry>(StringComparer.Ordinal);
        foreach (var entry in source)
        {
            var id = Morae.FileId(entry.FileName);
            byFileId.TryAdd(id, entry);
        }

        var duplicates = new Dictionary<string, int>(StringComparer.Ordinal);
        var result = new List<OtoEntry>();
        var orderedIds = new List<string>();
        if (options.FileOrder is { Count: > 0 } priority)
        {
            foreach (var id in priority)
            {
                if (byFileId.ContainsKey(id) && !orderedIds.Contains(id, StringComparer.Ordinal))
                {
                    orderedIds.Add(id);
                }
            }
        }

        foreach (var id in byFileId.Keys)
        {
            if (!orderedIds.Contains(id, StringComparer.Ordinal))
            {
                orderedIds.Add(id);
            }
        }

        foreach (var fileId in orderedIds)
        {
            var original = byFileId[fileId];
            var s = start;
            var morae = Morae.Parse(Morae.TrimUnderscorePrefix(fileId), options.UnderScoreMode);
            if (morae.Count == 0)
            {
                result.Add(new OtoEntry(original.FileName, string.Empty, OtoValue.Zero, OtoValue.Zero,
                    OtoValue.Zero, OtoValue.Zero, OtoValue.Zero));
                continue;
            }

            for (var i = 0; i < morae.Count; i++)
            {
                var mora = morae[i];
                if (mora == "_")
                {
                    s += beatMs;
                    continue;
                }

                var alias = Morae.RenAlias(morae, i);
                if (!string.IsNullOrEmpty(options.Suffix))
                {
                    alias += options.Suffix;
                }

                if (options.UseAliasMax && duplicates.TryGetValue(alias, out var count))
                {
                    count++;
                    duplicates[alias] = count;
                    if (options.AliasMax > 0 && count > options.AliasMax)
                    {
                        s += beatMs;
                        continue;
                    }

                    alias += count;
                }
                else
                {
                    duplicates[alias] = 1;
                }

                if (options.AutoAdjustRen && wavProvider is not null)
                {
                    var wav = wavProvider(original.FileName);
                    if (wav is not null)
                    {
                        var delta = AutoAdjustRen(wav, (s + options.PreUtterance) / 1000d,
                            options.SearchRangeSeconds);
                        s = OtoMath.Cut3(s + (delta * 1000));
                    }
                }

                var entry = new OtoEntry(original.FileName, alias,
                    OtoValue.FromValue(OtoMath.Cut3(s)),
                    OtoValue.FromValue(options.Consonant),
                    OtoValue.FromValue(options.RightBlank),
                    OtoValue.FromValue(options.PreUtterance),
                    OtoValue.FromValue(options.Overlap));
                result.Add(entry);
                s = OtoMath.Cut3(s + beatMs);
            }
        }

        return result;
    }

    /// <summary>旧版 autoAdjustRen：在 P±range 内找无声→有声跳变，返回 Pnew-Porg（秒）。</summary>
    private static double AutoAdjustRen(WavData wav, double pSeconds, double rangeSeconds)
    {
        var low = Math.Max(pSeconds - rangeSeconds, 0);
        var high = Math.Min(pSeconds + rangeSeconds, wav.DurationSeconds);
        if (high <= low)
        {
            return 0;
        }

        var startSample = (int)Math.Round(low * wav.SampleRate);
        var endSample = (int)Math.Round(high * wav.SampleRate);
        var frame = 0.01;
        var f0 = PitchRenderer.EstimateF0Series(wav, frame, 0.02);
        var startFrame = (int)Math.Floor(low / frame);
        var endFrame = Math.Min((int)Math.Ceiling(high / frame), f0.Length - 1);
        var previous = 1.0;
        for (var i = Math.Max(startFrame, 0); i <= endFrame; i++)
        {
            if (previous <= 0 && f0[i] > 0)
            {
                var pNew = (i * frame);
                return pNew - pSeconds;
            }

            previous = f0[i];
        }

        _ = startSample;
        _ = endSample;
        return 0;
    }
}
