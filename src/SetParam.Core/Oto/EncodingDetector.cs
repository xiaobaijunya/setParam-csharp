using System.Globalization;
using System.Text;

namespace SetParam.Core.Oto;

/// <summary>一次编码检测的结果，供状态栏显示与手动覆盖使用（HANDOFF §8.2 / §8.3）。</summary>
public sealed record EncodingDetectionResult
{
    /// <summary>用于读取文件的编码（不带 BOM 的实例；BOM 由 <see cref="HasBom"/> 单独表示）。</summary>
    public required Encoding Encoding { get; init; }

    /// <summary>显示名，例如 <c>Shift-JIS</c>、<c>UTF-8 (BOM)</c>。</summary>
    public required string DisplayName { get; init; }

    public required int CodePage { get; init; }

    /// <summary>文件是否带 BOM（保存时是否写回）。</summary>
    public bool HasBom { get; init; }

    /// <summary>是否是“所有候选都失败后回退到默认编码”。</summary>
    public bool IsFallback { get; init; }

    /// <summary>评分（越高越可信；BOM/UTF-8 直接判定时为 0）。</summary>
    public double Score { get; init; }

    /// <summary>判定理由（中文，可直接放状态栏提示）。</summary>
    public string Reason { get; init; } = string.Empty;
}

/// <summary>
/// oto.ini 编码自动检测（HANDOFF §8.2）。
///
/// 顺序：
/// 1. BOM（UTF-8 / UTF-16 LE/BE / UTF-32 LE）→ 直接采用；
/// 2. 严格 UTF-8（<see cref="UTF8Encoding"/> + 异常回退）→ 通过即 UTF-8；
/// 3. 对 CP932 / GBK 做严格解码，按“字符可信度”评分（见 <see cref="ScoreText"/>）；
///    同分时优先 Shift-JIS（与 §8.2 的顺序一致）；
/// 4. 全部失败 → 用户设置的默认编码（<paramref name="fallbackCodePage"/>）。
///
/// 为什么不能只看“能否解码”：真实声库里大量 Shift-JIS 文件也能被 GBK 严格解码，
/// 反过来也一样（358 个样本中 133 个同时通过 CP932 与 GBK）。所以必须看解出来的字符：
/// - 正确解码会得到假名（+3）或常用汉字（+1）；
/// - 用 CP932 解 GBK 中文时会出现大量半角片假名（−3）。
///
/// 注意：不自动检测 EUC-JP / Big5。它们与 GBK 的假名/汉字区段重叠，纯字节统计无法可靠区分，
/// 强行判断只会制造误判；这两种编码在设置里手动指定即可（HANDOFF §8.1 的“支持”指可读写）。
/// </summary>
public static class EncodingDetector
{
    private sealed record Candidate(int CodePage, string DisplayName, Encoding StrictEncoding, double Prior);

    // 候选顺序即同分优先级。
    private static readonly Candidate[] Candidates =
    [
        new(OtoEncodings.ShiftJisCodePage, "Shift-JIS", Strict(OtoEncodings.ShiftJisCodePage), 0.30),
        new(OtoEncodings.GbkCodePage, "GBK", Strict(OtoEncodings.GbkCodePage), 0.20),
    ];

    private static readonly byte[] Utf8Bom = [0xEF, 0xBB, 0xBF];
    private static readonly byte[] Utf16LeBom = [0xFF, 0xFE];
    private static readonly byte[] Utf16BeBom = [0xFE, 0xFF];
    private static readonly byte[] Utf32LeBom = [0xFF, 0xFE, 0x00, 0x00];

