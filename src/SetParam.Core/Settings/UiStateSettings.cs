using System.Text.Json.Serialization;

namespace SetParam.Core.Settings;

/// <summary>
/// 界面状态（与 <see cref="SetParamSettings"/> 分开存放，路径见 <see cref="UiStateStore.DefaultPath"/>）：
/// 主窗口尺寸、参数表/波形分栏宽度、表格列宽、四个面板的显隐与高度。
/// 每次界面变化后立即写盘；删掉这个文件就能把界面恢复成默认布局，
/// 不会影响详细设置（频谱/F0/编辑等）里的其它参数。
/// </summary>
public sealed class UiStateSettings
{
    /// <summary>结构版本，便于以后迁移。</summary>
    public int Version { get; set; } = 1;

    /// <summary>主窗口宽度（DIP）；窗口最大化时保留的是还原后的宽度。</summary>
    public double WindowWidth { get; set; } = 1506;

    /// <summary>主窗口高度（DIP）；窗口最大化时保留的是还原后的高度。</summary>
    public double WindowHeight { get; set; } = 560;

    /// <summary>上次退出时主窗口是否为最大化。</summary>
    public bool WindowMaximized { get; set; }

    /// <summary>左侧参数表列宽（DIP）；波形区占剩余宽度。对应 GridSplitter 的位置。</summary>
    public double TableWidth { get; set; } = 812;

    /// <summary>
    /// 参数表各列宽度（DIP），索引 0 是“音频”标题列，其余为 7 个参数列。
    /// 空数组表示使用 <c>TkTable</c> 的默认列宽。
    /// </summary>
    public double[] ColumnWidths { get; set; } = [];

    /// <summary>波形面板显隐（默认 true）。</summary>
    public bool ShowWave { get; set; } = true;

    /// <summary>频谱面板显隐（默认 false）。</summary>
    public bool ShowSpectrum { get; set; }

    /// <summary>能量面板显隐（默认 false）。</summary>
    public bool ShowPower { get; set; }

    /// <summary>F0（音高）面板显隐（默认 false）。</summary>
    public bool ShowF0 { get; set; }

    /// <summary>波形面板高度（DIP，默认 100）。</summary>
    public int WaveHeight { get; set; } = 100;

    /// <summary>频谱面板高度（DIP，默认 140）。</summary>
    public int SpectrumHeight { get; set; } = 140;

    /// <summary>能量面板高度（DIP，默认 100）。</summary>
    public int PowerHeight { get; set; } = 100;

    /// <summary>F0 面板高度（DIP，默认 100）。</summary>
    public int F0Height { get; set; } = 100;
}

/// <summary>UI 状态 JSON 源生成上下文（AOT 兼容）。</summary>
[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(UiStateSettings))]
internal partial class UiStateJsonContext : JsonSerializerContext
{
}
