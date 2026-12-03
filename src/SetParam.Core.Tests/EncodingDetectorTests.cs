using System.Text;
using SetParam.Core.Oto;

namespace SetParam.Core.Tests;

public class EncodingDetectorTests
{
    public static TheoryData<string, int> Fixtures => new()
    {
        { "jp_cp932_kana.ini", 932 },
        { "jp_cp932_float.ini", 932 },
        { "jp_cp932_empty_fields.ini", 932 },
        { "zh_gbk_empty_fields.ini", 936 },
        { "zh_utf8_bom.ini", 65001 },
        { "charset_utf8_header_only.ini", 65001 },
    };

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void DetectsRealVoicebankFiles(string fileName, int expectedCodePage)
    {
        var result = EncodingDetector.DetectFile(TestPaths.TestData(fileName));

        Assert.Equal(expectedCodePage, result.CodePage);
        Assert.False(result.IsFallback);
    }

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void DetectedEncoding_CanRoundTripFileBytes(string fileName, int expectedCodePage)
    {
        _ = expectedCodePage;
        var path = TestPaths.TestData(fileName);
        var original = File.ReadAllBytes(path);

        var detection = EncodingDetector.Detect(original);
        var oto = OtoFile.Load(path, detection.Encoding, loadComments: false);

        Assert.Equal(original, oto.ToBytes());
    }

    [Fact]
    public void Utf8Bom_IsReported()
    {
        var result = EncodingDetector.Detect(Encoding.UTF8.GetPreamble().Concat("a.wav=あ,1,2,3,4,5\n"u8.ToArray()).ToArray());

        Assert.Equal(65001, result.CodePage);
        Assert.True(result.HasBom);
        Assert.Contains("BOM", result.DisplayName, StringComparison.Ordinal);
    }

    [Fact]
    public void Utf16LeBom_IsReported()
    {
        var bytes = Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes("a.wav=あ,1,2,3,4,5\n")).ToArray();

        var result = EncodingDetector.Detect(bytes);

        Assert.Equal(1200, result.CodePage);
        Assert.True(result.HasBom);
    }

    [Fact]
    public void Ascii_IsUtf8()
    {
        var result = EncodingDetector.Detect("a.wav=a,0,0,0,0,0\n"u8);

        Assert.Equal(65001, result.CodePage);
        Assert.False(result.HasBom);
    }

    [Fact]
    public void EmptyFile_IsUtf8()
    {
        var result = EncodingDetector.Detect(ReadOnlySpan<byte>.Empty);

        Assert.Equal(65001, result.CodePage);
    }

    [Fact]
    public void SyntheticGbk_IsDetected()
    {
        const string text = "测试中文原音设定，这是一个样本。声库文件名和别名都使用中文。\n";
        var result = EncodingDetector.Detect(OtoEncodings.Gbk.GetBytes(text));

        Assert.Equal(936, result.CodePage);
        Assert.False(result.IsFallback);
    }

    [Fact]
    public void SyntheticShiftJis_IsDetected()
    {
        const string text = "あいうえお、かきくけこ。カタカナも含む原音設定のサンプルです。\n";
        var result = EncodingDetector.Detect(OtoEncodings.ShiftJis.GetBytes(text));

        Assert.Equal(932, result.CodePage);
        Assert.False(result.IsFallback);
    }

    [Fact]
    public void UndecodableBytes_FallBackToConfiguredEncoding()
    {
        byte[] bytes = [0x81, 0x20, 0xFF, 0x81];

        var result = EncodingDetector.Detect(bytes, fallbackCodePage: 936);

        Assert.True(result.IsFallback);
        Assert.Equal(936, result.CodePage);
    }

    [Fact]
    public void MixedJapaneseAndChinese_DoesNotCrashAndPicksPrimaryCandidate()
    {
        // 真实声库里确实存在“文件名中文、别名日文”的混合文件；这里只要求不崩溃且返回受支持编码。
        const string text = "中文.wav=あ,0,0,0,0,0\n";
        var bytes = OtoEncodings.ShiftJis.GetBytes(text);

        var result = EncodingDetector.Detect(bytes);

        Assert.Contains(result.CodePage, new[] { 932, 936 });
    }
}
