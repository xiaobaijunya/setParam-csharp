namespace SetParam.Core.Oto;

/// <summary>
/// oto.ini 备份（HANDOFF §5.4 的简化版）：保存前把现有文件轮转为
/// <c>setParam-backup.ini</c> / <c>setParam-backup.1.ini</c>（保留 2 代）。
/// </summary>
public static class OtoBackup
{
    public static void BackupBeforeSave(string otoPath)
    {
        ArgumentException.ThrowIfNullOrEmpty(otoPath);
        if (!File.Exists(otoPath))
        {
            return;
        }

        var dir = Path.GetDirectoryName(otoPath)!;
        var first = Path.Combine(dir, "setParam-backup.1.ini");
        var current = Path.Combine(dir, "setParam-backup.ini");

        if (File.Exists(current))
        {
            File.Copy(current, first, overwrite: true);
        }

        File.Copy(otoPath, current, overwrite: true);
    }
}
