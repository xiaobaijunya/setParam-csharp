using SetParam.Core.Audio;
using SetParam.Core.Oto;

namespace SetParam.Core.Dsp;

public sealed record ParamEstimateOptions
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

    // ---- 旧版 estimate(S/E/C/P/O) 开关（proc-setParam.tcl:6165/6189/6236/6283/6300/6352） ----
    // 默认 false = 旧 C# 行为：五个参数全部重算。
    // 置 true = 对应 estimate(X)=0：不重算该参数，后续推导以传入的 existing 值为基准
    // （例如 S=0 时用旧 S 去定位 vot、算 C、算 P 的相对位置）。

    /// <summary>true 时沿用 <c>existing.S</c> 作为左边界，跳过 S 搜索（Tcl <c>if $estimate(S)</c> :6189）。</summary>
    public bool UseExistingS { get; init; }

    /// <summary>true 时沿用 <c>existing.E</c>（Tcl 右边界赋值受 :6252 的 <c>if $estimate(E)</c> 门控）。</summary>
    public bool UseExistingE { get; init; }

    /// <summary>true 时沿用 <c>existing.C</c>；P 的搜索上界仍用该值（Tcl :6319-6325 的 paramS C）。</summary>
    public bool UseExistingC { get; init; }

    /// <summary>true 时沿用 <c>existing.P</c>；O 以它为基准（Tcl :6354 的 paramS P）。</summary>
    public bool UseExistingP { get; init; }

    /// <summary>true 时沿用 <c>existing.O</c>（Tcl <c>if $estimate(O)</c> :6352）。</summary>
    public bool UseExistingO { get; init; }
}

/// <summary>一次 CV 自动推定的结果（秒）。</summary>
public readonly record struct EstimatedParams(double S, double E, double C, double P, double O);

/// <summary>
/// <see cref="ParamEstimator.PreEstimateDetailed"/> 的结果：
/// 改写后的推定选项 + 用于诊断的统计量（与 Tcl <c>preEstimateParam</c> 的局部变量对应）。
/// </summary>
public sealed record PreEstimateResult(
    ParamEstimateOptions Options,
    double CentralF0Hz,
    double CenterPowerDb,
    double CenterMaxPowerDb,
    double CenterMinPowerDb,
    double LeftPowerDb);

/// <summary>
/// 旧版 <c>preEstimateParam</c> 调用的输入开关：
/// <see cref="Enabled"/> 对应 <c>estimate(preEstimateParam)</c>，
/// <see cref="FilteredWav"/> 对应旧版 HPF/LPF 命中时传入的 <c>estimate(tmpWav)</c>。
/// </summary>
public sealed record PreEstimateOptions
{
    /// <summary>false = 不预推定，原样返回 base options。</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>可选：滤波后的 wav；给定时按 Tcl 5637-5670 用它的功率求 vLow。</summary>
    public WavData? FilteredWav { get; init; }
}

