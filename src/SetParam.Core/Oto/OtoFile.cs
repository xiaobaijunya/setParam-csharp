using System.Text;

namespace SetParam.Core.Oto;

/// <summary>
/// oto.ini 文件：解析、序列化、读写。
///
/// 格式（旧版 <c>readParamFile</c> 6907 / <c>saveParamFile</c> 7240）：
/// <code>文件名=别名,S,C,E,P,O</code>
/// 旧版按 <c>=</c> 和 <c>,</c> 一起切分，只有恰好 7 段的行才有效；本类保持一致。
///
/// 与旧版的刻意差异（为了字节级往返，见 HANDOFF §8.4）：
/// 1. 空数字字段保留为空串，不写成 0；
/// 2. 保留原文件的换行符（CRLF/LF/CR）与末尾是否有换行；
/// 3. 保留 UTF-8 BOM 的有无。
/// 旧版保存时会重建整个文件，以上三点都会丢失。
/// </summary>
public sealed class OtoFile
{
    private static readonly byte[] Utf8Bom = [0xEF, 0xBB, 0xBF];
    private static readonly byte[] Utf16LeBom = [0xFF, 0xFE];
    private static readonly byte[] Utf16BeBom = [0xFE, 0xFF];
    private static readonly byte[] Utf32LeBom = [0xFF, 0xFE, 0x00, 0x00];

    private readonly List<string> _warnings = [];

    public OtoFile()
    {
    }

    /// <summary>数据行（顺序即文件顺序）。</summary>
    public List<OtoEntry> Entries { get; } = [];

    /// <summary>写回时使用的编码。读取时由调用方指定，BOM 会覆盖它。</summary>
    public Encoding Encoding { get; set; } = OtoEncodings.Utf8;

    /// <summary>写回时是否输出 BOM。</summary>
    public bool HasBom { get; set; }

    /// <summary>写回时使用的换行符（默认 LF；读取时取文件实际值）。</summary>
    public string NewLine { get; set; } = "\n";

    /// <summary>原文件末尾是否有换行。旧版总是写换行，这里为了往返一致保留实际状态。</summary>
    public bool EndsWithNewLine { get; set; } = true;

    /// <summary>读取时被跳过的行（字段数不为 7、空行等），用于诊断；保存时不会写回。</summary>
    public IReadOnlyList<string> Warnings => _warnings;

    /// <summary>
    /// 追加一条诊断/警告。供 <see cref="OpenUtau.VoicebankLayout.LoadAll"/> 记录
    /// “目录里有 wav、oto.ini 里没有对应行”的旧版 <c>readParamFile,errMsg2</c> 情形。
    /// </summary>
    public void AddWarning(string message)
    {
        ArgumentException.ThrowIfNullOrEmpty(message);
        _warnings.Add(message);
    }

    /// <summary>最近一次读取/保存的文件路径。</summary>
    public string? SourcePath { get; set; }

    /// <summary>
    /// 可选的 <c>#Charset:xxx</c> 头（OpenUtau 扩展，允许 oto.ini 自己声明编码）。
    /// 读取时原样保留，保存时写回第一行，避免字节级往返丢内容。
    /// </summary>
    public string? CharsetDirective { get; set; }

    /// <summary>
    /// 读取 oto.ini。<paramref name="encoding"/> 是检测结果；
    /// 若文件带 BOM，BOM 优先（UTF-8/UTF-16/UTF-32）。
    /// <paramref name="skipMissingWav"/> 对应旧版 <c>readParamFile</c>（proc-setParam.tcl:6980）：
    /// wav 不存在的行不注册（默认关闭，保持读取即完整往返的兼容行为；旧版调用方
    /// <see cref="OpenUtau.VoicebankLayout.LoadAll"/> 默认传 true）。
    /// 跳过的行会记入 <see cref="Warnings"/>；注释文件在过滤之后才读取，行号与保留的行对齐。
    /// </summary>
    public static OtoFile Load(
        string path,
        Encoding encoding,
        bool loadComments = true,
        bool skipMissingWav = false)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(encoding);

        var bytes = File.ReadAllBytes(path);
        var file = Parse(bytes, encoding);
        file.SourcePath = path;

        if (skipMissingWav)
        {
            file.RemoveEntriesWithMissingWav(Path.GetDirectoryName(path));
        }

        if (loadComments)
        {
            file.LoadComments(path);
        }

