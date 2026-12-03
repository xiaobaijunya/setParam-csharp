namespace SetParam.Core.Settings;

/// <summary>
/// 「设置 → 编辑」的数据模型（T5/T3 骨架）。
/// </summary>
public sealed class EditingSettings
{
    /// <summary>
    /// 整数毫秒模式：拖动参数线 / 表格输入时把数值取整到 1 ms。
    /// 默认关闭，沿用旧版 millisecond + 3 位小数的精度。
    /// </summary>
    public bool IntegerMilliseconds { get; set; }
}
