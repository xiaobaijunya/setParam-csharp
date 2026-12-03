using System.Text;
using System.Text.RegularExpressions;

namespace SetParam.Core.Oto;

/// <summary>
/// 旧版 <c>parseOtomei</c> / <c>doTransAlias</c> 的纯函数部分。
/// %m = 音名、%s = 后缀、%a = 当前别名（可先删前后 N 字）、%f = 文件名、%r = 重复序号。
/// </summary>
public static partial class AliasTools
{
    [GeneratedRegex(@"^([^ ]+ )(.+)$")]
    private static partial Regex VcvPrefix();

    [GeneratedRegex(@"^[\-'*a-zA-Z]+$")]
    private static partial Regex LatinChar();

    public static bool IsKana(char c)
        => c is >= '\u3040' and <= '\u309F' or >= '\u30A0' and <= '\u30FF';

    /// <summary>旧版 parseOtomei：拆出音名与后缀。</summary>
    public static (string Otomei, string Suffix) ParseOtomei(string value, bool fromFileName = false)
    {
        var text = (value ?? string.Empty).Trim();
        if (fromFileName)
        {
            var slash = text.LastIndexOfAny(['/', '\\']);
            if (slash >= 0)
            {
                text = text[(slash + 1)..];
            }
        }

        var otomei = string.Empty;
        var match = VcvPrefix().Match(text);
        if (match.Success)
        {
            otomei = match.Groups[1].Value;
            text = match.Groups[2].Value;
        }

        var index = 0;
        if (text.Length > 0 && text[0] != '_' && IsKana(text[0]))
        {
            while (index < text.Length)
            {
                var c = text[index];
                if (c == '_' || !IsKana(c))
                {
                    break;
                }

                otomei += c;
                index++;
            }
        }
        else
        {
            while (index < text.Length)
            {
                var c = text[index];
                if (c == '_' || !LatinChar().IsMatch(c.ToString()))
                {
                    break;
                }

                otomei += c;
                index++;
            }
        }

        var suffix = index < text.Length ? text[index..] : string.Empty;
        return (otomei, suffix);
    }

    /// <summary>旧版 readUstFile 的别名匹配：完全一致，或前缀一致且后一个字符不是假名。</summary>
    public static bool MatchesLyric(string lyric, string alias)
    {
        if (string.IsNullOrEmpty(lyric) || string.IsNullOrEmpty(alias) ||
            !alias.StartsWith(lyric, StringComparison.Ordinal))
        {
            return false;
        }

        return lyric.Length == alias.Length || !IsKana(alias[lyric.Length]);
    }

    /// <summary>按规则生成新别名（尚未处理 %r 去重）。</summary>
    public static string ApplyRule(string rule, OtoEntry entry, int deletePrefix, int deleteSuffix)
    {
        var result = rule ?? string.Empty;
        if (result.Length == 0)
        {
            return entry.Alias;
        }

        if (result.Contains("%m", StringComparison.Ordinal) || result.Contains("%s", StringComparison.Ordinal))
        {
            var (otomei, suffix) = string.IsNullOrEmpty(entry.Alias)
                ? ParseOtomei(entry.FileName, fromFileName: true)
                : ParseOtomei(entry.Alias);
            result = result.Replace("%m", otomei).Replace("%s", suffix);
        }

        result = result.Replace("%f", entry.FileId);

        if (!string.IsNullOrEmpty(entry.Alias))
        {
            var alias = entry.Alias;
            if (deletePrefix > 0)
            {
                alias = alias.Length <= deletePrefix ? string.Empty : alias[deletePrefix..];
            }

            if (deleteSuffix > 0)
            {
                alias = alias.Length <= deleteSuffix ? string.Empty : alias[..^deleteSuffix];
            }

            result = result.Replace("%a", alias);
        }
        else
        {
            result = result.Replace("%a", string.Empty);
        }

        return result;
    }

    /// <summary>
    /// 处理 %r：同一“音名（或文件名）”第 1 个不加序号、第 2 个起加 2,3...；
    /// aliasMax&gt;0 时超过上限的条目返回 false（旧版会删除这些行）。
    /// </summary>
    public static bool TryResolveSerial(
        string alias,
        string fileId,
        int aliasMax,
        Dictionary<string, int> counts,
        out string resolved)
    {
        var source = string.IsNullOrEmpty(alias) ? fileId : alias;
        counts.TryGetValue(source, out var count);
        count++;
        counts[source] = count;

        if (count <= 1)
        {
            resolved = alias.Replace("%r", string.Empty);
            return true;
        }

        if (aliasMax <= 0 || count <= aliasMax)
        {
            resolved = alias.Replace("%r", count.ToString());
            return true;
        }

        resolved = alias;
        return false;
    }
}
