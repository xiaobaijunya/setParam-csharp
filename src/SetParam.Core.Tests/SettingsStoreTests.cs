using SetParam.Core.Settings;

namespace SetParam.Core.Tests;

public class SettingsStorePersistenceTests
{
    [Fact]
    public void TrySave_WritesAndRoundTrips()
    {
        var dir = Path.Combine(Path.GetTempPath(), "setparam-settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "settings.json");
        try
        {
            var settings = new SetParamSettings();
            settings.Appearance.Language = "ja";
            settings.F0.MaxHz = 321;

            Assert.True(SettingsStore.TrySave(settings, path));
            Assert.True(File.Exists(path));
            Assert.False(File.Exists(path + ".tmp"));

            var loaded = SettingsStore.Load(path);
            Assert.Equal("ja", loaded.Appearance.Language);
            Assert.Equal(321, loaded.F0.MaxHz);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void TrySave_ReturnsFalseInsteadOfThrowing_WhenDestinationIsADirectory()
    {
        // 把“目标路径是目录”当作不可写场景：Save 不能把异常抛到 UI/启动路径上。
        var dir = Path.Combine(Path.GetTempPath(), "setparam-settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var settings = new SetParamSettings();
            Assert.False(SettingsStore.TrySave(settings, dir));
            // 旧 API 仍然不抛异常。
            SettingsStore.Save(settings, dir);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Load_UnreadablePath_ReturnsDefaults()
    {
        var dir = Path.Combine(Path.GetTempPath(), "setparam-settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            // 路径是目录时 ReadAllText 抛 UnauthorizedAccessException / IOException。
            var loaded = SettingsStore.Load(dir);
            Assert.NotNull(loaded);
            Assert.Equal(60, loaded.F0.MinHz);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
