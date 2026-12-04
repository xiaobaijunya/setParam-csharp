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
}