    /// <summary>检测字节串的编码。</summary>
    /// <param name="bytes">文件内容。</param>
    /// <param name="fallbackCodePage">所有候选都失败时使用的代码页；0 表示用系统 ANSI 代码页。</param>
    public static EncodingDetectionResult Detect(ReadOnlySpan<byte> bytes, int fallbackCodePage = OtoEncodings.ShiftJisCodePage)
    {
        // 1) BOM 优先。
        if (DetectBom(bytes) is { } bom)
        {
            return bom;
        }

        // 1.5) oto.ini 自己声明的 #Charset（OpenUtau 扩展）优先于统计猜测。
        if (TryReadCharsetDirective(bytes, out var declaredEncoding, out var declaredName))
        {
            return new EncodingDetectionResult
            {
                Encoding = declaredEncoding,
                DisplayName = declaredName,
                CodePage = declaredEncoding.CodePage,
                Reason = $"oto.ini 头部声明 #Charset:{declaredName}",
            };
        }

        // 2) 严格 UTF-8。ASCII 也会走到这里。
        try
        {
            _ = OtoEncodings.Utf8Strict.GetString(bytes);
            return new EncodingDetectionResult
            {
                Encoding = OtoEncodings.Utf8,
                DisplayName = "UTF-8",
                CodePage = 65001,
                Reason = "严格 UTF-8 解码通过",
            };
        }
        catch (DecoderFallbackException)
        {
            // 继续尝试代码页。
        }

        // 3) 代码页候选评分。
        Candidate? best = null;
        var bestScore = double.NegativeInfinity;
        var bestStats = default(CharStats);
        var bestTextLength = 0;
        var failures = new List<string>(Candidates.Length);

        foreach (var candidate in Candidates)
        {
            if (!TryDecode(candidate.StrictEncoding, bytes, out var text))
            {
                failures.Add(candidate.DisplayName);
                continue;
            }

            var stats = CountChars(text);
            var score = ScoreText(stats) + candidate.Prior;
            if (score > bestScore + 1e-9)
            {
                best = candidate;
                bestScore = score;
                bestStats = stats;
                bestTextLength = text.Length;
            }
        }

        if (best is not null)
        {
            return new EncodingDetectionResult
            {
                Encoding = OtoEncodings.Get(best.CodePage),
                DisplayName = best.DisplayName,
                CodePage = best.CodePage,
                Score = bestScore,
                Reason = string.Create(
                    CultureInfo.InvariantCulture,
                    $"{best.DisplayName}：假名 {bestStats.Kana}、汉字 {bestStats.Han}、半角片假名 {bestStats.HalfWidthKana}、符号 {bestStats.Symbols}（{bestTextLength} 字符）"),
            };
        }

        // 4) 回退到用户设置的默认编码。
        var fallback = fallbackCodePage is > 0 and not 65001
            ? OtoEncodings.Get(fallbackCodePage)
            : OtoEncodings.Get(SystemAnsiCodePage());

        return new EncodingDetectionResult
        {
            Encoding = fallback,
            DisplayName = DescribeCodePage(fallback.CodePage),
            CodePage = fallback.CodePage,
            IsFallback = true,
            Reason = $"无法解码（{string.Join(" / ", failures)} 均失败），回退到默认编码",
        };
    }

    /// <summary>只检测 BOM；没有 BOM 时返回 null。固定编码设置下仍会先尊重 BOM。</summary>
    public static EncodingDetectionResult? DetectBom(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith(Utf8Bom))
        {
            return new EncodingDetectionResult
            {
                Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                DisplayName = "UTF-8 (BOM)",
                CodePage = 65001,
                HasBom = true,
                Reason = "文件带 UTF-8 BOM",
            };
        }

        if (bytes.StartsWith(Utf32LeBom))
        {
            return BomResult(Encoding.UTF32, "UTF-32 LE (BOM)", 12000);
        }

        if (bytes.StartsWith(Utf16LeBom))
        {
            return BomResult(Encoding.Unicode, "UTF-16 LE (BOM)", 1200);
        }

        if (bytes.StartsWith(Utf16BeBom))
        {
            return BomResult(Encoding.BigEndianUnicode, "UTF-16 BE (BOM)", 1201);
        }

