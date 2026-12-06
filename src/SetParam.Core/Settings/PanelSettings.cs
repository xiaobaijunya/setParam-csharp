namespace SetParam.Core.Settings;

/// <summary>波形面板设置（旧版：纵轴最大值、采样率显示）。</summary>
public sealed class WaveformSettings
{
    public int Scale { get; set; } = 32768;
}

/// <summary>频谱面板设置（旧版“详细设置 → 频谱”）。</summary>
public sealed class SpectrumSettings
{
    public int FftLength { get; set; } = 512;
    public int WindowLength { get; set; } = 128;
    public string Window { get; set; } = "Hamming";
    public double TopFrequency { get; set; } = 8000;
    public double PreEmphasis { get; set; } = 0.97;
    public double Brightness { get; set; }
    public double Contrast { get; set; }
    public string Colormap { get; set; } = "Grey";
}

/// <summary>F0 面板设置（旧版“详细设置 → F0”）。</summary>
public sealed class F0Settings
{
    public string Method { get; set; } = "pYIN";
    public double FrameSeconds { get; set; } = 0.01;
    public double WindowSeconds { get; set; } = 0.01;
    public double MinHz { get; set; } = 60;
    public double MaxHz { get; set; } = 800;

    /// <summary>
    /// 旧版 f0(showMin)/f0(showMax)：F0 面板显示范围（Hz），默认 60/400
    /// （globalVar.tcl:148-149 `set f0(showMax) 400` / `set f0(showMin) 60`），
    /// 与提取范围 MinHz/MaxHz（默认 60/800，globalVar.tcl:146-147）相互独立。
    /// 仍为 double 而非 double?：旧 settings.json 里的 0 表示“未设置”，
    /// SettingsWindow 的 `> 0` 分支保留该哨兵语义；新实例不再产生 0。
    /// </summary>
    public double ShowMinHz { get; set; } = 60;

    public double ShowMaxHz { get; set; } = 400;

    public bool FixRange { get; set; } = true;
    public bool ShowToneLines { get; set; }
    public bool ShowTargetLine { get; set; }
    public double TargetHz { get; set; } = 440;
    public string Unit { get; set; } = "Semitone";
}
