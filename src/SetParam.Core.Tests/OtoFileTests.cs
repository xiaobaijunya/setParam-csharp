using System.Text;
using SetParam.Core.Oto;

namespace SetParam.Core.Tests;

public class OtoFileTests
{
    public static TheoryData<string, string, int> Fixtures => new()
    {
        // 真实声库文件（见 TestData/README.md）：字节级往返 = 读取后原样写回
        { "jp_cp932_kana.ini", "shift_jis", 12 },
        { "jp_cp932_float.ini", "shift_jis", 31 },
        { "jp_cp932_empty_fields.ini", "shift_jis", 23 },
        { "zh_gbk_empty_fields.ini", "gbk", 2 },
        { "zh_utf8_bom.ini", "utf-8-bom", 23 },
        { "charset_utf8_header_only.ini", "utf-8", 0 },
    };

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void LoadThenToBytes_IsByteIdentical(string fileName, string encodingName, int expectedEntries)
    {
        var path = TestPaths.TestData(fileName);
        var original = File.ReadAllBytes(path);

        var file = OtoFile.Load(path, TestPaths.EncodingFor(encodingName), loadComments: false);

        Assert.Empty(file.Warnings);
        Assert.Equal(expectedEntries, file.Entries.Count);
        Assert.Equal(original, file.ToBytes());
    }

    [Fact]
    public void ReadsJapaneseKanaAlias_AndNegativeE()
    {
        var file = OtoFile.Load(TestPaths.TestData("jp_cp932_kana.ini"), OtoEncodings.ShiftJis, loadComments: false);

        var first = file.Entries[0];
        Assert.Equal("ため息1.wav", first.FileName);
        Assert.Equal("ため息1", first.Alias);
        Assert.Equal(167d, first.S.Value);
        Assert.Equal(803d, first.C.Value);
        Assert.Equal(214d, first.E.Value);
        Assert.Equal(60d, first.P.Value);
        Assert.Equal(20d, first.O.Value);

        Assert.Contains(file.Entries, e => e.E.Value == -875d);
    }

    [Fact]
    public void KeepsFloatTokensVerbatim()
    {
        var file = OtoFile.Load(TestPaths.TestData("jp_cp932_float.ini"), OtoEncodings.ShiftJis, loadComments: false);

        var first = file.Entries[0];
        Assert.Equal("_あ_BR.wav", first.FileName);
        Assert.Equal("a BR C5", first.Alias);
        Assert.Equal("1540.47", first.S.Raw);
        Assert.Equal(1540.47, first.S.Value, precision: 10);
        Assert.Equal("167.18", first.O.Raw);
    }

    [Fact]
    public void KeepsEmptyFieldsEmpty_InsteadOfNormalizingToZero()
    {
        var file = OtoFile.Load(TestPaths.TestData("jp_cp932_empty_fields.ini"), OtoEncodings.ShiftJis, loadComments: false);

        Assert.All(file.Entries, e =>
        {
            Assert.True(e.S.IsEmpty);
            Assert.True(e.C.IsEmpty);
            Assert.True(e.E.IsEmpty);
            Assert.True(e.P.IsEmpty);
            Assert.True(e.O.IsEmpty);
        });
    }

    [Fact]
    public void PreservesLineEnding_AndMissingTrailingNewLine()
    {
        var crlf = OtoFile.Parse("a.wav=a,1,2,3,4,5\r\nb.wav=b,6,7,8,9,10\r\n"u8, OtoEncodings.Utf8);
        Assert.Equal("\r\n", crlf.NewLine);
        Assert.True(crlf.EndsWithNewLine);

        var lfNoTail = OtoFile.Parse("a.wav=a,1,2,3,4,5\nb.wav=b,6,7,8,9,10"u8, OtoEncodings.Utf8);
        Assert.Equal("\n", lfNoTail.NewLine);
        Assert.False(lfNoTail.EndsWithNewLine);
        Assert.Equal("a.wav=a,1,2,3,4,5\nb.wav=b,6,7,8,9,10", lfNoTail.ToText());
    }

