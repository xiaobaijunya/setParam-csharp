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

    /// <summary>旧版 f0(showMinFreq)/f0(showMaxFreq)：F0 面板显示范围（Hz），0 = 沿用 MinHz/MaxHz。</summary>
    public double ShowMinHz { get; set; }

    public double ShowMaxHz { get; set; }

    public bool FixRange { get; set; } = true;
    public bool ShowToneLines { get; set; }
    public bool ShowTargetLine { get; set; }
    public double TargetHz { get; set; } = 440;
    public string Unit { get; set; } = "Semitone";
}
