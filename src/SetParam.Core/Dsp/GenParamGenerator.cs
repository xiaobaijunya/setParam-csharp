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

    /// <summary>旧版 <c>genParam(vLow)</c>：功率凹陷阈值（相对平均功率的 dB 差），默认 5。</summary>
    public double AutoAdjustRenVLowDb { get; init; } = 5;

    /// <summary>旧版 <c>f0(min)</c>：autoAdjustRen 的 F0 提取范围下限。</summary>
    public double F0MinHz { get; init; } = 60;

    /// <summary>旧版 <c>f0(max)</c>：autoAdjustRen 的 F0 提取范围上限。</summary>
    public double F0MaxHz { get; init; } = 800;

    /// <summary>旧版 <c>setSto0</c>：S 为负时夹到 0，同时调整相对参数保持绝对位置（默认开启）。</summary>
    public bool ClampStartToZero { get; init; } = true;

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
                            options.SearchRangeSeconds, options.AutoAdjustRenVLowDb,
                            options.F0MinHz, options.F0MaxHz);
                        s = OtoMath.Cut3(s + (delta * 1000));
                    }
                }

                var entry = new OtoEntry(original.FileName, alias,
                    OtoValue.FromValue(OtoMath.Cut3(s)),
                    OtoValue.FromValue(options.Consonant),
                    OtoValue.FromValue(options.RightBlank),
                    OtoValue.FromValue(options.PreUtterance),
                    OtoValue.FromValue(options.Overlap));

                // 旧版 doGenParam 在登记前调用 setSto0（proc-setParam.tcl:3652）：
                // 只改这一行的原始参数，S 时间轴（用于下一 mora）保持原样。
                if (options.ClampStartToZero)
                {
                    ClampStartToZero(entry);
                }

                result.Add(entry);
                s = OtoMath.Cut3(s + beatMs);
            }
        }

        return result;
    }

    /// <summary>
    /// 旧版 <c>setSto0</c>（proc-setParam.tcl:3480）：S &lt; 0 时把 S 夹到 0，
    /// 同时调整这一行的相对参数，让发声区间/右边界在绝对时间上不动
    /// （E 减 S、C/P 加 S、O 加 S 且下限 0）。
    /// </summary>
    /// <returns>是否真的做了修正。</returns>
    public static bool ClampStartToZero(OtoEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var s = entry.S.Value;
        if (s >= 0)
        {
            return false;
        }

        entry.E = OtoValue.FromValue(OtoMath.Cut3(entry.E.Value - s));
        entry.C = OtoValue.FromValue(OtoMath.Cut3(entry.C.Value + s));
        entry.P = OtoValue.FromValue(OtoMath.Cut3(entry.P.Value + s));
        var o = OtoMath.Cut3(entry.O.Value + s);
        entry.O = OtoValue.FromValue(o < 0 ? 0 : o);
        entry.S = OtoValue.FromValue(0);
        return true;
    }

    /// <summary>
    /// 旧版 autoAdjustRen（proc-setParam.tcl:3344）：在 P±range 内找无声→有声跳变作为先行发声候选，
    /// 再按功率曲线找“从阈值下方向上穿过、且穿之前凹陷最深”的位置作为最终 P。
    /// 返回 Pnew-Porg（秒）。
    /// </summary>
    public static double AutoAdjustRen(
        WavData wav, double pSeconds, double rangeSeconds, double vLowDb = 5,
        double minHz = 60, double maxHz = 800)
    {
        ArgumentNullException.ThrowIfNull(wav);
        var range = Math.Max(rangeSeconds, 0);
        var low = Math.Max(pSeconds - range, 0);
        var high = Math.Min(pSeconds + range, wav.DurationSeconds);
        if (high <= low)
        {
            return 0;
        }

        const double f0Frame = 0.01;
        var f0 = PitchRenderer.EstimateF0Series(wav, f0Frame, 0.02, minHz: minHz, maxHz: maxHz);
        if (f0.Length == 0)
        {
            return 0;
        }

        var startFrame = Math.Max((int)Math.Floor(low / f0Frame), 0);
        var endFrame = Math.Min((int)Math.Ceiling(high / f0Frame), f0.Length - 1);
        var previous = 1.0;
        var pNew = pSeconds;
        var searchStart = low;
        for (var i = startFrame; i <= endFrame; i++)
        {
            if (previous <= 0 && f0[i] > 0)
            {
                pNew = i * f0Frame;

                // F0 的窗口向后覆盖 20ms，命中帧可能落在真正有声起点之前一个帧长；
                // 功率窗只有 10ms，若直接从命中帧起算会先看到一帧纯静音（-200dB），
                // 它会被误当成“最深的凹陷”。这里后移一个 F0 帧长再算功率。
                searchStart = Math.Min(pNew + f0Frame, high);
                break;
            }

            previous = f0[i];
        }

        // 第二段：从有声起点到 P+range 之间重算功率，按平均功率 - vLow 找最深的凹陷后向上穿越点。
        const double powerFrame = 0.02;
        var power = PowerAnalyzer.Compute(
            wav,
            new PowerOptions { FrameSeconds = powerFrame },
            searchStart,
            high);
        if (power.Length == 0)
        {
            return pNew - pSeconds;
        }

        var count = Math.Min(30, power.Length);
        var sum = 0d;
        for (var i = 0; i < count; i++)
        {
            sum += power[i];
        }

        var threshold = (sum / count) - Math.Max(vLowDb, 0);
        var dip = FindPowerDip(power, threshold);
        if (dip >= 0)
        {
            pNew = searchStart + (dip * powerFrame);
        }

        return pNew - pSeconds;
    }

    /// <summary>
    /// 旧版 autoAdjustRen 的凹陷搜索（proc-setParam.tcl:3435）：
    /// 找功率从阈值下方**向上穿越**的帧，若有多处则取穿越前凹陷最深的那处。
    /// 返回帧号，找不到返回 -1。
    /// </summary>
    public static int FindPowerDip(IReadOnlyList<double> power, double threshold)
    {
        ArgumentNullException.ThrowIfNull(power);
        var previous = threshold;
        var deepest = double.MaxValue;
        var dipMin = double.MaxValue;
        var best = -1;
        for (var i = 0; i < power.Count; i++)
        {
            var now = power[i];
            if (now < dipMin)
            {
                dipMin = now;
            }

            if (previous < threshold && now >= threshold && dipMin < deepest)
            {
                best = i;
                deepest = dipMin;
                dipMin = double.MaxValue;
            }

            previous = now;
        }

        return best;
    }
}
