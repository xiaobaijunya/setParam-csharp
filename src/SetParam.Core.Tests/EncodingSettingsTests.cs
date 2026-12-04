using SetParam.Core.Oto;
using SetParam.Core.Settings;

namespace SetParam.Core.Tests;

public class EncodingSettingsTests
{
    [Fact]
    public void Defaults_FollowLegacySystemAnsiBehaviour()
    {
        var settings = new EncodingSettings();

        Assert.Equal(OpenEncodingMode.AutoDetect, settings.OpenMode);
        Assert.Equal(SaveEncodingMode.FollowDetected, settings.SaveMode);
        Assert.Equal(NewFileEncoding.ShiftJis, settings.DefaultNewFileEncoding);
        Assert.Equal(932, settings.CreateNewFileEncoding().CodePage);
    }

    [Fact]
    public void AutoMode_UsesDetector()
    {
        var settings = new EncodingSettings { OpenMode = OpenEncodingMode.AutoDetect };
        var gbk = OtoEncodings.Gbk.GetBytes("中文原音设定测试样本，文件名也是中文。");

        var result = settings.DetectOpenEncoding(gbk);

        Assert.Equal(936, result.CodePage);
    }

    [Fact]
    public void FixedMode_UsesConfiguredCodePage()
    {
        var settings = new EncodingSettings
        {
            OpenMode = OpenEncodingMode.Fixed,
            OpenCodePage = 932,
        };
        var gbk = OtoEncodings.Gbk.GetBytes("中文原音设定测试样本。");

        var result = settings.DetectOpenEncoding(gbk);

        Assert.Equal(932, result.CodePage);
        Assert.Contains("手动指定", result.Reason);
    }

    [Fact]
    public void FixedMode_StillHonoursBom()
    {
        var settings = new EncodingSettings
        {
            OpenMode = OpenEncodingMode.Fixed,
            OpenCodePage = 932,
        };
        var utf8Bom = new byte[] { 0xEF, 0xBB, 0xBF }
            .Concat("a.wav=あ,0,0,0,0,0\n"u8.ToArray())
            .ToArray();

        var result = settings.DetectOpenEncoding(utf8Bom);

        Assert.Equal(65001, result.CodePage);
        Assert.True(result.HasBom);
    }

    [Fact]
    public void SaveMode_FollowsDetectedEncodingAndBom()
    {
        var settings = new EncodingSettings { SaveMode = SaveEncodingMode.FollowDetected };
        var detected = EncodingDetector.Detect(
            new byte[] { 0xEF, 0xBB, 0xBF }
                .Concat("a.wav=あ,0,0,0,0,0\n"u8.ToArray())
                .ToArray());

        var encoding = settings.ResolveSaveEncoding(detected, out var writeBom);

        Assert.Equal(65001, encoding.CodePage);
        Assert.True(writeBom);
    }

    [Fact]
    public void SaveMode_FixedIgnoresDetectionAndBom()
    {
        var settings = new EncodingSettings
        {
            SaveMode = SaveEncodingMode.Fixed,
            SaveCodePage = 936,
        };
        var detected = EncodingDetector.Detect(
            new byte[] { 0xEF, 0xBB, 0xBF }
                .Concat("a.wav=あ,0,0,0,0,0\n"u8.ToArray())
                .ToArray());

        var encoding = settings.ResolveSaveEncoding(detected, out var writeBom);

        Assert.Equal(936, encoding.CodePage);
        Assert.False(writeBom);
    }

    [Fact]
    public void UnsupportedCodePage_FallsBackToDefault()
    {
        Assert.Equal(932, EncodingSettings.NormalizeCodePage(12345));
    }
}

public class SettingsStoreTests
{
    [Fact]
    public void MissingFile_ReturnsDefaults()
    {
        var path = Path.Combine(Path.GetTempPath(), "setparam-settings-tests", Guid.NewGuid().ToString("N") + ".json");

        var settings = SettingsStore.Load(path);

        Assert.NotNull(settings.Encoding);
        Assert.Equal(1, settings.Version);
    }

    [Fact]
    public void SaveThenLoad_RoundTrips()
    {
        var dir = Path.Combine(Path.GetTempPath(), "setparam-settings-tests", Guid.NewGuid().ToString("N"));
        var path = Path.Combine(dir, "settings.json");
        try
        {
            var settings = new SetParamSettings();
            settings.Encoding.OpenMode = OpenEncodingMode.Fixed;
            settings.Encoding.OpenCodePage = 936;
            settings.Encoding.SaveMode = SaveEncodingMode.Fixed;
            settings.Encoding.SaveCodePage = 932;
            settings.Encoding.DefaultNewFileEncoding = NewFileEncoding.Utf8;
            settings.Appearance.Theme = ThemeMode.Dark;
            settings.Appearance.TableFontSize = 15;
            settings.Appearance.TableRowHeight = 30;

            SettingsStore.Save(settings, path);
            var loaded = SettingsStore.Load(path);

            Assert.Equal(OpenEncodingMode.Fixed, loaded.Encoding.OpenMode);
            Assert.Equal(936, loaded.Encoding.OpenCodePage);
            Assert.Equal(SaveEncodingMode.Fixed, loaded.Encoding.SaveMode);
            Assert.Equal(932, loaded.Encoding.SaveCodePage);
            Assert.Equal(ThemeMode.Dark, loaded.Appearance.Theme);
            Assert.Equal(15, loaded.Appearance.TableFontSize);
            Assert.Equal(30, loaded.Appearance.TableRowHeight);
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    [Fact]
    public void CorruptFile_ReturnsDefaultsInsteadOfThrowing()
    {
        var dir = Path.Combine(Path.GetTempPath(), "setparam-settings-tests", Guid.NewGuid().ToString("N"));
        var path = Path.Combine(dir, "settings.json");
        try
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(path, "{ this is not json ");

            var settings = SettingsStore.Load(path);

            Assert.Equal(1, settings.Version);
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    [Fact]
    public void UnreadablePath_ReturnsDefaultsInsteadOfThrowing()
    {
        // 路径是目录时 File.ReadAllText 抛 UnauthorizedAccessException（Windows）。
        // 旧实现只 catch JsonException/IOException，启动会直接崩。
        var dir = Path.Combine(Path.GetTempPath(), "setparam-settings-tests", Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(dir);
            var settings = SettingsStore.Load(dir);
            Assert.Equal(1, settings.Version);
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }
}
