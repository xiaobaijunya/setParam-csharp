namespace SetParam.Core.Dsp;

/// <summary>
/// 旧版 Estimator 需要的三份外部资源（proc-setParam.tcl:6083-6132）：
/// <list type="bullet">
/// <item><c>tools/hpf-*.txt</c>：高通 FIR 系数（默认 <c>hpf-2500-31.txt</c>）；</item>
/// <item><c>tools/lpf-*.txt</c>：低通 FIR 系数（默认 <c>lpf-4000-31.txt</c>）；</item>
/// <item><c>estimate-ovlPattern.txt</c>：重叠位置推定的前缀表（CP932/UTF-8）。</item>
/// </list>
/// 主窗口只需 <c>EstimateResources.Load(toolsDirectory)</c> 一次，随后把三个属性直接填进
/// <see cref="ParamEstimateOptions"/>。任何文件缺失/损坏都返回可用的空值，不抛异常，
/// 但会记入 <see cref="Warnings"/> 并由 <see cref="IsEmpty"/> 暴露，便于调用方提示。
/// </summary>
public sealed class EstimateResources
{
    private static readonly double[] NoCoefficients = [];

    /// <summary>全部资源缺失时的空对象：空系数、无重叠前缀表。</summary>
    public static EstimateResources Empty { get; } = new(NoCoefficients, NoCoefficients, null);

    public EstimateResources(
        IReadOnlyList<double> highPassCoefficients,
        IReadOnlyList<double> lowPassCoefficients,
        IReadOnlyList<string>? overlapPatterns,
        IReadOnlyList<string>? warnings = null)
    {
        HighPassCoefficients = highPassCoefficients ?? NoCoefficients;
        LowPassCoefficients = lowPassCoefficients ?? NoCoefficients;
        OverlapPatterns = overlapPatterns;
        Warnings = warnings ?? [];
    }

    /// <summary><c>tools/hpf-*.txt</c> 的 FIR 系数；缺失时为空数组。</summary>
    public IReadOnlyList<double> HighPassCoefficients { get; }

    /// <summary><c>tools/lpf-*.txt</c> 的 FIR 系数；缺失时为空数组。</summary>
    public IReadOnlyList<double> LowPassCoefficients { get; }

    /// <summary><c>estimate-ovlPattern.txt</c> 的前缀表；缺失时为 <c>null</c>（退回旧猜测行为）。</summary>
    public IReadOnlyList<string>? OverlapPatterns { get; }

    /// <summary>
    /// 加载过程中的问题（目录不存在、系数文件缺失/损坏、重叠表缺失等）。
    /// 加载成功时为空。MainWindow 可据此提示“Estimator 资源未随包发布”。
    /// </summary>
    public IReadOnlyList<string> Warnings { get; }

    /// <summary>三份资源全部不可用（HPF/LPF 无系数且无重叠表）。</summary>
    public bool IsEmpty => HighPassCoefficients.Count == 0
                           && LowPassCoefficients.Count == 0
                           && (OverlapPatterns is null || OverlapPatterns.Count == 0);

    /// <summary>
    /// 加载 Estimator 资源，按旧版目录布局依次探测：
    /// <list type="number">
    /// <item><paramref name="toolsDirectory"/> 本身（调用方显式给 tools 目录时）；</item>
    /// <item><paramref name="toolsDirectory"/>\tools（旧版 <c>./tools/*.txt</c>）；</item>
    /// <item><c>AppContext.BaseDirectory</c>\tools（发行包固定布局）。</item>
    /// </list>
    /// 因此现有的 <c>Load(AppContext.BaseDirectory)</c> 调用无需修改即可命中发布目录的 tools 子目录。
    /// <paramref name="patternFile"/> 非空时只从该路径读重叠表。
    /// </summary>
    public static EstimateResources Load(string toolsDirectory, string? patternFile = null)
    {
        var warnings = new List<string>();
        if (string.IsNullOrWhiteSpace(toolsDirectory))
        {
            return new EstimateResources(NoCoefficients, NoCoefficients, null, warnings);
        }

        var directories = BuildProbeDirectories(toolsDirectory);
        if (directories.Count == 0)
        {
            warnings.Add($"资源目录不存在：{toolsDirectory}");
            return new EstimateResources(NoCoefficients, NoCoefficients, null, warnings);
        }

        var highPass = LoadCoefficientsByPattern(directories, "hpf-*.txt");
        if (highPass.Length == 0)
        {
            warnings.Add($"未找到可用的 hpf-*.txt（探测：{string.Join("; ", directories)}）");
        }

        var lowPass = LoadCoefficientsByPattern(directories, "lpf-*.txt");
        if (lowPass.Length == 0)
        {
            warnings.Add($"未找到可用的 lpf-*.txt（探测：{string.Join("; ", directories)}）");
        }

        IReadOnlyList<string>? patterns = null;
        if (string.IsNullOrWhiteSpace(patternFile))
        {
            foreach (var directory in directories)
            {
                var candidate = Path.Combine(directory, "estimate-ovlPattern.txt");
                if (!File.Exists(candidate))
                {
                    continue;
                }

                patterns = TryLoadPatterns(candidate, warnings);
                if (patterns is not null)
                {
                    break;
                }
            }

            if (patterns is null)
            {
                warnings.Add($"未找到 estimate-ovlPattern.txt（探测：{string.Join("; ", directories)}）");
            }
        }
        else
        {
            patterns = TryLoadPatterns(patternFile!, warnings);
            if (patterns is null)
            {
                warnings.Add($"estimate-ovlPattern.txt 读取失败：{patternFile}");
            }
        }

        return new EstimateResources(highPass, lowPass, patterns, warnings);
    }

    private static IReadOnlyList<string>? TryLoadPatterns(string path, List<string> warnings)
    {
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            var patterns = OverlapPatternMatcher.Load(path);
            return patterns.Count > 0 ? patterns : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                       or NotSupportedException or System.Security.SecurityException)
        {
            warnings.Add($"estimate-ovlPattern.txt 读取失败（{path}）：{ex.Message}");
            return null;
        }
    }

    /// <summary>按优先级构造不重复的探测目录列表（保持调用方给的相对顺序）。</summary>
    private static List<string> BuildProbeDirectories(string toolsDirectory)
    {
        var result = new List<string>();
        void Add(string? directory)
        {
            if (string.IsNullOrWhiteSpace(directory))
            {
                return;
            }

            var full = Path.GetFullPath(directory);
            if (Directory.Exists(full) && !result.Contains(full, StringComparer.OrdinalIgnoreCase))
            {
                result.Add(full);
            }
        }

        Add(toolsDirectory);
        Add(Path.Combine(toolsDirectory, "tools"));
        Add(Path.Combine(AppContext.BaseDirectory, "tools"));
        return result;
    }

    /// <summary>
    /// 依次在每个探测目录里找第一个匹配 <paramref name="searchPattern"/> 的系数文件；
    /// 某个目录里第一个文件损坏时继续尝试同目录下一个候选，再尝试后续目录。
    /// </summary>
    private static double[] LoadCoefficientsByPattern(IReadOnlyList<string> directories, string searchPattern)
    {
        foreach (var directory in directories)
        {
            try
            {
                var candidates = Directory.GetFiles(directory, searchPattern, SearchOption.TopDirectoryOnly);
                if (candidates.Length == 0)
                {
                    continue;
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
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException
                                           or NotSupportedException or System.Security.SecurityException)
            {
                // 该目录不可读：继续探测下一个目录。
            }
        }

        return NoCoefficients;
    }
}
