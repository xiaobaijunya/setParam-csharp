using System.Text;

namespace SetParam.Core.Oto;

/// <summary>
/// 旧版 <c>getMorae</c> / <c>getVowel</c> / <c>getRenAlias</c> 的移植。
/// 用于 VCV 自动生成：把 wav 文件名拆成 mora，再生成 "前母音 + 空格 + 当前 mora" 的别名。
/// </summary>
public static class Morae
{
    /// <summary>
    /// 旧版 <c>isMora</c> 的 notMora 表（proc-setParam.tcl:3940-3941）：
    /// 只含拗音/促音等小字与浊点/半浊点，<b>不含</b>长音符 'ー'。
    /// 旧版对任意字符都返回“不在表里就是 mora”，不额外要求假名。
    /// </summary>
    private static readonly HashSet<char> NotMora =
    [
        'ぁ', 'ぃ', 'ぅ', 'ぇ', 'ぉ', 'ゃ', 'ゅ', 'ょ', 'ゎ', 'っ',
        'ァ', 'ィ', 'ゥ', 'ェ', 'ォ', 'ャ', 'ュ', 'ョ', 'ヮ', 'ッ', '゛', '゜', '°',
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
            if (!IsKana(c))
            {
                continue;
            }

            if (IsMora(c))
            {
                morae.Add(c.ToString());
            }
            else if (morae.Count > 0)
            {
                // 旧版对小字做 lreplace $last $last：morae 为空时 last=-1，
                // 结果是空 list（字符被丢弃，proc-setParam.tcl:3850-3855）。
                morae[^1] += c;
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

    /// <summary>
    /// 旧版 <c>isKana</c>：显式枚举表（proc-setParam.tcl:3917-3928）。
    /// 不是 Unicode 区段判定——它<b>不含</b> ゔ ゕ ゖ ゝ ゞ ゟ ヽ ヾ ヵ ヶ，但额外含
    /// ん ン ゛ ゜ ° ー ・ _。逐字照抄该表，保证文件名的 mora 切分与旧版一致。
    /// </summary>
    private static readonly HashSet<char> KanaList =
    [
        // あ行（含 ゃ ぁ ゎ / ャ ァ ヮ）
        'あ', 'か', 'さ', 'た', 'な', 'は', 'ま', 'や', 'ら', 'わ', 'が', 'ざ', 'だ', 'ば', 'ぱ', 'ゃ', 'ぁ', 'ゎ',
        'ア', 'カ', 'サ', 'タ', 'ナ', 'ハ', 'マ', 'ヤ', 'ラ', 'ワ', 'ガ', 'ザ', 'ダ', 'バ', 'パ', 'ャ', 'ァ', 'ヮ',
        // い行（含 ぃ ゐ / ィ ヰ）
        'い', 'き', 'し', 'ち', 'に', 'ひ', 'み', 'り', 'ぎ', 'じ', 'ぢ', 'び', 'ぴ', 'ぃ', 'ゐ',
        'イ', 'キ', 'シ', 'チ', 'ニ', 'ヒ', 'ミ', 'リ', 'ギ', 'ジ', 'ヂ', 'ビ', 'ピ', 'ィ', 'ヰ',
        // う行（含 ゅ ぅ っ / ヴ ュ ゥ ッ）
        'う', 'く', 'す', 'つ', 'ぬ', 'ふ', 'む', 'ゆ', 'る', 'ぐ', 'ず', 'づ', 'ぶ', 'ぷ', 'ゅ', 'ぅ', 'っ',
        'ウ', 'ク', 'ス', 'ツ', 'ヌ', 'フ', 'ム', 'ユ', 'ル', 'ヴ', 'グ', 'ズ', 'ヅ', 'ブ', 'プ', 'ュ', 'ゥ', 'ッ',
        // え行（含 ぇ ゑ / ェ ヱ）
        'え', 'け', 'せ', 'て', 'ね', 'へ', 'め', 'れ', 'げ', 'ぜ', 'で', 'べ', 'ぺ', 'ぇ', 'ゑ',
        'エ', 'ケ', 'セ', 'テ', 'ネ', 'ヘ', 'メ', 'レ', 'ゲ', 'ゼ', 'デ', 'ベ', 'ペ', 'ェ', 'ヱ',
        // お行（含 ょ ぉ / ョ ォ）
        'お', 'こ', 'そ', 'と', 'の', 'ほ', 'も', 'よ', 'ろ', 'を', 'ご', 'ぞ', 'ど', 'ぼ', 'ぽ', 'ょ', 'ぉ',
        'オ', 'コ', 'ソ', 'ト', 'ノ', 'ホ', 'モ', 'ヨ', 'ロ', 'ヲ', 'ゴ', 'ゾ', 'ド', 'ボ', 'ポ', 'ョ', 'ォ',
        // 拨音、浊点/半浊点、长音、中点、下划线
        'ん', 'ン', '゛', '゜', '°',
        'ー', '・', '_',
    ];

    /// <summary>旧版 <c>isKana</c>（显式表，见 <see cref="KanaList"/>）。</summary>
    public static bool IsKana(char c) => KanaList.Contains(c);

    /// <summary>
    /// 旧版 <c>isMora</c>：不在 notMora 表里就是 1 个 mora（对非假名字符也返回 true，
    /// 调用方 <see cref="Parse"/> 先用 <see cref="IsKana"/> 过滤）。
    /// </summary>
    public static bool IsMora(char c) => !NotMora.Contains(c);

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
