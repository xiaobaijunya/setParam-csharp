namespace SetParam.Core.Settings;

/// <summary>旧版 power(...) 数组里与功率面板/推定相关的设置。</summary>
public sealed class PowerSettings
{
    public double FrameSeconds { get; set; } = 0.02;

    public double WindowSeconds { get; set; } = 0.01;

    public double PreEmphasis { get; set; } = 0.97;

    public string Window { get; set; } = "Hanning";

    public double VLow { get; set; } = 40;

    public double UttLow { get; set; } = 28;

    public double UttHigh { get; set; } = 28;

    public double UttKeep { get; set; } = 5;
}