/// <summary>
/// 旧版 <c>doEstimateParam</c>（proc-setParam.tcl:6111-6377）的推定：
/// power 序列推 S/E，F0 序列定 vot 后推 C/P/O；
/// <see cref="ParamEstimateOptions"/> 的 UseExisting* 开关对应 estimate(S/E/C/P/O)=0
/// 时“以 oto 旧值为基准”的依赖顺序。逐 wav 的 preEstimateParam 见 <see cref="PreEstimate"/>。
/// </summary>
public static class ParamEstimator
{
    /// <summary>
    /// 旧版 <c>preEstimateParam</c>（proc-setParam.tcl:5490-5678）的逐 wav 预推定，
    /// 返回改写后的选项（<see cref="ParamEstimateOptions.WindowSeconds"/> 与四个功率阈值）。
    /// <para>
    /// Tcl 流程：F0 序列 → 中央 F0 <c>f0cnt</c>（5520-5544）→ 窗长
    /// <c>cut3(2.5/f0cnt)</c>（5561-5567）→ 中央/左端功率统计（5582-5616）→
    /// <c>uttHigh=(pwCnt+pwLeft)/2</c>（5619-5621）、
    /// <c>uttKeep=(pwCntMax-pwCntMin)*4</c>（5624-5626）、
    /// <c>uttLow=0.9*pwLeft+0.1*uttHigh</c>（5629）、
    /// <c>vLow=pwCnt*4/5</c>（5632-5636；给了滤波 wav 时按 5637-5670 重算）。
    /// </para>
    /// <para>
    /// 中央 F0 取 <see cref="PitchRenderer.EstimateF0Series"/> 正帧的中位数（任务指定的
    /// “中央 F0 中位数”口径）；Tcl 是在中点向两侧找第一个有声帧，恒定音高下两者一致。
    /// 统计量不存在时保持 <paramref name="baseOptions"/> 中的原值（Tcl 只在条件成立时覆盖）。
    /// </para>
    /// </summary>
    public static ParamEstimateOptions PreEstimate(
        WavData wav,
        ParamEstimateOptions baseOptions,
        WavData? filteredWav = null,
        bool enabled = true)
        => PreEstimateDetailed(wav, baseOptions, filteredWav, enabled).Options;

    /// <summary>带 <see cref="PreEstimateOptions"/> 的入口（开关 + 可选滤波 wav）。</summary>
    public static ParamEstimateOptions PreEstimate(
        WavData wav,
        ParamEstimateOptions baseOptions,
        PreEstimateOptions preOptions)
    {
        ArgumentNullException.ThrowIfNull(preOptions);
        return PreEstimate(wav, baseOptions, preOptions.FilteredWav, preOptions.Enabled);
    }

    /// <inheritdoc cref="PreEstimate"/>
    /// <param name="enabled">
    /// 对应旧版 <c>estimate(preEstimateParam)</c> 开关：false 时原样返回
    /// <paramref name="baseOptions"/>（不读 wav、不改任何阈值），供调用方逐 wav 决定是否启用。
    /// </param>
    public static PreEstimateResult PreEstimateDetailed(
        WavData wav,
        ParamEstimateOptions? baseOptions = null,
        WavData? filteredWav = null,
        bool enabled = true)
    {
        ArgumentNullException.ThrowIfNull(wav);
        var baseOpt = baseOptions ?? new ParamEstimateOptions();
        if (!enabled)
        {
            return new PreEstimateResult(baseOpt, 0, 0, -1, -1, 0);
        }
        var frame = Math.Max(baseOpt.FrameSeconds, 0.0001);

        // 5511-5544：F0 序列与中央 F0。
        var series = PitchRenderer.EstimateF0Series(
            wav, frame, baseOpt.WindowSeconds, minHz: baseOpt.F0MinHz, maxHz: baseOpt.F0MaxHz);
        var f0 = CentralF0(series);

        // 5561-5567：窗长。cut3 与 Tcl 一样向 0 截到 3 位。
        var window = f0 <= 0 ? 0.02 : OtoMath.Cut3(2.5 / f0);

        var power = PowerAnalyzer.Compute(wav, new PowerOptions
        {
            FrameSeconds = frame,
            WindowSeconds = window,
            PreEmphasis = baseOpt.PreEmphasis,
            Window = baseOpt.Window,
        });
        var (pwCnt, pwCntMax, pwCntMin) = CenterPowerStats(power, frame);
        var pwLeft = LeftPower(power, frame, pwCnt);

        // 5619-5629：只在条件成立时改写，uttLow 无条件按“当前 uttHigh”重算。
        var uttHigh = baseOpt.UttHighDb;
        if (pwCnt > pwLeft)
        {
            uttHigh = OtoMath.Cut3((pwCnt + pwLeft) / 2.0);
        }

        var uttKeep = baseOpt.UttKeepDb;
        if (pwCntMax > 0 && pwCntMin > 0 && pwCntMax > pwCntMin)
        {
            uttKeep = OtoMath.Cut3((pwCntMax - pwCntMin) * 4.0);
        }

        var uttLow = OtoMath.Cut3((0.9 * pwLeft) + (0.1 * uttHigh));

        // 5632-5670：vLow。有滤波 wav 时用滤波后的功率重算；
        // 该路径在中央平均功率低于 20 dB 时提前结束（5660），与未滤波路径不同。
        var vLow = baseOpt.VLowDb;
        if (filteredWav is not null)
        {
            var filteredPower = PowerAnalyzer.Compute(filteredWav, new PowerOptions
            {
                FrameSeconds = frame,
                WindowSeconds = window,
                PreEmphasis = baseOpt.PreEmphasis,
                Window = baseOpt.Window,
            });
            var filteredCenter = CenterPowerAbove20(filteredPower, frame);
            if (filteredCenter > 0)
            {
                vLow = OtoMath.Cut3(filteredCenter * 4.0 / 5.0);
            }
        }
        else if (pwCnt > 0)
        {
            vLow = OtoMath.Cut3(pwCnt * 4.0 / 5.0);
        }

        var adjusted = baseOpt with
        {
            WindowSeconds = window,
            UttHighDb = uttHigh,
            UttKeepDb = uttKeep,
            UttLowDb = uttLow,
            VLowDb = vLow,
        };

        return new PreEstimateResult(adjusted, f0, pwCnt, pwCntMax, pwCntMin, pwLeft);
    }

