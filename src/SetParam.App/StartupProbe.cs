using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace SetParam.App;

/// <summary>
/// 启动计时打点（HANDOFF §4 / §15 T1）。
/// 计时区间：<see cref="Begin"/>（Main 第一行）→ 首帧 <c>Window.Render</c> 完成。
/// 每次启动追加一行到 <c>%LOCALAPPDATA%\setParam\startup.log</c>；
/// 传 <c>--benchmark-startup</c> 时记录后立即退出，便于脚本跑 20 次取 P95。
/// </summary>
internal static class StartupProbe
{
    private const string BenchmarkSwitch = "--benchmark-startup";
    private const string LogPathSwitch = "--startup-log";

    private static readonly Stopwatch Clock = Stopwatch.StartNew();

    private static long _frameworkInitMs = -1;
    private static long _firstFrameMs = -1;
    private static string? _logPathOverride;
    private static int _written;

    /// <summary>是否为自动化基准模式（记录完首帧立即退出）。</summary>
    public static bool BenchmarkMode { get; private set; }

    /// <summary>进程是否以 NativeAOT 方式运行（AOT 下不支持动态代码）。</summary>
    public static bool IsAot => !RuntimeFeature.IsDynamicCodeSupported;

    public static string ModeName => IsAot ? "aot" : "jit";

    public static long FrameworkInitMs => Interlocked.Read(ref _frameworkInitMs);

    public static long FirstFrameMs => Interlocked.Read(ref _firstFrameMs);

    /// <summary>必须在 Main 的第一条语句调用。</summary>
    public static void Begin(string[] args)
    {
        BenchmarkMode = Array.Exists(args, a => string.Equals(a, BenchmarkSwitch, StringComparison.Ordinal));
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], LogPathSwitch, StringComparison.Ordinal))
            {
                _logPathOverride = args[i + 1];
            }
        }
    }

    /// <summary>Avalonia 框架初始化完成（App.OnFrameworkInitializationCompleted）。</summary>
    public static void MarkFrameworkInitialized()
        => Interlocked.CompareExchange(ref _frameworkInitMs, Clock.ElapsedMilliseconds, -1);

    /// <summary>首帧渲染完成。只记录第一次；可在渲染线程调用。</summary>
    public static void MarkFirstFrame()
        => Interlocked.CompareExchange(ref _firstFrameMs, Clock.ElapsedMilliseconds, -1);

    /// <summary>把本次启动数据写入日志。可在任意线程调用，只会写一次。</summary>
    public static void WriteLog()
    {
        if (Interlocked.Exchange(ref _written, 1) != 0)
        {
            return;
        }

        var line = string.Create(
            CultureInfo.InvariantCulture,
            $"{DateTimeOffset.UtcNow:O} mode={ModeName} framework_init_ms={FrameworkInitMs} first_frame_ms={FirstFrameMs} pid={Environment.ProcessId}{Environment.NewLine}");

        try
        {
            var path = _logPathOverride ?? GetDefaultLogPath();
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.AppendAllText(path, line, Encoding.UTF8);
        }
        catch (IOException)
        {
            // 打点失败不能影响启动。
        }
        catch (UnauthorizedAccessException)
        {
            // 同上。
        }
    }

    private static string GetDefaultLogPath()
    {
        var baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(baseDir, "setParam", "startup.log");
    }
}
