using SetParam.Core.Settings;
using Xunit;

namespace SetParam.Core.Tests;

public sealed class F0SettingsTests
{
    [Fact]
    public void Defaults_MatchLegacyDisplayAndAnalysisRanges()
    {
        // 旧版：f0(min)=60 / f0(max)=800 是分析范围（globalVar.tcl:146-147），
        // f0(showMin)=60 / f0(showMax)=400 是显示范围（globalVar.tcl:148-149）。
        var f0 = new F0Settings();

        Assert.Equal(60, f0.MinHz);
        Assert.Equal(800, f0.MaxHz);
        Assert.Equal(60, f0.ShowMinHz);
        Assert.Equal(400, f0.ShowMaxHz);
    }
}
