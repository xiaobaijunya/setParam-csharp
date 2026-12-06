using SetParam.Core.Audio;

namespace SetParam.Core.Dsp;

public sealed class ParamEstimateOptions
{
    public double FrameSeconds { get; init; } = 0.002;

    /// <summary>旧版 estimate(minC)：子音部最小值（秒）。</summary>
    public double MinConsonant { get; init; } = 0.001;

    public double UttHighDb { get; init; } = 28;

    public double UttLowDb { get; init; } = 28;

    public double UttKeepDb { get; init; } = 5;

    /// <summary>发声判定需要的连续时长（秒）。</summary>
    public double UttLengthSeconds { get; init; } = 0.05;

    /// <summary>静音判定需要的连续时长（秒）。</summary>
    public double SilenceLengthSeconds { get; init; } = 0.0;

    /// <summary>旧版 <c>power(windowLength)</c> / <c>f0(windowLength)</c>：0.01 秒（globalVar.tcl:96,145）。</summary>
    public double WindowSeconds { get; init; } = 0.01;

    /// <summary>旧版 estimate(ovl)：先行发声到重叠位置的比例。</summary>
    public double OvlRatio { get; init; } = 0.4;

    /// <summary>旧版 power(vLow)：母音功率阈值。</summary>
    public double VLowDb { get; init; } = 40;

    public double PreEmphasis { get; init; } = 0.97;

    public string Window { get; init; } = "Hanning";

    /// <summary>
    /// 旧版 <c>estimate(hpfPattern)</c>：首字符命中该列表时用
    /// <see cref="HighPassCoefficients"/> 做 FIR，再重算功率定 P（null/空 = 不滤波）。
    /// </summary>
    public IReadOnlyList<string>? HighPassPatterns { get; init; }

    /// <summary>旧版 <c>estimate(lpfPattern)</c>；判定顺序 LPF 优先于 HPF。</summary>
    public IReadOnlyList<string>? LowPassPatterns { get; init; }

    /// <summary>HPF 的 FIR 系数（<c>tools/hpf-2500-31.txt</c>）。</summary>
    public IReadOnlyList<double>? HighPassCoefficients { get; init; }

    /// <summary>LPF 的 FIR 系数（<c>tools/lpf-4000-31.txt</c>）。</summary>
    public IReadOnlyList<double>? LowPassCoefficients { get; init; }

    /// <summary>
    /// 旧版 <c>estimate-ovlPattern.txt</c> 的前缀表：文件名前缀命中时才应用 OvlRatio。
    /// 为 null 时退回旧的“别名首字符猜测”行为。
    /// </summary>
    public IReadOnlyList<string>? OverlapPatterns { get; init; }

    /// <summary>旧版 <c>f0(min)</c>：F0 提取范围下限（globalVar.tcl:147）。</summary>
    public double F0MinHz { get; init; } = 60;

    /// <summary>旧版 <c>f0(max)</c>：F0 提取范围上限（globalVar.tcl:146）。</summary>
    public double F0MaxHz { get; init; } = 800;
}

/// <summary>一次 CV 自动推定的结果（秒）。</summary>
public readonly record struct EstimatedParams(double S, double E, double C, double P, double O);