        return null;
    }

    /// <summary>检测文件编码。</summary>
    public static EncodingDetectionResult DetectFile(string path, int fallbackCodePage = OtoEncodings.ShiftJisCodePage)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return Detect(File.ReadAllBytes(path), fallbackCodePage);
    }

    /// <summary>读取 oto.ini 首行的 <c>#Charset:xxx</c> 声明（OpenUtau 扩展）。</summary>
    private static bool TryReadCharsetDirective(ReadOnlySpan<byte> bytes, out Encoding encoding, out string displayName)
    {
        encoding = OtoEncodings.Utf8;
        displayName = string.Empty;

        var max = Math.Min(bytes.Length, 64);
        var end = 0;
        while (end < max && bytes[end] != (byte)'\r' && bytes[end] != (byte)'\n')
        {
            end++;
        }

        if (end <= 9)
        {
            return false;
        }

        var line = Encoding.ASCII.GetString(bytes[..end]).Trim();
        if (!line.StartsWith("#Charset:", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var value = line[9..].Trim();
        if (value.Length == 0)
        {
            return false;
        }

        encoding = value.ToUpperInvariant() switch
        {
            "UTF8" or "UTF-8" => OtoEncodings.Utf8,
            "SJIS" or "SHIFT_JIS" or "SHIFT-JIS" or "CP932" => OtoEncodings.ShiftJis,
            "GBK" or "CP936" => OtoEncodings.Gbk,
            _ => TryGetEncoding(value) ?? OtoEncodings.Utf8,
        };
        displayName = DescribeCodePage(encoding.CodePage);
        return true;
    }

    private static Encoding? TryGetEncoding(string name)
    {
        try
        {
            return Encoding.GetEncoding(name);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /// <summary>代码页的友好名称。</summary>
    public static string DescribeCodePage(int codePage) => codePage switch
    {
        65001 => "UTF-8",
        932 => "Shift-JIS",
        936 => "GBK",
        950 => "Big5",
        51932 => "EUC-JP",
        1200 => "UTF-16 LE",
        1201 => "UTF-16 BE",
        12000 => "UTF-32 LE",
        1252 => "CP1252",
        _ => $"CP{codePage}",
    };

    private static EncodingDetectionResult BomResult(Encoding encoding, string name, int codePage)
        => new()
        {
            Encoding = encoding,
            DisplayName = name,
            CodePage = codePage,
            HasBom = true,
            Reason = $"文件带 {name} BOM",
        };

    private static Encoding Strict(int codePage) => OtoEncodings.GetStrict(codePage);

    private static int SystemAnsiCodePage()
    {
        var codePage = CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
        return codePage > 0 ? codePage : OtoEncodings.ShiftJisCodePage;
    }

    private static bool TryDecode(Encoding encoding, ReadOnlySpan<byte> bytes, out string text)
    {
        try
        {
            text = encoding.GetString(bytes);
            return true;
        }
        catch (DecoderFallbackException)
        {
            text = string.Empty;
            return false;
        }
    }

    private readonly record struct CharStats(int Kana, int HalfWidthKana, int Han, int Symbols, int Other)
    {
        public double Weighted { get; init; }
    }

    private static CharStats CountChars(string text)
    {
        var kana = 0;
        var halfWidthKana = 0;
        var han = 0;
        var symbols = 0;
        var other = 0;
        var weighted = 0d;

        foreach (var ch in text)
        {
            if (ch < 0x80)
            {
                continue;
            }

            if (ch >= 0x3040 && ch <= 0x30FF)
            {
                kana++;
                weighted += 3.0;
            }
            else if (ch >= 0xFF61 && ch <= 0xFF9F)
            {
                halfWidthKana++;
                weighted -= 3.0;
            }
            else if (ch >= 0x4E00 && ch <= 0x9FFF)
            {
                han++;
                weighted += 1.0;
            }
            else if (ch >= 0x2190 && ch <= 0x21FF)
            {
                // ↑↓←→ 等：CVVC 别名里常见的音高/重音标记，CP932 有专用码位，
                // 用 GBK 解码会变成生僻汉字（例如 81AA=↑ 被解成“仾”）。
                symbols++;
                weighted += 1.0;
            }
            else if (ch >= 0x2500 && ch <= 0x27BF)
            {
                symbols++;
                weighted += 0.8;
            }
            else if (ch >= 0x3000 && ch <= 0x303F)
            {
                symbols++;
                weighted += 0.8;
            }
            else if (ch >= 0x2010 && ch <= 0x203F)
            {
                symbols++;
                weighted += 0.3;
            }
            else
            {
                other++;
            }
        }

        return new CharStats(kana, halfWidthKana, han, symbols, other) { Weighted = weighted };
    }

    private static double ScoreText(CharStats stats)
    {
        var n = stats.Kana + stats.HalfWidthKana + stats.Han + stats.Symbols + stats.Other;
        if (n == 0)
        {
            return 0d; // 纯 ASCII：不应走到这里（严格 UTF-8 已先判定），保留作防御。
        }

        return stats.Weighted / n;
    }
}
