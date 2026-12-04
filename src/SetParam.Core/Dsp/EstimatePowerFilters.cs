namespace SetParam.Core.Dsp;

/// <summary>旧版 Estimator 的功率预处理滤波种类（对应 tools 里的 sox fir 系数）。</summary>
public enum PowerFilterKind
{
    None,
    HighPass,
    LowPass,
}

/// <summary>
/// 旧版 <c>estimate(hpfPattern)</c> / <c>estimate(lpfPattern)</c>（globalVar.tcl:338-339）：
/// 按文件名的**第一个字符**（mora0）与列表精确匹配，LPF 优先于 HPF。
/// 命中后对整段 wav 做 FIR，再用滤波结果重算功率来定 P。
/// </summary>
public static class EstimatePowerFilters
{
    /// <summary>旧版默认 HPF 列表（が/な/ば/ま/や/ら 行 + 罗马字首字母）。</summary>
    public static IReadOnlyList<string> DefaultHighPassPatterns { get; } =
    [
        "が", "ぎ", "ぐ", "げ", "ご", "な", "に", "ぬ", "ね", "の",
        "ば", "び", "ぶ", "べ", "ぼ", "ヴ", "ま", "み", "む", "め", "も",
        "や", "ゆ", "よ", "ら", "り", "る", "れ", "ろ",
        "g", "n", "b", "v", "m", "y", "r",
    ];

    /// <summary>旧版默认 LPF 列表（ざ/だ 行 + 罗马字首字母）。</summary>
    public static IReadOnlyList<string> DefaultLowPassPatterns { get; } =
    [
        "ざ", "じ", "ず", "ぜ", "ぞ", "だ", "ぢ", "づ", "で", "ど",
        "z", "j", "d",
    ];

    /// <summary>取旧版 <c>string range $fid 0 0</c> 的第一个字符。</summary>
    public static string FirstMora(string? fileNameOrAlias)
        => string.IsNullOrEmpty(fileNameOrAlias) ? string.Empty : fileNameOrAlias[..1];

    /// <summary>
    /// 按旧版顺序选择滤波：LPF 命中优先，其次 HPF；都不命中返回 <see cref="PowerFilterKind.None"/>。
    /// 两个列表为 null/空时等价于旧版“空列表 = 不滤波”。
    /// </summary>
    public static PowerFilterKind Select(
        string? fileNameOrAlias,
        IReadOnlyList<string>? lowPassPatterns,
        IReadOnlyList<string>? highPassPatterns)
    {
        var mora = FirstMora(fileNameOrAlias);
        if (Contains(lowPassPatterns, mora))
        {
            return PowerFilterKind.LowPass;
        }

        if (Contains(highPassPatterns, mora))
        {
            return PowerFilterKind.HighPass;
        }

        return PowerFilterKind.None;
    }

    private static bool Contains(IReadOnlyList<string>? patterns, string mora)
    {
        if (patterns is null || mora.Length == 0)
        {
            return false;
        }

        foreach (var pattern in patterns)
        {
            if (string.Equals(pattern, mora, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
