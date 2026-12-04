using System.Globalization;

namespace SetParam.Core.Oto;

/// <summary>
/// oto.ini 里的一个参数值（S/C/E/P/O）。
/// 设计要点：<b>保留读取时的原始文本</b>。
/// 旧版把空字段规范成 0、把数字转成 Tcl 数字对象，保存时无法逐字节还原；
/// 新版只有在值被编辑后才重新格式化，未编辑的值原样写回（HANDOFF §8.4 字节级兼容）。
/// </summary>
public readonly record struct OtoValue
{
    /// <summary>原始文本（可能为空串）。编辑过的值由 <see cref="FromValue"/> 生成。</summary>
    public string Raw { get; }

    /// <summary>数值形式（毫秒）。空串或无法解析时为 0，与旧版“空栏按 0 处理”一致。</summary>
    public double Value { get; }

    public bool IsEmpty => Raw.Length == 0;

    public OtoValue(string? raw)
    {
        Raw = raw ?? string.Empty;
        Value = ParseValue(Raw);
    }

    private OtoValue(string raw, double value)
    {
        Raw = raw;
        Value = value;
    }

    /// <summary>空值：原样保留空串（旧版读入后会写成 0，这里为了往返一致不做规范化）。</summary>
    public static OtoValue Empty { get; } = new(string.Empty);

    /// <summary>数值 0，原始文本为 "0"。</summary>
    public static OtoValue Zero { get; } = new("0", 0d);

    /// <summary>
    /// 由数值创建。使用不变文化、最多 3 位小数（参数单位是毫秒，旧版 cut3 精度）。
    /// 注意：调用方若需要旧版 cut3 语义，先调用 <see cref="OtoMath.Cut3"/>。
    /// </summary>
    public static OtoValue FromValue(double value)
    {
        if (value == 0d)
        {
            return Zero;
        }

        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "oto 参数必须是有限数值。");
        }

        // 旧版 sec2u 先算 cut3（向 0 截断到 3 位小数）再转成文本，
        // 这里保持同样的截断语义，避免 "0.###" 的四舍五入多进 0.001。
        var cut = OtoMath.Cut3(value);
        if (cut == 0d)
        {
            return Zero;
        }

        var text = cut.ToString("0.###", CultureInfo.InvariantCulture);
        return new OtoValue(text, cut);
    }

    /// <summary>原始文本（未编辑时与输入完全一致）。</summary>
    public override string ToString() => Raw;

    private static double ParseValue(string raw)
    {
        // 旧版 paramU 里可能是 "-"、空串等非数字占位；数值运算时按 0 处理，但文本要保留。
        return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? value
            : 0d;
    }
}
