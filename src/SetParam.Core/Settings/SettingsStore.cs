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

    /// <summary>读取设置；文件不存在、不可读或解析失败时返回默认值。</summary>
    public static SetParamSettings Load(string? path = null)
    {
        path ??= DefaultPath;

        try
        {
            // 不用 File.Exists 预检：它会把“路径是目录”当成不存在，
            // 也会引入 TOCTOU；直接读并由异常分支统一兜底。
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
        catch (UnauthorizedAccessException)
        {
            // settings.json 存在但当前用户没有读权限（或被目录/只读介质挡住）时不能崩在启动路径上。
            return new SetParamSettings();
        }
        catch (NotSupportedException)
        {
            // 部分特殊路径（如非法字符、非文件设备）会抛 NotSupportedException。
            return new SetParamSettings();
        }
    }

    /// <summary>保存设置（目录不存在时自动创建）。写盘失败不抛异常，只返回 false。</summary>
    public static void Save(SetParamSettings settings, string? path = null) => TrySave(settings, path);

    /// <summary>
    /// 保存设置；成功返回 true。
    /// 目录只读、磁盘满、临时文件被杀软锁住等情况不能把异常抛到 UI/启动路径上
    /// （旧实现会直接让程序在启动时崩掉）。
    /// </summary>
    public static bool TrySave(SetParamSettings settings, string? path = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        path ??= DefaultPath;

        var temp = path + ".tmp";
        try
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var json = JsonSerializer.Serialize(settings, SettingsJsonContext.Default.SetParamSettings);

            // 先写临时文件再替换，避免写到一半崩溃留下坏配置。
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
