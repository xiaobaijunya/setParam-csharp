namespace SetParam.Core.Oto;

/// <summary>
/// oto.ini 的一行：<c>文件名=别名,S,C,E,P,O</c>。
/// 字段顺序对应旧版 paramU 列：0 文件名 / 1 S / 2 O / 3 P / 4 C / 5 E / 6 别名 / 7 注释。
/// 注释不在 oto.ini 里，而是同目录的 <c>xxx-comment.txt</c> 按行对齐。
/// </summary>
public sealed class OtoEntry
{
    public OtoEntry()
    {
    }

    public OtoEntry(
        string fileName,
        string alias,
        OtoValue s,
        OtoValue c,
        OtoValue e,
        OtoValue p,
        OtoValue o,
        string comment = "")
    {
        FileName = fileName;
        Alias = alias;
        S = s;
        C = c;
        E = e;
        P = p;
        O = o;
        Comment = comment;
    }

    /// <summary>带扩展名的文件名，例如 <c>a.wav</c>（旧版保存时写 fid + "." + ext）。</summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>别名，可以为空串；旧版允许 "-"、空格、连音标记等原样存在。</summary>
    public string Alias { get; set; } = string.Empty;

    /// <summary>左边界（毫秒，相对文件开头）。</summary>
    public OtoValue S { get; set; }

    /// <summary>右边界（毫秒）。非负表示“距文件末尾的长度”，负数表示“距 S 的绝对位置”，见旧版 u2sec。</summary>
    public OtoValue E { get; set; }

    /// <summary>预发声（毫秒，相对 S）。</summary>
    public OtoValue P { get; set; }

    /// <summary>重叠（毫秒，相对 S；UTAU 允许负值）。</summary>
    public OtoValue C { get; set; }

    /// <summary>固定范围（毫秒，相对 S；可负）。</summary>
    public OtoValue O { get; set; }

    /// <summary>注释（来自 <c>xxx-comment.txt</c>，不写进 oto.ini）。</summary>
    public string Comment { get; set; } = string.Empty;

    /// <summary>
    /// 旧版内部使用的 fid：文件名去掉第一个 <c>.wav</c> 之后的部分
    /// （<c>readParamFile</c> 行 6977 用 <c>string first ".$v(ext)"</c>）。
    /// </summary>
    public string FileId
    {
        get
        {
            var index = FileName.IndexOf(".wav", StringComparison.OrdinalIgnoreCase);
            return index >= 0 ? FileName[..index] : FileName;
        }
    }

    /// <summary>序列化成 oto.ini 的一行（不带行尾）。</summary>
    public string ToLine()
        => string.Concat(
            FileName, "=", Alias, ",",
            S.Raw, ",", C.Raw, ",", E.Raw, ",", P.Raw, ",", O.Raw);

    public override string ToString() => ToLine();
}
