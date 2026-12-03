using System.Text;
using System.Text.Json.Serialization;
using SetParam.Core.Oto;

namespace SetParam.Core.Settings;

/// <summary>打开文件时的编码策略（HANDOFF §8.3）。</summary>
[JsonConverter(typeof(JsonStringEnumConverter<OpenEncodingMode>))]
public enum OpenEncodingMode
{
    /// <summary>按 §8.2 自动检测。</summary>
    AutoDetect,

    /// <summary>强制使用 <see cref="EncodingSettings.OpenCodePage"/>。</summary>
    Fixed,
}

/// <summary>保存文件时的编码策略。</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SaveEncodingMode>))]
public enum SaveEncodingMode
{
    /// <summary>沿用打开时检测到的编码与 BOM。</summary>
    FollowDetected,

    /// <summary>固定使用 <see cref="EncodingSettings.SaveCodePage"/>。</summary>
    Fixed,
}

/// <summary>新建 oto.ini 时可选的编码。只保留 UTAU / OpenUtau 实际支持良好的两种。</summary>
[JsonConverter(typeof(JsonStringEnumConverter<NewFileEncoding>))]
public enum NewFileEncoding
{
    /// <summary>UTF-8（不写 BOM）。</summary>
    Utf8,

    /// <summary>Shift-JIS (CP932)，旧版 UTAU 声库的通用编码。</summary>
    ShiftJis,
}

/// <summary>
/// 「设置 → 文件编码」的数据模型（T3 骨架，暂无 UI）。
///
/// 打开时仍然支持检测并保留 GBK 等真实声库里的编码（否则读不了现有文件），
/// 但新建文件的默认编码只提供 UTF-8 / Shift-JIS 两种（用户要求：其他编码 UTAU/OpenUtau 支持差）。
/// </summary>
public sealed class EncodingSettings
{
    /// <summary>打开时：自动检测 / 强制指定。</summary>
    public OpenEncodingMode OpenMode { get; set; } = OpenEncodingMode.AutoDetect;

    /// <summary>强制打开编码（<see cref="OpenEncodingMode.Fixed"/> 时生效）。</summary>
    public int OpenCodePage { get; set; } = OtoEncodings.ShiftJisCodePage;

    /// <summary>保存时：跟随检测 / 固定编码。</summary>
    public SaveEncodingMode SaveMode { get; set; } = SaveEncodingMode.FollowDetected;

    /// <summary>固定保存编码（<see cref="SaveEncodingMode.Fixed"/> 时生效）。</summary>
    public int SaveCodePage { get; set; } = OtoEncodings.ShiftJisCodePage;

    /// <summary>新建文件使用的编码（UTAU 生态只推荐这两种）。</summary>
    public NewFileEncoding DefaultNewFileEncoding { get; set; } = NewFileEncoding.ShiftJis;

    /// <summary>按当前设置决定“打开时”的编码。固定编码下仍会先识别 BOM。</summary>
    public EncodingDetectionResult DetectOpenEncoding(ReadOnlySpan<byte> bytes)
    {
        if (OpenMode == OpenEncodingMode.AutoDetect)
        {
            return EncodingDetector.Detect(bytes, OtoEncodings.ShiftJisCodePage);
        }

        // 固定编码时 BOM 仍然优先：否则 BOM 会作为正文第一个字符进入文件名。
        if (EncodingDetector.DetectBom(bytes) is { } bom)
        {
            return bom;
        }

        var codePage = NormalizeCodePage(OpenCodePage);
        return new EncodingDetectionResult
        {
            Encoding = OtoEncodings.Get(codePage),
            DisplayName = EncodingDetector.DescribeCodePage(codePage) + "（手动指定）",
            CodePage = codePage,
            Reason = "设置中手动指定了打开编码",
        };
    }

    /// <summary>按当前设置决定“保存时”的编码；<paramref name="writeBom"/> 表示是否写 BOM。</summary>
    public Encoding ResolveSaveEncoding(EncodingDetectionResult detected, out bool writeBom)
    {
        ArgumentNullException.ThrowIfNull(detected);

        if (SaveMode == SaveEncodingMode.Fixed)
        {
            writeBom = false;
            return OtoEncodings.Get(NormalizeCodePage(SaveCodePage));
        }

        writeBom = detected.HasBom;
        return detected.Encoding;
    }

    /// <summary>
    /// 新建文件使用的编码（不写 BOM）。
    /// 只有 UTF-8 / Shift-JIS 两个选项（用户要求：其他编码在 UTAU/OpenUtau 支持差）。
    /// </summary>
    public Encoding CreateNewFileEncoding() => DefaultNewFileEncoding == NewFileEncoding.Utf8
        ? OtoEncodings.Utf8
        : OtoEncodings.ShiftJis;

    /// <summary>把不受支持的代码页纠正为 Shift-JIS。</summary>
    public static int NormalizeCodePage(int codePage)
        => IsSupportedCodePage(codePage) ? codePage : OtoEncodings.ShiftJisCodePage;

    private static bool IsSupportedCodePage(int codePage)
        => codePage is 65001 or 932 or 936 or 950 or 51932 or 1252 or 1200 or 1201 or 12000;
}