        return file;
    }

    /// <summary>
    /// 为目录中有 wav、但 oto.ini 里没有对应行的文件补空参数行。
    /// 对应旧版 <c>readParamFile</c> 的 <c>v(recList)</c> 剩余分支（proc-setParam.tcl:7059-7101）：
    /// 文件名取 <paramref name="fileNames"/>，别名与 S/C/E/P/O 都为空（写回为 <c>,0,0,0,0,0</c>，
    /// 与旧版先设 0、再由 <c>paramU2paramS</c> 补 E 之前的状态一致）。
    /// 已存在同名条目（忽略大小写）或列表内重复的名字会跳过。
    /// </summary>
    /// <param name="directory">wav 所在目录；只用于把纯 fid 补成 <c>.wav</c> 文件名并保持签名与旧版 saveDir 语义一致。</param>
    /// <param name="fileNames">wav 文件名（可带或不带 <c>.wav</c>；纯 fid 会自动补扩展名）。</param>
    /// <returns>实际新增的行数。</returns>
    public int AddMissingWavEntries(string directory, IEnumerable<string> fileNames)
    {
        ArgumentNullException.ThrowIfNull(fileNames);

        var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in Entries)
        {
            existing.Add(entry.FileName);
        }

        var added = 0;
        foreach (var name in fileNames)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            var fileName = name.Trim();
            if (!fileName.EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
            {
                fileName += ".wav";
            }

            // directory 保留在签名里以对应旧版“$v(saveDir)/$fname”的调用契约，
            // 也便于调用方在写入前做存在性检查。
            if (!existing.Add(fileName))
            {
                continue;
            }

            Entries.Add(new OtoEntry(
                fileName,
                string.Empty,
                OtoValue.Empty,
                OtoValue.Empty,
                OtoValue.Empty,
                OtoValue.Empty,
                OtoValue.Empty));
            added++;
        }

        return added;
    }

    /// <summary>就地删除 wav 文件不存在的条目（旧版 readParamFile 的行为），并记录 warning。</summary>
    private void RemoveEntriesWithMissingWav(string? directory)
    {
        var kept = new List<OtoEntry>(Entries.Count);
        for (var i = 0; i < Entries.Count; i++)
        {
            var entry = Entries[i];
            var fullPath = string.IsNullOrEmpty(directory)
                ? entry.FileName
                : Path.Combine(directory, entry.FileName);
            if (string.IsNullOrEmpty(entry.FileName) || !File.Exists(fullPath))
            {
                _warnings.Add($"第 {i + 1} 个条目的 wav 不存在，已跳过：{entry.FileName}");
                continue;
            }

            kept.Add(entry);
        }

        if (kept.Count != Entries.Count)
        {
            Entries.Clear();
            Entries.AddRange(kept);
        }
    }

    /// <summary>从字节解析；不读取 comment 文件。</summary>
    public static OtoFile Parse(ReadOnlySpan<byte> bytes, Encoding encoding)
    {
        ArgumentNullException.ThrowIfNull(encoding);

        var (text, effectiveEncoding, hasBom) = Decode(bytes, encoding);

        var file = new OtoFile
        {
            Encoding = effectiveEncoding,
            HasBom = hasBom,
            NewLine = DetectNewLine(text),
            EndsWithNewLine = text.Length > 0 && (text[^1] == '\n' || text[^1] == '\r'),
        };

        var lines = SplitLines(text);
        var startLine = 0;
        if (lines.Count > 0 && lines[0].TrimStart().StartsWith("#Charset:", StringComparison.OrdinalIgnoreCase))
        {
            file.CharsetDirective = lines[0];
            startLine = 1;
        }

        for (var i = startLine; i < lines.Count; i++)
        {
            var line = lines[i];
            var parts = line.Split(['=', ','], StringSplitOptions.None);
            if (parts.Length != 7)
            {
                file._warnings.Add($"第 {i + 1} 行字段数为 {parts.Length}（应为 7），已跳过：{TruncateForWarning(line)}");
                continue;
            }

            file.Entries.Add(new OtoEntry(
                parts[0],
                parts[1],
                new OtoValue(parts[2]),
                new OtoValue(parts[3]),
                new OtoValue(parts[4]),
                new OtoValue(parts[5]),
                new OtoValue(parts[6])));
        }

        return file;
    }

    /// <summary>序列化成文本（含行尾）。</summary>
    public string ToText()
    {
        var sb = new StringBuilder();
        if (CharsetDirective is not null)
        {
            sb.Append(CharsetDirective);
        }

        for (var i = 0; i < Entries.Count; i++)
        {
            if (sb.Length > 0)
            {
                sb.Append(NewLine);
            }

            sb.Append(Entries[i].ToLine());
        }

        if (sb.Length > 0 && EndsWithNewLine)
        {
            sb.Append(NewLine);
        }

        return sb.ToString();
    }

    /// <summary>按读取时的编码/BOM/换行序列化成字节。</summary>
    public byte[] ToBytes()
    {
        var body = Encoding.GetBytes(ToText());
        if (!HasBom)
        {
            return body;
        }

        var preamble = GetBomBytes(Encoding);
        if (preamble.Length == 0)
        {
            return body;
        }

        var result = new byte[preamble.Length + body.Length];
        preamble.CopyTo(result, 0);
        body.CopyTo(result, preamble.Length);
        return result;
    }

    /// <summary>保存 oto.ini（默认同时保存同名 comment 文件）。</summary>
    public void Save(string path, bool writeComments = true)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);

        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        // 先写 .tmp 再原子替换，避免写一半崩溃把 oto.ini 写坏。
        var temp = path + ".tmp";
        File.WriteAllBytes(temp, ToBytes());
        File.Move(temp, path, overwrite: true);
        SourcePath = path;
        if (writeComments)
        {
            SaveComments(path);
        }
    }

    /// <summary>与 oto.ini 同目录、同编码的注释文件路径：<c>oto.ini → oto-comment.txt</c>。</summary>
    public static string GetCommentPath(string otoPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(otoPath);
        var dir = Path.GetDirectoryName(otoPath);
        var root = Path.GetFileNameWithoutExtension(otoPath);
        var name = root + "-comment.txt";
        return string.IsNullOrEmpty(dir) ? name : Path.Combine(dir, name);
    }

    /// <summary>
    /// 读取注释文件。旧版按行号对齐（<c>readCommentFile</c>，saveParamFile 后调用），
    /// 行数不足时缺的行留空，多出的行忽略。
    /// </summary>
    public void LoadComments(string otoPath)
    {
        var commentPath = GetCommentPath(otoPath);
        if (!File.Exists(commentPath))
        {
            return;
        }

        var bytes = File.ReadAllBytes(commentPath);
        var (text, _, _) = Decode(bytes, Encoding);
        var lines = SplitLines(text);

        for (var i = 0; i < Entries.Count && i < lines.Count; i++)
        {
            Entries[i].Comment = lines[i];
        }
    }

    /// <summary>
    /// 保存注释文件。旧版行为（saveCommentFile 7316）：
    /// 有任何注释或文件已存在时才写；每行一个注释，末尾带换行。
    /// </summary>
    public void SaveComments(string otoPath)
    {
        var commentPath = GetCommentPath(otoPath);
        var hasComment = Entries.Exists(e => e.Comment.Length > 0);
        if (!hasComment && !File.Exists(commentPath))
        {
            return;
        }

        var sb = new StringBuilder();
        foreach (var entry in Entries)
        {
            sb.Append(entry.Comment).Append(NewLine);
        }

        var dir = Path.GetDirectoryName(commentPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        File.WriteAllBytes(commentPath, Encoding.GetBytes(sb.ToString()));
    }

    /// <summary>
    /// 取编码对应的 BOM 字节。不能直接用 Encoding.GetPreamble()：
    /// 读取 BOM 时为了不在正文里重复 BOM，换用的是 <c>UTF8Encoding(false)</c>，它的 Preamble 是空数组。
    /// </summary>
    private static byte[] GetBomBytes(Encoding encoding) => encoding.CodePage switch
    {
        65001 => Utf8Bom,
        1200 => Utf16LeBom,
        1201 => Utf16BeBom,
        12000 => Utf32LeBom,
        _ => encoding.GetPreamble(),
    };

    private static (string Text, Encoding Encoding, bool HasBom) Decode(ReadOnlySpan<byte> bytes, Encoding encoding)
    {
        if (bytes.StartsWith(Utf8Bom))
        {
            var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
            return (utf8.GetString(bytes[Utf8Bom.Length..]), utf8, true);
        }

        if (bytes.StartsWith(Utf32LeBom))
        {
            return (Encoding.UTF32.GetString(bytes[Utf32LeBom.Length..]), Encoding.UTF32, true);
        }

        if (bytes.StartsWith(Utf16LeBom))
        {
            return (Encoding.Unicode.GetString(bytes[Utf16LeBom.Length..]), Encoding.Unicode, true);
        }

        if (bytes.StartsWith(Utf16BeBom))
        {
            return (Encoding.BigEndianUnicode.GetString(bytes[Utf16BeBom.Length..]), Encoding.BigEndianUnicode, true);
        }

        return (encoding.GetString(bytes), encoding, false);
    }

    private static string DetectNewLine(string text)
    {
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\n')
            {
                return i > 0 && text[i - 1] == '\r' ? "\r\n" : "\n";
            }

            if (c == '\r')
            {
                return i + 1 < text.Length && text[i + 1] == '\n' ? "\r\n" : "\r";
            }
        }

        return "\n";
    }

    private static List<string> SplitLines(string text)
    {
        var lines = new List<string>();
        var start = 0;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c != '\r' && c != '\n')
            {
                continue;
            }

            lines.Add(text[start..i]);
            if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
            {
                i++;
            }

            start = i + 1;
        }

        if (start < text.Length)
        {
            lines.Add(text[start..]);
        }

        return lines;
    }

    private static string TruncateForWarning(string line)
        => line.Length <= 80 ? line : line[..80] + "…";
}