    [Fact]
    public void Utf8Bom_IsPreserved()
    {
        var bytes = Encoding.UTF8.GetPreamble().Concat("a.wav=あ,1,2,3,4,5\n"u8.ToArray()).ToArray();
        var file = OtoFile.Parse(bytes, OtoEncodings.Utf8);

        Assert.True(file.HasBom);
        Assert.Equal("a.wav", file.Entries[0].FileName);
        Assert.Equal(bytes, file.ToBytes());
    }

    [Fact]
    public void MalformedLines_AreSkippedWithWarning()
    {
        const string text = "a.wav=a,1,2,3,4,5\nbadline\nb.wav=b,1,2,3,4,5,6,7\n\n";
        var file = OtoFile.Parse(Encoding.UTF8.GetBytes(text), OtoEncodings.Utf8);

        var entry = Assert.Single(file.Entries);
        Assert.Equal("a.wav", entry.FileName);
        Assert.Equal(3, file.Warnings.Count); // badline + 8 段行 + 末尾空行（gets 语义见下）
    }

    [Fact]
    public void CommentFile_RoundTripsByLine()
    {
        var dir = Path.Combine(Path.GetTempPath(), "setparam-oto-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var otoPath = Path.Combine(dir, "oto.ini");
            var file = new OtoFile { NewLine = "\r\n", EndsWithNewLine = true };
            file.Entries.Add(new OtoEntry("a.wav", "a", new OtoValue("1"), new OtoValue("2"), new OtoValue("3"), new OtoValue("4"), new OtoValue("5"), "第一行"));
            file.Entries.Add(new OtoEntry("b.wav", "b", new OtoValue("6"), new OtoValue("7"), new OtoValue("8"), new OtoValue("9"), new OtoValue("10"), string.Empty));
            file.Save(otoPath);

            Assert.True(File.Exists(OtoFile.GetCommentPath(otoPath)));

            var reloaded = OtoFile.Load(otoPath, OtoEncodings.Utf8);
            Assert.Equal("第一行", reloaded.Entries[0].Comment);
            Assert.Equal(string.Empty, reloaded.Entries[1].Comment);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void EditedEntry_WritesNewValue_ButKeepsUntouchedRaw()
    {
        var file = OtoFile.Parse("a.wav=a,10.0,20,30,40,50\n"u8, OtoEncodings.Utf8);
        var entry = file.Entries[0];

        entry.C = OtoValue.FromValue(OtoMath.Cut3(25.6789));

        Assert.Equal("a.wav=a,10.0,25.678,30,40,50\n", file.ToText());
    }

    [Fact]
    public void Load_ByDefault_KeepsEntriesWithMissingWav()
    {
        var dir = Path.Combine(Path.GetTempPath(), "setparam-oto-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var otoPath = Path.Combine(dir, "oto.ini");
            File.WriteAllText(otoPath, "a.wav=a,1,2,3,4,5\nmissing.wav=b,1,2,3,4,5\n");
            File.WriteAllBytes(Path.Combine(dir, "a.wav"), []);

            var file = OtoFile.Load(otoPath, OtoEncodings.Utf8, loadComments: false);

            Assert.Equal(2, file.Entries.Count);
            Assert.Empty(file.Warnings);
            Assert.Equal(new[] { "a.wav", "missing.wav" }, file.Entries.Select(e => e.FileName));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Load_SkipMissingWav_DropsRowsLikeLegacyReadParamFile()
    {
        var dir = Path.Combine(Path.GetTempPath(), "setparam-oto-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var otoPath = Path.Combine(dir, "oto.ini");
            File.WriteAllText(otoPath, "a.wav=a,1,2,3,4,5\nmissing.wav=b,1,2,3,4,5\n");
            File.WriteAllBytes(Path.Combine(dir, "a.wav"), []);

            var file = OtoFile.Load(otoPath, OtoEncodings.Utf8, loadComments: false, skipMissingWav: true);

            var entry = Assert.Single(file.Entries);
            Assert.Equal("a.wav", entry.FileName);
            Assert.Contains(file.Warnings, w => w.Contains("missing.wav", StringComparison.Ordinal));
            // 写回时只保留存在的行。
            Assert.Equal("a.wav=a,1,2,3,4,5\n", file.ToText());
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
