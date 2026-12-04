namespace SetParam.Core.Dsp;

/// <summary>
/// F0 面板显示范围的纯逻辑（旧版 <c>f0(showMax)/f0(showMin)</c> 与自适应范围）。
/// 抽到 Core 以便单元测试；<c>ParamCanvas.DrawF0</c> 直接复用。
/// </summary>
public static class F0Display
{
    /// <summary>
    /// 计算显示范围（Hz）。
    /// <paramref name="fixRange"/> 为 true 时使用设置里的固定上下限；
    /// 为 false 时按实际 F0 数据的 min/max 自适应，并各留 10% 余量。
    /// 数据为空或全部无声时回退到固定范围。
    /// </summary>
    public static (double Min, double Max) ComputeRange(
        IReadOnlyList<double> values,
        double fixedMin,
        double fixedMax,
        bool fixRange)
    {
        ArgumentNullException.ThrowIfNull(values);
        var fixedLow = Math.Max(fixedMin, 20);
        var fixedHigh = Math.Max(fixedMax, fixedLow + 1);
        if (fixRange)
        {
            return (fixedLow, fixedHigh);
        }

        var min = double.MaxValue;
        var max = 0d;
        foreach (var hz in values)
        {
            if (hz <= 0 || double.IsNaN(hz) || double.IsInfinity(hz))
            {
                continue;
            }

            min = Math.Min(min, hz);
            max = Math.Max(max, hz);
        }

        if (max <= 0 || min > max)
        {
            return (fixedLow, fixedHigh);
        }

        var margin = (max - min) * 0.1;
        if (margin <= 0)
        {
            margin = Math.Max(max * 0.1, 1);
        }

        return (Math.Max(min - margin, 20), max + margin);
    }

    /// <summary>
    /// 半音横线颜色：黑键用 0x80 透明度，白键用不透明；RGB 取自设置里的 ToneLineColor。
    /// 返回 0xAARRGGBB。
    /// </summary>
    public static uint ToneLineArgb(uint rgb, bool blackKey)
        => ((blackKey ? 0x80u : 0xFFu) << 24) | (rgb & 0x00FFFFFFu);
}