    /// <summary>5519-5544 的中央 F0：有声帧（&gt;0）的中位数；全无声返回 0。</summary>
    private static double CentralF0(double[] series)
    {
        var voiced = new List<double>();
        foreach (var value in series)
        {
            if (value > 0 && !double.IsNaN(value) && !double.IsInfinity(value))
            {
                voiced.Add(value);
            }
        }

        if (voiced.Count == 0)
        {
            return 0;
        }

        voiced.Sort();
        var middle = voiced.Count / 2;
        return voiced.Count % 2 == 1
            ? voiced[middle]
            : (voiced[middle - 1] + voiced[middle]) / 2.0;
    }

    /// <summary>5581-5601：中点起 0.1 秒内的平均/最大/最小功率（Tcl 的 pwCnt/pwCntMax/pwCntMin）。</summary>
    private static (double Average, double Max, double Min) CenterPowerStats(double[] power, double frame)
    {
        if (power.Length == 0)
        {
            return (0, -1, -1);
        }

        // cnt = int(pwNum / 2 - (0.1 / 2) / frameLength)，Tcl 向 0 截断。
        var center = (int)((power.Length / 2.0) - (0.05 / frame));
        if (center < 0)
        {
            center = 0;
        }

        var sum = 0d;
        var max = -1d;
        var min = -1d;
        var i = 0;
        for (; i < power.Length && (i * frame) < 0.1; i++)
        {
            var pos = center + i;
            if (pos >= power.Length)
            {
                break;
            }

            var now = power[pos];
            sum += now;
            if (max < now || max < 0)
            {
                max = now;
            }

            if (min > now || min < 0)
            {
                min = now;
            }
        }

        if (i > 0)
        {
            sum /= i;
        }

        return (sum, max, min);
    }

    /// <summary>5603-5616：左端 0.05 秒内、低于“中央平均一半”的帧的平均功率。</summary>
    private static double LeftPower(double[] power, double frame, double centerAverage)
    {
        var endThreshold = centerAverage / 2.0;
        var sum = 0d;
        var i = 0;
        for (; i < power.Length && (i * frame) < 0.05; i++)
        {
            var now = power[i];
            if (now >= endThreshold)
            {
                break;
            }

            sum += now;
        }

        return i > 0 ? sum / i : 0;
    }

    /// <summary>5653-5665：滤波 wav 的中央平均功率；遇到 &lt;20 dB 的帧立即停止累计。</summary>
    private static double CenterPowerAbove20(double[] power, double frame)
    {
        if (power.Length == 0)
        {
            return 0;
        }

        var center = (int)((power.Length / 2.0) - (0.05 / frame));
        if (center < 0)
        {
            center = 0;
        }

        var sum = 0d;
        var i = 0;
        for (; i < power.Length && (i * frame) < 0.1; i++)
        {
            var pos = center + i;
            if (pos >= power.Length)
            {
                break;
            }

            var now = power[pos];
            if (now < 20)
            {
                break;
            }

            sum += now;
        }

        return i > 0 ? sum / i : 0;
    }

