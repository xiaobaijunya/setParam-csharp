using SetParam.Core.Settings;

namespace SetParam.Core.Tests;

public class UiStateStoreTests
{
    private static string NewTempDir()
        => Path.Combine(Path.GetTempPath(), "setparam-uistate-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void TrySave_WritesAndRoundTrips()
    {
        var dir = NewTempDir();
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "ui-state.json");
        try
        {
            var state = new UiStateSettings
            {
                WindowWidth = 1700,
                WindowHeight = 700,
                WindowMaximized = true,
                TableWidth = 640,
                ColumnWidths = [120, 58, 90, 58, 58, 58, 58, 58],
                ShowWave = true,
                ShowSpectrum = true,
                ShowPower = false,
                ShowF0 = true,
                WaveHeight = 130,
                SpectrumHeight = 123,
                PowerHeight = 100,
                F0Height = 117,
            };

            Assert.True(UiStateStore.TrySave(state, path));
            Assert.True(File.Exists(path));
            Assert.False(File.Exists(path + ".tmp"));

            var loaded = UiStateStore.Load(path);
            Assert.Equal(1700, loaded.WindowWidth);
            Assert.True(loaded.WindowMaximized);
            Assert.Equal(640, loaded.TableWidth);
            Assert.Equal(90, loaded.ColumnWidths[2]);
            Assert.True(loaded.ShowSpectrum);
            Assert.True(loaded.ShowF0);
            Assert.Equal(117, loaded.F0Height);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Load_MissingFile_ReturnsDefaults()
    {
        var dir = NewTempDir();
        try
        {
            var loaded = UiStateStore.Load(Path.Combine(dir, "nope.json"));
            Assert.True(loaded.ShowWave);
            Assert.False(loaded.ShowSpectrum);
            Assert.False(loaded.ShowF0);
            Assert.Equal(812, loaded.TableWidth);
            Assert.Equal(1506, loaded.WindowWidth);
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
    public void Load_CorruptJson_ReturnsDefaults()
    {
        var dir = NewTempDir();
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "ui-state.json");
        try
        {
            File.WriteAllText(path, "{ this is not json");
            var loaded = UiStateStore.Load(path);
            Assert.True(loaded.ShowWave);
            Assert.Equal(560, loaded.WindowHeight);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void TrySave_ReturnsFalseInsteadOfThrowing_WhenDestinationIsADirectory()
    {
        var dir = NewTempDir();
        Directory.CreateDirectory(dir);
        try
        {
            var state = new UiStateSettings();
            Assert.False(UiStateStore.TrySave(state, dir));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
