using Avalonia;

namespace SetParam.App;

internal static class Program
{
    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args)
    {
        // 启动计时从 Main 的第一行开始（HANDOFF §15 T1）。
        StartupProbe.Begin(args);

        // 无窗口工具模式（T4 波形基准图 / 像素 diff），不初始化 Avalonia。
        if (CliCommands.TryRun(args))
        {
            return;
        }

        AppCommandLine.Parse(args);

        // 常驻插件 daemon：实现 VLabeler 兼容协议，OpenUtau Ctrl+点击可直接跳进来。
        AppServices.StartVLabelerServer();

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace();
}
