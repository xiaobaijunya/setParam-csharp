namespace SetParam.Core.Dsp;

/// <summary>频谱面板参数（对应旧版“详细设置 → 频谱”）。</summary>
public sealed class SpectrogramOptions
{
    public int FftLength { get; set; } = 512;
    public int WindowLength { get; set; } = 128;
    public string Window { get; set; } = "Hamming";
    public double TopFrequency { get; set; } = 8000;
    public double PreEmphasis { get; set; } = 0.97;
    public double Brightness { get; set; }
    public double Contrast { get; set; }
    public string Colormap { get; set; } = "Grey";

    public SpectrogramOptions Clone() => (SpectrogramOptions)MemberwiseClone();
}
