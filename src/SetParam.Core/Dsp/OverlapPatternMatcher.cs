using System.Text;
using SetParam.Core.Oto;

namespace SetParam.Core.Dsp;

/// <summary>
/// 旧版 <c>readOvlPattern</c>（proc-setParam.tcl:786）+ <c>doEstimateParam</c> 的前缀匹配：
/// <c>estimate-ovlPattern.txt</c> 里是一串以空白分隔的 mora（假名行 + 罗马字行），
/// 只有“文件名前缀命中表中任意一项”的行才把 O 设为 <c>S + (P - S) * ovl</c>。
/// <para>
/// 旧版用 <c>string first $ovl $fid == 0</c> 逐个比较，本质是 Ordinal 前缀匹配；
/// 这里保持同样语义（区分大小写、不按词边界）。
/// </para>
/// </summary>
public static class OverlapPatternMatcher
{
    /// <summary>
    /// 按旧版 readOvlPattern 的方式切分：把所有空白（含换行/Tab）压成空格后按空白切，
    /// 丢弃空 token。返回值顺序与原文件一致。
    /// </summary>
    public static IReadOnlyList<string> ParseTokens(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return [];
        }

        var tokens = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return tokens.Length == 0 ? [] : tokens;
    }

    /// <summary>
    /// 读取 <c>estimate-ovlPattern.txt</c>。该文件是 Shift-JIS（CP932），
    /// 但也允许用户另存为 UTF-8：先按严格 UTF-8 解，失败再按 CP932。
    /// </summary>
    public static IReadOnlyList<string> Load(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        var bytes = File.ReadAllBytes(path);
        string text;
        try
        {
            text = OtoEncodings.Utf8Strict.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            text = OtoEncodings.ShiftJis.GetString(bytes);
        }

        return ParseTokens(text);
    }

    /// <summary>
    /// 解析成“前缀 → mora”表。旧版的表就是一组前缀，值取自身；
    /// 用字典便于调用方按前缀查 mora（例如日志/诊断）。
    /// </summary>
    public static IReadOnlyDictionary<string, string> ParseTable(string? text)
    {
        var table = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var token in ParseTokens(text))
        {
            table.TryAdd(token, token);
        }

        return table;
    }

    /// <summary>文件名（或别名）是否以表中的某个 mora 开头（旧版 <c>string first == 0</c>）。</summary>
    public static bool IsTarget(string? fileNameOrAlias, IReadOnlyList<string>? patterns)
    {
        if (string.IsNullOrEmpty(fileNameOrAlias) || patterns is null || patterns.Count == 0)
        {
            return false;
        }

        foreach (var pattern in patterns)
        {
            if (!string.IsNullOrEmpty(pattern) &&
                fileNameOrAlias.StartsWith(pattern, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>同 <see cref="IsTarget"/>，并返回命中的前缀（旧版取第一个命中的项）。</summary>
    public static bool TryMatchPrefix(string? fileNameOrAlias, IReadOnlyList<string>? patterns, out string matched)
    {
        matched = string.Empty;
        if (string.IsNullOrEmpty(fileNameOrAlias) || patterns is null)
        {
            return false;
        }

        foreach (var pattern in patterns)
        {
            if (!string.IsNullOrEmpty(pattern) &&
                fileNameOrAlias.StartsWith(pattern, StringComparison.Ordinal))
            {
                matched = pattern;
                return true;
            }
        }

        return false;
    }

    /// <summary>把 O 的推定值按旧版公式写成秒：命中时 <c>S + (P - S) * ratio</c>，否则就是 S。</summary>
    public static double ComputeOverlap(
        double s,
        double preUtterance,
        string? fileNameOrAlias,
        IReadOnlyList<string>? patterns,
        double ratio)
        => IsTarget(fileNameOrAlias, patterns) && preUtterance > s
            ? ((preUtterance - s) * ratio) + s
            : s;
}
