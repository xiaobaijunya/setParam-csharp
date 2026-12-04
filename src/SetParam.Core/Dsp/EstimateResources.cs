namespace SetParam.Core.Dsp;

/// <summary>
/// 旧版 Estimator 需要的三份外部资源（proc-setParam.tcl:6083-6132）：
/// <list type="bullet">
/// <item><c>tools/hpf-*.txt</c>：高通 FIR 系数（默认 <c>hpf-2500-31.txt</c>）；</item>
/// <item><c>tools/lpf-*.txt</c>：低通 FIR 系数（默认 <c>lpf-4000-31.txt</c>）；</item>
/// <item><c>estimate-ovlPattern.txt</c>：重叠位置推定的前缀表（CP932/UTF-8）。</item>
/// </list>
/// 主窗口只需 <c>EstimateResources.Load(toolsDirectory)</c> 一次，随后把三个属性直接填进
/// <see cref="ParamEstimateOptions"/>。任何文件缺失/损坏都返回可用的空值，不抛异常。
/// </summary>
public sealed class EstimateResources
{
    private static readonly double[] NoCoefficients = [];

    /// <summary>全部资源缺失时的空对象：空系数、无重叠前缀表。</summary>
    public static EstimateResources Empty { get; } = new(NoCoefficients, NoCoefficients, null);

    public EstimateResources(
        IReadOnlyList<double> highPassCoefficients,
        IReadOnlyList<double> lowPassCoefficients,
        IReadOnlyList<string>? overlapPatterns)
    {
        HighPassCoefficients = highPassCoefficients ?? NoCoefficients;
        LowPassCoefficients = lowPassCoefficients ?? NoCoefficients;
        OverlapPatterns = overlapPatterns;
    }

    /// <summary><c>tools/hpf-*.txt</c> 的 FIR 系数；缺失时为空数组。</summary>
    public IReadOnlyList<double> HighPassCoefficients { get; }

    /// <summary><c>tools/lpf-*.txt</c> 的 FIR 系数；缺失时为空数组。</summary>
    public IReadOnlyList<double> LowPassCoefficients { get; }

    /// <summary><c>estimate-ovlPattern.txt</c> 的前缀表；缺失时为 <c>null</c>（退回旧猜测行为）。</summary>
    public IReadOnlyList<string>? OverlapPatterns { get; }

    /// <summary>
    /// 从 <paramref name="toolsDirectory"/> 加载 hpf/lpf 系数；
    /// <paramref name="patternFile"/> 为空时用同目录的 <c>estimate-ovlPattern.txt</c>。
    /// 目录不存在或文件读取失败时对应字段为空，不抛异常。
    /// </summary>
    public static EstimateResources Load(string toolsDirectory, string? patternFile = null)
    {
        if (string.IsNullOrWhiteSpace(toolsDirectory))
        {
            return Empty;
        }

        var highPass = LoadCoefficientsByPattern(toolsDirectory, "hpf-*.txt");
        var lowPass = LoadCoefficientsByPattern(toolsDirectory, "lpf-*.txt");

        var patternsPath = string.IsNullOrWhiteSpace(patternFile)
            ? Path.Combine(toolsDirectory, "estimate-ovlPattern.txt")
            : patternFile!;
        IReadOnlyList<string>? patterns = null;
        try
        {
            if (File.Exists(patternsPath))
            {
                patterns = OverlapPatternMatcher.Load(patternsPath);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                       or NotSupportedException or System.Security.SecurityException)
        {
            patterns = null;
        }

        return new EstimateResources(highPass, lowPass, patterns);
    }

    /// <summary>目录里第一个匹配 <paramref name="searchPattern"/> 的系数文件；没有就返回空数组。</summary>
    private static double[] LoadCoefficientsByPattern(string directory, string searchPattern)
    {
        try
        {
            if (!Directory.Exists(directory))
            {
                return NoCoefficients;
            }

            var candidates = Directory.GetFiles(directory, searchPattern, SearchOption.TopDirectoryOnly);
            if (candidates.Length == 0)
            {
                return NoCoefficients;
            }

            // 旧版文件名固定（hpf-2500-31.txt / lpf-4000-31.txt），多个时按 Ordinal 取第一个可解析的。
            Array.Sort(candidates, StringComparer.Ordinal);
            foreach (var candidate in candidates)
            {
                try
                {
                    var coefficients = FirFilter.LoadCoefficients(candidate);
                    if (coefficients.Length > 0)
                    {
                        return coefficients;
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                               or FormatException or System.Security.SecurityException)
                {
                    // 该文件损坏：继续尝试下一个候选。
                }
            }

            return NoCoefficients;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException
                                       or NotSupportedException or System.Security.SecurityException)
        {
            return NoCoefficients;
        }
    }
}
