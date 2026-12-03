using System.Runtime.CompilerServices;
using System.Text;

namespace SetParam.Core.Oto;

/// <summary>
/// oto.ini 支持的编码（HANDOFF §8.1）。
/// .NET 默认不带 Shift-JIS/GBK 等代码页，必须先注册 <see cref="CodePagesEncodingProvider"/>。
/// 用模块初始化器保证任何入口（App / 测试）在第一次访问编码前都已注册。
/// </summary>
internal static class EncodingProviderRegistration
{
    [ModuleInitializer]
    internal static void Register() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
}

/// <summary>常用编码的统一入口，避免各处重复注册与构造。</summary>
public static class OtoEncodings
{
    public const int ShiftJisCodePage = 932;
    public const int GbkCodePage = 936;
    public const int Big5CodePage = 950;
    public const int EucJpCodePage = 51932;
    public const int Cp1252CodePage = 1252;

    /// <summary>UTF-8（无 BOM，解码遇到非法字节抛异常）。</summary>
    public static Encoding Utf8Strict { get; } = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>UTF-8（无 BOM，非法字节用替换字符）。</summary>
    public static Encoding Utf8 { get; } = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    /// <summary>按代码页取编码（替换回退，用于读取已知正确的文件）。</summary>
    public static Encoding Get(int codePage) => Encoding.GetEncoding(codePage);

    /// <summary>按代码页取严格编码：无法映射/解码时抛 <see cref="DecoderFallbackException"/>。</summary>
    public static Encoding GetStrict(int codePage)
        => Encoding.GetEncoding(codePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);

    public static Encoding ShiftJis => Get(ShiftJisCodePage);

    public static Encoding Gbk => Get(GbkCodePage);

    public static Encoding Big5 => Get(Big5CodePage);

    public static Encoding EucJp => Get(EucJpCodePage);
}
