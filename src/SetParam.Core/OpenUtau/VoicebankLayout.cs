using SetParam.Core.Oto;

namespace SetParam.Core.OpenUtau;

/// <summary>声库里的一个 oto.ini（一个音阶目录 = 一个标签页）。</summary>
public sealed record VoicebankOtoSet(string Name, string Directory, OtoFile File)
{
    /// <summary>该 oto.ini 里第一个条目的 wav 全路径；没有条目时为 null。</summary>
    public string? FirstWavPath => File.Entries.Count == 0
        ? null
        : Path.Combine(Directory, File.Entries[0].FileName);
}

public sealed record VoicebankScanResult(
    string Root,
    IReadOnlyList<VoicebankOtoSet> Sets,
    IReadOnlyList<string> Errors);

/// <summary>
/// 声库目录结构：根目录 = <c>character.txt</c> / <c>character.yaml</c> 所在目录
/// （OpenUtau <c>VoicebankLoader</c> 的规则）；根目录下递归收集所有 oto.ini。
/// 没有 character 文件时退回当前 oto 目录（用户确认）。
/// </summary>
public static class VoicebankLayout
{
    private static readonly string[] CharacterFiles = ["character.txt", "character.yaml"];

    /// <summary>从 oto 所在目录向上找声库根；找不到时返回 <paramref name="startDirectory"/>。</summary>
    public static string ResolveRoot(string startDirectory)
    {
        ArgumentException.ThrowIfNullOrEmpty(startDirectory);

        var current = new DirectoryInfo(Path.GetFullPath(startDirectory));
        while (current is not null)
        {
            if (CharacterFiles.Any(name => File.Exists(Path.Combine(current.FullName, name))))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        return Path.GetFullPath(startDirectory);
    }

    /// <summary>
    /// 加载根目录下所有 oto.ini，按相对路径命名（根目录为空串）。
    /// <para>
    /// 与旧版 <c>readParamFile</c> 一致，必须同时读取同名 <c>*-comment.txt</c>
    /// （proc-setParam.tcl:7105 <c>readCommentFile</c>）；否则保存时
    /// <c>OtoFile.Save(writeComments: true)</c> 会用空注释覆盖已有注释文件（P0）。
    /// 注释文件按 oto 逐个读取，多 set 扫描时只是多一次小文件读取。
    /// </para>
    /// </summary>
    /// <param name="skipMissingWav">
    /// 是否跳过 wav 不存在的条目并记 warning，默认 true（旧版 <c>readParamFile</c> 的
    /// proc-setParam.tcl:6980；跳过的行通过 <see cref="OtoFile.Warnings"/> 暴露）。
    /// 传 false 时保持“读取即完整往返”的诊断/合并用途。
    /// </param>
    public static VoicebankScanResult LoadAll(string root, bool skipMissingWav = true)
    {
        ArgumentException.ThrowIfNullOrEmpty(root);
        root = Path.GetFullPath(root);

        var sets = new List<VoicebankOtoSet>();
        var errors = new List<string>();

        if (!Directory.Exists(root))
        {
            return new VoicebankScanResult(root, sets, [$"目录不存在：{root}"]);
        }

        IEnumerable<string> files;
        try
        {
            files = Directory.EnumerateFiles(root, "oto.ini", SearchOption.AllDirectories);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new VoicebankScanResult(root, sets, [$"枚举失败：{ex.Message}"]);
        }

        foreach (var path in files)
        {
            try
            {
                var encoding = EncodingDetector.DetectFile(path);
                var oto = OtoFile.Load(path, encoding.Encoding, loadComments: true, skipMissingWav: skipMissingWav);
                var dir = Path.GetDirectoryName(path)!;
                var name = Path.GetRelativePath(root, dir).Replace('\\', '/');
                if (name == ".")
                {
                    name = string.Empty;
                }

                // 旧版 readParamFile 对 v(recList) 剩余项（目录有 wav、oto 无行）会汇总提示
                // （proc-setParam.tcl:7059-7068）。这里只登记 warning；补行由调用方
                // 决定是否调用 OtoFile.AddMissingWavEntries，避免加载时静默改数据。
                var entryNames = new HashSet<string>(
                    oto.Entries.Select(e => e.FileName), StringComparer.OrdinalIgnoreCase);
                foreach (var wav in Directory.EnumerateFiles(dir, "*.wav", SearchOption.TopDirectoryOnly))
                {
                    var wavName = Path.GetFileName(wav);
                    if (!entryNames.Contains(wavName))
                    {
                        oto.AddWarning($"wav 没有对应的 oto 行：{wavName}");
                    }
                }

                sets.Add(new VoicebankOtoSet(name, dir, oto));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                errors.Add($"{path}: {ex.Message}");
            }
        }

        sets.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
        return new VoicebankScanResult(root, sets, errors);
    }

    /// <summary>把 OpenUtau 的 <c>parentFolderName</c> 规范化成我们的 Set.Name（斜杠统一、去掉首尾斜杠）。</summary>
    public static string NormalizeSetName(string? name)
        => (name ?? string.Empty).Replace('\\', '/').Trim('/');
}
