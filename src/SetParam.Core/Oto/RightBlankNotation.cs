namespace SetParam.Core.Oto;

/// <summary>
/// 右空白（E）的记法：正数=从文件末尾算，负数=从左空白（S）算。
/// <para>
/// 编辑操作（拖动参数线、发声时序模式点击、F9 裁切）写回 E 时必须**跟随条目当前已有的记法**，
/// 不能只用菜单里的全局开关 —— 否则打开一份负记法的 oto 后随手拖一下，右空白就从 -150 变成 950，
/// 视觉上右边界会跳到文件末尾一侧。
/// </para>
/// </summary>
public static class RightBlankNotation
{
    /// <summary>
    /// 单个条目：E 有值且不为 0 时跟随它自己的符号；空值或 0 无法判断记法，回退到 <paramref name="fallbackPositive"/>。
    /// </summary>
    public static bool ShouldWritePositive(bool hasValue, double currentValue, bool fallbackPositive)
        => hasValue && currentValue != 0 ? currentValue > 0 : fallbackPositive;

    /// <summary>
    /// 整份 oto：所有非零 E 同号时返回该记法（true=正），混合正负或全部为空/0 时返回 <c>null</c>（保持现状）。
    /// </summary>
    public static bool? Detect(IEnumerable<double> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        bool? positive = null;
        foreach (var value in values)
        {
            if (value == 0)
            {
                continue;
            }

            var isPositive = value > 0;
            if (positive is null)
            {
                positive = isPositive;
            }
            else if (positive != isPositive)
            {
                return null;
            }
        }

        return positive;
    }

    /// <summary>
    /// 把绝对右边界 <paramref name="eSeconds"/> 编码成写回 oto 的 E（毫秒）。
    /// <list type="bullet">
    /// <item>正记法：<c>round(wavMs) - eMs</c>（距文件末尾）。</item>
    /// <item>负记法：<c>sMs - eMs</c>（相对 S），并且结果必须 <c>&lt;= 0</c>：
    /// 若 S 已被拖到右边界右侧（差值为正），把 E 夹到 0（右边界贴住 S），
    /// <b>绝不能因为一次拖动把记法翻成正数</b>，否则下一次读回会把 E 当“距末尾”，
    /// 画布右边界直接跳到文件另一头。</item>
    /// </list>
    /// <paramref name="integerMilliseconds"/> 为 true 时所有中间量先四舍五入到整数毫秒（AwayFromZero），
    /// 与“整数毫秒模式”下 UI 的取整保持一致。
    /// </summary>
    public static double EncodeWrite(
        double sSeconds,
        double eSeconds,
        double wavSeconds,
        bool positiveNotation,
        bool integerMilliseconds)
    {
        double sMs;
        double eMs;
        double wavMs;
        if (integerMilliseconds)
        {
            sMs = Math.Round(sSeconds * 1000d, MidpointRounding.AwayFromZero);
            eMs = Math.Round(eSeconds * 1000d, MidpointRounding.AwayFromZero);
            wavMs = Math.Round(wavSeconds * 1000d, MidpointRounding.AwayFromZero);
        }
        else
        {
            sMs = sSeconds * 1000d;
            eMs = eSeconds * 1000d;
            wavMs = wavSeconds * 1000d;
        }

        if (positiveNotation)
        {
            return wavMs - eMs;
        }

        // 负记法下 E = S - Eabs，恒 <= 0 才代表“相对 S 的右空白”。
        var encoded = sMs - eMs;
        return encoded > 0 ? 0d : encoded;
    }

    /// <summary>
    /// <see cref="EncodeWrite"/> 的逆运算：把 oto 里存储的 E（毫秒）还原成绝对右边界（秒）。
    /// 正记法 <c>wav - E</c>；负记法 <c>S - E</c>（E&lt;=0，所以结果 &gt;= S）。
    /// </summary>
    public static double DecodeWrite(
        double encodedMilliseconds,
        double sSeconds,
        double wavSeconds,
        bool positiveNotation)
        => positiveNotation
            ? wavSeconds - (encodedMilliseconds / 1000d)
            : sSeconds - (encodedMilliseconds / 1000d);
}
