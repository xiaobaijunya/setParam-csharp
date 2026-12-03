using System.Text.Json;

namespace SetParam.Core.Settings;

/// <summary>
/// 设置的持久化骨架：<c>%LOCALAPPDATA%\setParam\settings.json</c>。
/// 使用源生成 JSON（AOT 兼容）；文件损坏时返回默认设置而不是让程序启动失败。
/// </summary>
public static class SettingsStore
{
    /// <summary>默认配置文件路径。</summary>
    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "setParam",
        "settings.json");

    /// <summary>读取设置；文件不存在或解析失败时返回默认值。</summary>
    public static SetParamSettings Load(string? path = null)
    {
        path ??= DefaultPath;

        try
        {
            if (!File.Exists(path))
            {
                return new SetParamSettings();
            }

            return JsonSerializer.Deserialize(File.ReadAllText(path), SettingsJsonContext.Default.SetParamSettings)
                ?? new SetParamSettings();
        }
        catch (JsonException)
        {
            return new SetParamSettings();
        }
        catch (IOException)
        {
            return new SetParamSettings();
        }
    }

    /// <summary>保存设置（目录不存在时自动创建）。</summary>
    public static void Save(SetParamSettings settings, string? path = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        path ??= DefaultPath;

        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var json = JsonSerializer.Serialize(settings, SettingsJsonContext.Default.SetParamSettings);

        // 先写临时文件再替换，避免写到一半崩溃留下坏配置。
        var temp = path + ".tmp";
        File.WriteAllText(temp, json);
        File.Move(temp, path, overwrite: true);
    }
}
