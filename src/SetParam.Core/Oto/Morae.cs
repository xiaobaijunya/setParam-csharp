using System.Text;

namespace SetParam.Core.Oto;

/// <summary>
/// 旧版 <c>getMorae</c> / <c>getVowel</c> / <c>getRenAlias</c> 的移植。
/// 用于 VCV 自动生成：把 wav 文件名拆成 mora，再生成 "前母音 + 空格 + 当前 mora" 的别名。
/// </summary>
public static class Morae
{
    /// <summary>
    /// 旧版 <c>isMora</c> 的 notMora 列表：只含拗音/促音等小字，<b>不含</b>长音符 'ー'。
    /// 'ー' 在旧版里是独立的一 mora（<c>source_proc-setParam.tcl:3940</c>）。
    /// </summary>
    private static readonly HashSet<char> SmallKana =
    [
        'ぁ', 'ぃ', 'ぅ', 'ぇ', 'ぉ', 'ゃ', 'ゅ', 'ょ', 'っ', 'ゎ', 'ゕ', 'ゖ',
        'ァ', 'ィ', 'ゥ', 'ェ', 'ォ', 'ャ', 'ュ', 'ョ', 'ッ', 'ヮ', 'ヵ', 'ヶ',
    ];

    /// <summary>
    /// <paramref name="underScoreMode"/>：0=忽略下划线，1=下划线是 mora 分隔符（但保留为休止），
    /// 2=下划线是分隔符。
    /// </summary>
    public static IReadOnlyList<string> Parse(string fileName, int underScoreMode = 0)
    {
        var text = fileName ?? string.Empty;
        if (underScoreMode == 0)
        {
            text = text.Replace("_", string.Empty, StringComparison.Ordinal);
        }
        else if (underScoreMode == 2)
        {
            return text.Split('_', StringSplitOptions.None);
        }

        // underScoreMode == 1：旧版不删除也不分割，而是把 '_' 当成一个独立的 mora
        // （'_' 在 isKana 列表里且不在 notMora 里）。后续循环统一处理。
        if (text.Length > 0 && text.All(char.IsAsciiLetter))
        {
            return ParseRoman(text);
        }

        var morae = new List<string>();
        foreach (var c in text)
        {
            if (IsKana(c))
            {
                if (IsMora(c) || morae.Count == 0)
                {
                    morae.Add(c.ToString());
                }
                else
                {
                    morae[^1] += c;
                }
            }
        }

        return morae;
    }

    private static List<string> ParseRoman(string text)
    {
        var morae = new List<string>();
        var index = 0;
        foreach (var c in text)
        {
            if (morae.Count <= index)
            {
                morae.Add(c.ToString());
            }
            else
            {
                morae[index] += c;
            }

            if (c is 'a' or 'i' or 'u' or 'e' or 'o' or 'N')
            {
                index++;
            }
        }

        return morae;
    }

    /// <summary>旧版 isKana：假名 + 长音符 + 中点 + 下划线（'_' 也被当作可独立成 mora 的休止）。</summary>
    public static bool IsKana(char c)
        => c is '_' or '・' or >= '\u3040' and <= '\u309F' or >= '\u30A0' and <= '\u30FF';

    public static bool IsMora(char c) => IsKana(c) && !SmallKana.Contains(c);

    public static string Vowel(string mora)
    {
        if (string.IsNullOrEmpty(mora))
        {
            return string.Empty;
        }

        var c = mora[^1];
        return c switch
        {
            'a' or 'あ' or 'か' or 'さ' or 'た' or 'な' or 'は' or 'ま' or 'や' or 'ら' or 'わ'
                or 'が' or 'ざ' or 'だ' or 'ば' or 'ぱ' or 'ゃ' or 'ぁ' or 'ゎ'
                or 'ア' or 'カ' or 'サ' or 'タ' or 'ナ' or 'ハ' or 'マ' or 'ヤ' or 'ラ' or 'ワ'
                or 'ガ' or 'ザ' or 'ダ' or 'バ' or 'パ' or 'ャ' or 'ァ' or 'ヮ' => "a",
            'i' or 'い' or 'き' or 'し' or 'ち' or 'に' or 'ひ' or 'み' or 'り'
                or 'ぎ' or 'じ' or 'ぢ' or 'び' or 'ぴ' or 'ぃ' or 'ゐ'
                or 'イ' or 'キ' or 'シ' or 'チ' or 'ニ' or 'ヒ' or 'ミ' or 'リ'
                or 'ギ' or 'ジ' or 'ヂ' or 'ビ' or 'ピ' or 'ィ' or 'ヰ' => "i",
            'u' or 'う' or 'く' or 'す' or 'つ' or 'ぬ' or 'ふ' or 'む' or 'ゆ' or 'る'
                or 'ヴ' or 'ぐ' or 'ず' or 'づ' or 'ぶ' or 'ぷ' or 'ぅ' or 'ゅ' or 'っ'
                or 'ウ' or 'ク' or 'ス' or 'ツ' or 'ヌ' or 'フ' or 'ム' or 'ユ' or 'ル'
                or 'グ' or 'ズ' or 'ヅ' or 'ブ' or 'プ' or 'ゥ' or 'ュ' or 'ッ' => "u",
            'e' or 'え' or 'け' or 'せ' or 'て' or 'ね' or 'へ' or 'め' or 'れ'
                or 'げ' or 'ぜ' or 'で' or 'べ' or 'ぺ' or 'ぇ' or 'ゑ'
                or 'エ' or 'ケ' or 'セ' or 'テ' or 'ネ' or 'ヘ' or 'メ' or 'レ'
                or 'ゲ' or 'ゼ' or 'デ' or 'ベ' or 'ペ' or 'ェ' or 'ヱ' => "e",
            'o' or 'お' or 'こ' or 'そ' or 'と' or 'の' or 'ほ' or 'も' or 'よ' or 'ろ' or 'を'
                or 'ご' or 'ぞ' or 'ど' or 'ぼ' or 'ぽ' or 'ょ' or 'ぉ'
                or 'オ' or 'コ' or 'ソ' or 'ト' or 'ノ' or 'ホ' or 'モ' or 'ヨ' or 'ロ' or 'ヲ'
                or 'ゴ' or 'ゾ' or 'ド' or 'ボ' or 'ポ' or 'ョ' or 'ォ' => "o",
            'N' or 'n' or 'ん' or 'ン' => "n",
            '_' => "-",
            _ => string.Empty,
        };
    }

    /// <summary>旧版 getRenAlias：第 0 个 mora 的前母音是 "-"。</summary>
    public static string RenAlias(IReadOnlyList<string> morae, int index)
    {
        var previous = index == 0 ? "-" : Vowel(morae[index - 1]);
        return $"{previous} {morae[index]}";
    }

    /// <summary>把文件名里第一个 "." 之后截掉，得到旧版 fid。</summary>
    public static string FileId(string fileName)
    {
        var index = fileName.IndexOf(".wav", StringComparison.OrdinalIgnoreCase);
        return index >= 0 ? fileName[..index] : fileName;
    }

    public static string TrimUnderscorePrefix(string value)
        => value.TrimStart('_');
}
