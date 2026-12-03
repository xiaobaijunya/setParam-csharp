using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using SetParam.App.Localization;
using SetParam.Core.Settings;

namespace SetParam.App;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // 在创建任何窗口之前恢复语言，避免先以英文渲染一帧再切换。
            LocalizationService.Initialize(SettingsStore.Load().Appearance.Language);
            desktop.MainWindow = new MainWindow();
        }

        StartupProbe.MarkFrameworkInitialized();
        base.OnFrameworkInitializationCompleted();
    }
}
