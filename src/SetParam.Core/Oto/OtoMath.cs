namespace SetParam.Core.Oto;

/// <summary>旧版 Tcl 数值工具函数。</summary>
public static class OtoMath
{
    /// <summary>
    /// 旧版 <c>cut3</c>（<c>source_proc-setParam.tcl:8307</c>）：
    /// <c>int(val * 1000) / 1000.0</c>。Tcl 的 int() 向 0 截断，不是向下取整，
    /// 所以负数的结果与 Math.Floor 不同（-1.2345 → -1.234）。
    /// </summary>
    public static double Cut3(double value) => Math.Truncate(value * 1000d) / 1000d;
}
