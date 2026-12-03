using System.Text.Json.Serialization;

namespace SetParam.Core.Settings;

[JsonConverter(typeof(JsonStringEnumConverter<ThemeMode>))]
public enum ThemeMode
{
    Light,
    Dark,
    System,
}

/// <summary>外观设置（主题 + 参数表字号/行高）。</summary>
public sealed class AppearanceSettings
{
    /// <summary>界面语言代码：en / ja / zh；默认 en（与旧版英文版一致）。</summary>
    public string Language { get; set; } = "en";

    public ThemeMode Theme { get; set; } = ThemeMode.System;

    /// <summary>参数表字号（DIP）。</summary>
    public double TableFontSize { get; set; } = 13;

    /// <summary>参数表行高（DIP）。</summary>
    public double TableRowHeight { get; set; } = 24;

    /// <summary>旧版 v(wavColor)。</summary>
    public string WaveColor { get; set; } = "black";

    /// <summary>旧版 v(powcolor)。</summary>
    public string PowerColor { get; set; } = "blue";

    /// <summary>旧版 v(f0color)。</summary>
    public string F0Color { get; set; } = "blue";

    /// <summary>旧版 v(toneLineColor)。</summary>
    public string ToneLineColor { get; set; } = "#fffff0";

    /// <summary>旧版 v(tgtf0color)。</summary>
    public string TargetF0Color { get; set; } = "red";
}
