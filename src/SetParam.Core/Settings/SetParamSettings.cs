using System.Text.Json.Serialization;

namespace SetParam.Core.Settings;

/// <summary>应用设置根对象（后续主题/布局/音频设置都挂在这里）。</summary>
public sealed class SetParamSettings
{
    /// <summary>配置结构版本，便于以后迁移。</summary>
    public int Version { get; set; } = 1;

    public EncodingSettings Encoding { get; set; } = new();

    public EditingSettings Editing { get; set; } = new();

    public AppearanceSettings Appearance { get; set; } = new();

    public WaveformSettings Waveform { get; set; } = new();

    public SpectrumSettings Spectrum { get; set; } = new();

    public F0Settings F0 { get; set; } = new();

    public PowerSettings Power { get; set; } = new();

    /// <summary>
    /// 旧版 <c>saveSettings</c> 里随 v() 一起保存的运行时状态
    /// （面板显隐/高度、setS/setP、BPM、alpha 等），见 <see cref="ViewStateSettings"/>。
    /// </summary>
    public ViewStateSettings View { get; set; } = new();

    /// <summary>旧版 v(dirHistory)：最近打开的录音目录，最多 30 个。</summary>
    public List<string> RecentFolders { get; set; } = [];

    /// <summary>旧版 v(pDirHistory)：最近目录的父目录，最多 30 个。</summary>
    public List<string> RecentParentFolders { get; set; } = [];
}

/// <summary>JSON 源生成上下文（HANDOFF §10：AOT 下不能用反射序列化）。</summary>
[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(SetParamSettings))]
[JsonSerializable(typeof(ViewStateSettings))]
internal partial class SettingsJsonContext : JsonSerializerContext
{
}
