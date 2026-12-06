using SetParam.Core.Settings;

namespace SetParam.Core.Tests;

/// <summary>
/// 旧版 saveSettings（proc-setParam.tcl:4990-5040）持久化的运行时状态模型。
/// 默认值来自 globalVar.tcl / setParam.tcl 的 v(...) 初值。
/// </summary>
public class ViewStateSettingsTests
{
    [Fact]
    public void Defaults_MatchLegacyGlobals()
    {
        var view = new ViewStateSettings();

        Assert.True(view.ShowWave);
        Assert.False(view.ShowSpectrum);
        Assert.False(view.ShowPower);
        Assert.False(view.ShowF0);
        Assert.Equal(100, view.WaveHeight);
        Assert.Equal(140, view.SpectrumHeight);
        Assert.Equal(100, view.PowerHeight);
        Assert.Equal(100, view.F0Height);
        Assert.True(view.SetS);
        Assert.True(view.SetP);
        Assert.False(view.AllowNegativeO);
        Assert.True(view.BlankBroom);
        Assert.False(view.CutBlankEnabled);
        Assert.False(view.TimingAdjustMode);
        Assert.True(view.ClickPlayRangeMode);
        Assert.True(view.ShowWhole);
        Assert.False(view.TimeAxisBars);
        Assert.Equal(120d, view.Bpm);
        Assert.Equal(0d, view.BpmOffset);
        Assert.Equal(1d, view.Alpha);
        Assert.False(view.AlwaysOnTop);
        Assert.Equal(44100, view.SampleRate);
    }

    [Fact]
    public void TrySave_RoundTripsViewState()
    {
        var dir = Path.Combine(Path.GetTempPath(), "setparam-settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "settings.json");
        try
        {
            var settings = new SetParamSettings();
            settings.View.ShowSpectrum = true;
            settings.View.SpectrumHeight = 222;
            settings.View.SetS = false;
            settings.View.AllowNegativeO = true;
            settings.View.CutBlankEnabled = true;
            settings.View.TimeAxisBars = true;
            settings.View.Bpm = 96.5;
            settings.View.BpmOffset = 0.125;
            settings.View.Alpha = 0.8;
            settings.View.AlwaysOnTop = true;

            Assert.True(SettingsStore.TrySave(settings, path));

            var loaded = SettingsStore.Load(path);
            Assert.True(loaded.View.ShowSpectrum);
            Assert.Equal(222, loaded.View.SpectrumHeight);
            Assert.False(loaded.View.SetS);
            Assert.True(loaded.View.AllowNegativeO);
            Assert.True(loaded.View.CutBlankEnabled);
            Assert.True(loaded.View.TimeAxisBars);
            Assert.Equal(96.5, loaded.View.Bpm);
            Assert.Equal(0.125, loaded.View.BpmOffset);
            Assert.Equal(0.8, loaded.View.Alpha);
            Assert.True(loaded.View.AlwaysOnTop);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Load_JsonWithoutViewSection_UsesDefaults()
    {
        var dir = Path.Combine(Path.GetTempPath(), "setparam-settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "settings.json");
        try
        {
            File.WriteAllText(path, """{ "version": 1 }""");

            var loaded = SettingsStore.Load(path);

            Assert.NotNull(loaded.View);
            Assert.True(loaded.View.ShowWave);
            Assert.Equal(120d, loaded.View.Bpm);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Load_JsonWithUnknownViewFields_IsCompatible()
    {
        var dir = Path.Combine(Path.GetTempPath(), "setparam-settings-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, "settings.json");
        try
        {
            File.WriteAllText(path, """
                {
                  "version": 1,
                  "view": {
                    "showF0": true,
                    "f0Height": 180,
                    "unknownLegacyKey": [1, 2, 3]
                  }
                }
                """);

            var loaded = SettingsStore.Load(path);

            Assert.True(loaded.View.ShowF0);
            Assert.Equal(180, loaded.View.F0Height);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