    /// <summary>
    /// 旧版 <c>doEstimateParam</c> 的推定主体（proc-setParam.tcl:6111-6377）。
    /// <paramref name="existing"/> 是当前 oto 行已有的参数（秒）；配合
    /// <see cref="ParamEstimateOptions.UseExistingS"/> 等开关，实现
    /// <c>estimate(X)=0</c> 时“以 oto 中已有 X 为基准”的旧版依赖顺序（:6165-6357）。
    /// 不传 existing、开关全 false 时行为与旧实现一致。
    /// </summary>
    public static EstimatedParams Estimate(
        WavData wav,
        string fileName = "",
        ParamEstimateOptions? options = null,
        EstimatedParams? existing = null)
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

        // 老版 estimate(S/E/C/P/O) 开关：true = 该参数保持 oto 旧值，不重算。
        var estimateS = !options.UseExistingS;
        var estimateE = !options.UseExistingE;
        var estimateC = !options.UseExistingC;
        var estimateP = !options.UseExistingP;
        var estimateO = !options.UseExistingO;

        var uttLength = Math.Max((int)(options.UttLengthSeconds / frame), 1);
        var silLength = Math.Max((int)(options.SilenceLengthSeconds / frame), 0);
        var s = estimateS ? 0d : existing?.S ?? 0d;
        var e = estimateE ? wav.DurationSeconds : existing?.E ?? wav.DurationSeconds;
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

            // 6165-6204：S 关闭时保留旧 S，仅跳过左边界搜索。
            if (estimateS)
            {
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

            // 6236-6257：E 关闭时保留旧 E，否则用“旧/新 S”比较后的 tm。
            if (estimateE)
            {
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
        }

        // 6169-6170：C 初始值；不重算时沿用旧 C（P 的搜索上界仍用它，见 6319-6325）。
        var consonant = estimateC
            ? Math.Max(options.MinConsonant, 0)
            : existing?.C ?? Math.Max(options.MinConsonant, 0);
        var preUtterance = estimateP ? s : existing?.P ?? s;
        var overlap = estimateO ? s : existing?.O ?? s;
        var fileId = StripWavExtension(fileName);

        // 6260-6341：C/P 的 F0 与功率依赖。vot 起点取 paramS(S)，即 estimate(S)=0 时的旧 S。
        if (power.Length > 0 && (estimateC || estimateP))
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

            // 6283-6297：只用旧/新 S 定位子音部；C 关闭时保留旧 C。
            if (estimateC)
            {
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
            }

            // 6300-6341：P 关闭时保留旧 P（O 随后以它为基准）。
            if (estimateP)
            {
                // 旧版只在 P 推定阶段用 HPF/LPF 滤波后的功率（6303-6316）。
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

                // 6343-6348：子音部补正只在 C 开启时执行，但使用（可能是旧的）P。
                if (estimateC && e - preUtterance > 0.6 && consonant - preUtterance < 0.1)
                {
                    consonant = preUtterance + 0.1;
                }
            }
        }

        // 6351-6363：O 关闭时保留旧 O；否则 O=S，仅在表命中且 P 存在时按比例。
        if (estimateO)
        {
            overlap = s;
            if (options.OverlapPatterns is { Count: > 0 } patterns)
            {
                if (estimateP || existing.HasValue)
                {
                    overlap = OverlapPatternMatcher.ComputeOverlap(
                        s, preUtterance, fileId, patterns, options.OvlRatio);
                }
            }
            else if (IsConsonantStart(fileName) && preUtterance > s)
            {
                // 没有给表时退回“首字符像子音”的旧启发式，保持既有调用方行为。
                overlap = ((preUtterance - s) * options.OvlRatio) + s;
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