/// <summary>
/// 旧版 <c>doEstimateParam</c> 的第一段：从 power 系列推 S/E。
/// C 先取 <see cref="ParamEstimateOptions.MinConsonant"/>，P/O 暂为 0；
/// F0 相关的 C/P/O 细化后续再补。
/// </summary>
public static class ParamEstimator
{
    public static EstimatedParams Estimate(WavData wav, string fileName = "", ParamEstimateOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(wav);
        options ??= new ParamEstimateOptions();
        var frame = Math.Max(options.FrameSeconds, 0.0001);
        var power = PowerAnalyzer.Compute(wav, new PowerOptions
        {
            FrameSeconds = frame,
            WindowSeconds = options.WindowSeconds,
            PreEmphasis = options.PreEmphasis,
            Window = options.Window,
        });

        var uttLength = Math.Max((int)(options.UttLengthSeconds / frame), 1);
        var silLength = Math.Max((int)(options.SilenceLengthSeconds / frame), 0);
        var s = 0d;
        var e = wav.DurationSeconds;
        var uttS = 0;
        var uttE = power.Length - 1;
        var center = 0;
        var average = 0d;

        if (power.Length > 0)
        {
            var run = 0;
            for (var i = 0; i < power.Length; i++)
            {
                run = power[i] >= options.UttHighDb ? run + 1 : 0;
                if (run >= uttLength + 1)
                {
                    uttS = i;
                    break;
                }
            }

            run = 0;
            for (var k = uttS; k > 0; k--)
            {
                if (power[k] <= options.UttLowDb)
                {
                    if (run >= silLength)
                    {
                        s = k * frame;
                        break;
                    }

                    run++;
                }
                else
                {
                    run = 0;
                }
            }

            run = 0;
            for (var i = power.Length - 1; i > uttS; i--)
            {
                run = power[i] >= options.UttHighDb ? run + 1 : 0;
                if (run >= uttLength + 1)
                {
                    uttE = i;
                    break;
                }
            }

            center = (uttE + uttS) / 2;
            var count = 0;
            var sum = 0d;
            for (var i = Math.Min(center + 1, power.Length - 1); i <= uttE && count < 15; i++)
            {
                sum += power[i];
                count++;
            }

            for (var i = center; i >= uttS && count < 30; i--)
            {
                sum += power[i];
                count++;
            }

            average = count > 0 ? sum / count : 0;
            var threshold = options.UttKeepDb / 2;

            var j = center;
            for (; j <= uttE; j++)
            {
                if (average - power[j] > threshold)
                {
                    break;
                }
            }

            var j2 = uttE;
            for (; j2 > center; j2--)
            {
                if (power[j2] > average)
                {
                    break;
                }
            }

            if (j2 > j)
            {
                j = j2;
            }

            var candidate = j * frame;
            e = s < candidate ? candidate : s;
            e = Math.Min(e, wav.DurationSeconds);
        }

        var consonant = Math.Max(options.MinConsonant, 0);
        var preUtterance = s;
        var overlap = s;
        var fileId = StripWavExtension(fileName);

        if (power.Length > 0)
        {
            var f0 = PitchRenderer.EstimateF0Series(
            wav, frame, options.WindowSeconds, minHz: options.F0MinHz, maxHz: options.F0MaxHz);
            var startFrame = (int)Math.Round(s / frame);
            var vot = Math.Clamp(startFrame, 0, Math.Max(f0.Length - 1, 0));
            while (vot < f0.Length && f0[vot] <= 0)
            {
                vot++;
            }

            var votSec = vot * frame;
            center = (uttE + uttS) / 2;
            var votPw = (int)(votSec / frame);

            var j = center;
            for (; j >= uttS && j > votPw; j--)
            {
                if (average - power[j] > options.UttKeepDb / 2)
                {
                    break;
                }
            }

            var cTime = j * frame;
            consonant = Math.Max(cTime, s + Math.Max(options.MinConsonant, 0));

            // 旧版只在 P 推定阶段用 HPF/LPF 滤波后的功率（proc-setParam.tcl:6303-6316）：
            // S/E/C 仍用原始功率；这里按需生成滤波 wav 与滤波功率。
            var filteredPower = power;
            var filterKind = EstimatePowerFilters.Select(fileId, options.LowPassPatterns, options.HighPassPatterns);
            var coefficients = filterKind switch
            {
                PowerFilterKind.HighPass => options.HighPassCoefficients,
                PowerFilterKind.LowPass => options.LowPassCoefficients,
                _ => null,
            };

            if (filterKind != PowerFilterKind.None && coefficients is { Count: > 0 })
            {
                var filteredWav = FirFilter.Apply(wav, coefficients);
                filteredPower = PowerAnalyzer.Compute(filteredWav, new PowerOptions
                {
                    FrameSeconds = frame,
                    WindowSeconds = options.WindowSeconds,
                    PreEmphasis = options.PreEmphasis,
                    Window = options.Window,
                });
            }

            var pFrame = Math.Max((int)(votSec / frame), 0);
            while (pFrame < filteredPower.Length && pFrame * frame < consonant && filteredPower[pFrame] < options.VLowDb)
            {
                pFrame++;
            }

            var pTime = pFrame * frame;
            preUtterance = pTime <= consonant ? pTime : consonant;
            if (e - preUtterance > 0.6 && consonant - preUtterance < 0.1)
            {
                consonant = preUtterance + 0.1;
            }

            // 旧版 O 推定（proc-setParam.tcl:6352）：只在前缀命中 estimate-ovlPattern.txt 时应用 ovl 比例；
            // 没有给表时退回“首字符像子音”的旧启发式，保持既有调用方行为。
            if (options.OverlapPatterns is { Count: > 0 } patterns)
            {
                overlap = OverlapPatternMatcher.ComputeOverlap(s, preUtterance, fileId, patterns, options.OvlRatio);
            }
            else
            {
                overlap = s;
                if (IsConsonantStart(fileName) && preUtterance > s)
                {
                    overlap = ((preUtterance - s) * options.OvlRatio) + s;
                }
            }
        }

        return new EstimatedParams(s, e, consonant, preUtterance, overlap);
    }

    /// <summary>旧版 fid：文件名去掉第一个 <c>.wav</c> 之后的部分。</summary>
    private static string StripWavExtension(string fileName)
    {
        if (string.IsNullOrEmpty(fileName))
        {
            return string.Empty;
        }

        var index = fileName.IndexOf(".wav", StringComparison.OrdinalIgnoreCase);
        return index > 0 ? fileName[..index] : fileName;
    }

    private static bool IsConsonantStart(string fileName)
    {
        if (string.IsNullOrEmpty(fileName))
        {
            return false;
        }

        var c = char.ToLowerInvariant(fileName[0]);
        if (c is 'a' or 'i' or 'u' or 'e' or 'o' or 'n')
        {
            return false;
        }

        if (c is >= 'a' and <= 'z')
        {
            return true;
        }

        return c is not ('あ' or 'い' or 'う' or 'え' or 'お' or 'ん' or 'ー' or 'ア' or 'イ' or 'ウ' or 'エ' or 'オ' or 'ン');
    }
}
