using System.Text.Json;

namespace SetParam.Core.Settings;

/// <summary>
/// 界面状态的持久化：<c>%LOCALAPPDATA%\setParam\ui-state.json</c>。
/// 与 <see cref="SettingsStore"/>（settings.json）完全独立：
/// 删除 ui-state.json 会把窗口尺寸/分栏/列宽/面板显隐恢复成默认，而详细设置不受影响。
/// 读取失败（不存在、损坏、无权限）一律退回默认界面，保证启动路径不抛异常。
/// </summary>
public static class UiStateStore
{
    /// <summary>默认界面状态文件路径。</summary>
    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "setParam",
        "ui-state.json");

    /// <summary>读取界面状态；文件不存在、不可读或解析失败时返回默认值。</summary>
    public static UiStateSettings Load(string? path = null)
    {
        path ??= DefaultPath;

        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(path), UiStateJsonContext.Default.UiStateSettings)
                ?? new UiStateSettings();
        }
        catch (JsonException)
        {
            return new UiStateSettings();
        }
        catch (IOException)
        {
            return new UiStateSettings();
        }
        catch (UnauthorizedAccessException)
        {
            return new UiStateSettings();
        }
        catch (NotSupportedException)
        {
            return new UiStateSettings();
        }
    }

    /// <summary>保存界面状态；写盘失败不抛异常，只返回 false。</summary>
    public static bool TrySave(UiStateSettings state, string? path = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        path ??= DefaultPath;

        var temp = path + ".tmp";
        try
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var json = JsonSerializer.Serialize(state, UiStateJsonContext.Default.UiStateSettings);

            // 先写临时文件再替换，避免写到一半崩溃留下坏文件。
            File.WriteAllText(temp, json);
            File.Move(temp, path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException
                                       or UnauthorizedAccessException
                                       or NotSupportedException
                                       or System.Security.SecurityException)
        {
            TryDelete(temp);
            return false;
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // 清不掉临时文件也不影响主流程。
        }
    }
}
