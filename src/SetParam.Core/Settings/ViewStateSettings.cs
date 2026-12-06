namespace SetParam.Core.Settings;

/// <summary>
/// 旧版 <c>saveSettings</c>（proc-setParam.tcl:4990-5040）里随 <c>v()</c> 一起持久化的
/// 运行时状态：面板显隐/高度、setS/setP、minusO、blankBroom、cutBlank、timingAdj、
/// clickPlayRange、显示单位与 BPM、alpha、alwaysOnTop、sampleRate。
/// 默认值对齐 <c>globalVar.tcl</c>（以及 setParam.tcl 里的 v(...) 初值）。
/// </summary>
public sealed class ViewStateSettings
{
    /// <summary>旧版 v(showWave)：波形面板显隐，默认 true。</summary>
    public bool ShowWave { get; set; } = true;

    /// <summary>旧版 v(showSpec)：频谱面板显隐，默认 false。</summary>
    public bool ShowSpectrum { get; set; }

    /// <summary>旧版 v(showPow)：能量面板显隐，默认 false。</summary>
    public bool ShowPower { get; set; }

    /// <summary>旧版 v(showF0)：F0 面板显隐，默认 false。</summary>
    public bool ShowF0 { get; set; }

    /// <summary>旧版 v(waveh)：波形面板高度，默认 100。</summary>
    public int WaveHeight { get; set; } = 100;

    /// <summary>旧版 v(spech)：频谱面板高度，默认 140。</summary>
    public int SpectrumHeight { get; set; } = 140;

    /// <summary>旧版 v(powh)：能量面板高度，默认 100。</summary>
    public int PowerHeight { get; set; } = 100;

    /// <summary>旧版 v(f0h)：F0 面板高度，默认 100。</summary>
    public int F0Height { get; set; } = 100;

    /// <summary>旧版 v(setS)：1=左空白改变时保持其它参数绝对位置，默认 true。</summary>
    public bool SetS { get; set; } = true;

    /// <summary>旧版 v(setP)：1=先行发声改变时不连带其它参数，默认 true。</summary>
    public bool SetP { get; set; } = true;

    /// <summary>旧版 v(minusO)：Overlap 允许为负，默认 false。</summary>
    public bool AllowNegativeO { get; set; }

    /// <summary>旧版 v(blankBroom)：拖动时推挤其它参数（false=被挡），默认 true。</summary>
    public bool BlankBroom { get; set; } = true;

    /// <summary>旧版 v(cutBlank)：F9 裁切左右空白，默认 false。</summary>
    public bool CutBlankEnabled { get; set; }

    /// <summary>旧版 v(timingAdjMode)：连续发声时机调整模式，默认 false。</summary>
    public bool TimingAdjustMode { get; set; }

    /// <summary>旧版 v(clickPlayRangeMode)：点击空白播放左右最近参数区间，默认 true。</summary>
    public bool ClickPlayRangeMode { get; set; } = true;

    /// <summary>旧版 v(showWhole)：显示整个波形（Time Zoom x1），默认 true。</summary>
    public bool ShowWhole { get; set; } = true;

    /// <summary>旧版 v(timeUnit)=="Bar"：时间轴按小节/拍显示，默认 false（Sec.）。</summary>
    public bool TimeAxisBars { get; set; }

    /// <summary>旧版 v(bpm)，默认 120。</summary>
    public double Bpm { get; set; } = 120;

    /// <summary>旧版 v(bpmOffset)（秒），默认 0。</summary>
    public double BpmOffset { get; set; }

    /// <summary>旧版 v(alpha)：窗口不透明度，默认 1。</summary>
    public double Alpha { get; set; } = 1;

    /// <summary>旧版 v(alwaysOnTop)，默认 false。</summary>
    public bool AlwaysOnTop { get; set; }

    /// <summary>旧版 v(sampleRate)，默认 44100。</summary>
    public int SampleRate { get; set; } = 44100;
}
