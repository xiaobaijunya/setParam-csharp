using SetParam.Core.OpenUtau;

namespace SetParam.Core.Tests;

public class VoicebankLayoutTests
{
    [Fact]
    public void ResolveRoot_FindsCharacterTxt()
    {
        var root = CreateVoicebank();
        try
        {
            var sub = Path.Combine(root, "A3");
            Assert.Equal(root, VoicebankLayout.ResolveRoot(sub));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ResolveRoot_WithoutCharacter_ReturnsStartDirectory()
    {
        var dir = Path.Combine(Path.GetTempPath(), "setparam-layout-tests", Guid.NewGuid().ToString("N"), "A3");
        Directory.CreateDirectory(dir);
        try
        {
            Assert.Equal(Path.GetFullPath(dir), VoicebankLayout.ResolveRoot(dir));
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(dir)!, recursive: true);
        }
    }

    [Fact]
    public void LoadAll_CollectsRootAndSubfolderOtoSets()
    {
        var root = CreateVoicebank();
        try
        {
            var result = VoicebankLayout.LoadAll(root, skipMissingWav: false);

            Assert.Equal(2, result.Sets.Count);
            Assert.Contains(result.Sets, s => s.Name == string.Empty);
            var sub = Assert.Single(result.Sets, s => s.Name == "A3");
            Assert.Equal("_あ_BR.wav", sub.File.Entries[0].FileName);
            Assert.Empty(result.Errors);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void NormalizeSetName_UnifiesSlashes()
    {
        Assert.Equal("A3/kuo", VoicebankLayout.NormalizeSetName(@"\A3\kuo/"));
        Assert.Equal(string.Empty, VoicebankLayout.NormalizeSetName(null));
    }

    [Fact]
    public void LoadAll_LoadsCommentFile_AndSaveKeepsItUnchanged()
    {
        // 旧版 readParamFile 末尾调用 readCommentFile（proc-setParam.tcl:7105）；
        // C# 的 VoicebankLayout.LoadAll 曾传 loadComments:false，导致打开声库后注释恒为空，
        // 保存时 saveCommentFile 又因“文件已存在”用空行覆盖（P0 数据丢失，DEV-18/19）。
        var root = Path.Combine(Path.GetTempPath(), "setparam-layout-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var otoPath = Path.Combine(root, "oto.ini");
            File.WriteAllText(
                otoPath,
                "a.wav=あ,0,100,0,200,50\nb.wav=い,0,120,0,220,60\n");
            var commentPath = Path.Combine(root, "oto-comment.txt");
            File.WriteAllText(commentPath, "一行目\n二行目\n");
            File.WriteAllBytes(Path.Combine(root, "a.wav"), []);
            File.WriteAllBytes(Path.Combine(root, "b.wav"), []);

            var result = VoicebankLayout.LoadAll(root);

            var set = Assert.Single(result.Sets);
            Assert.Equal(2, set.File.Entries.Count);
            Assert.Equal("一行目", set.File.Entries[0].Comment);
            Assert.Equal("二行目", set.File.Entries[1].Comment);

            var before = File.ReadAllBytes(commentPath);
            set.File.Save(otoPath);
            Assert.Equal(before, File.ReadAllBytes(commentPath));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void LoadAll_DefaultSkipsMissingWav_AndAddMissingWavEntriesFillsRows()
    {
        // 旧版 readParamFile：wav 不存在 → continue 并汇总 notExistWav（:6980-6983）；
        // 目录里有、oto 没有的 wav → 补空参数行（:7059-7101）。
        var root = Path.Combine(Path.GetTempPath(), "setparam-layout-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            File.WriteAllBytes(Path.Combine(root, "a.wav"), []);
            File.WriteAllBytes(Path.Combine(root, "b.wav"), []);
            File.WriteAllText(Path.Combine(root, "oto.ini"), "a.wav=あ,0,100,0,200,50\n");

            var result = VoicebankLayout.LoadAll(root);

            var set = Assert.Single(result.Sets);
            var entry = Assert.Single(set.File.Entries);
            Assert.Equal("a.wav", entry.FileName);
            Assert.Contains(set.File.Warnings, w => w.Contains("b.wav", StringComparison.Ordinal));

            var added = set.File.AddMissingWavEntries(root, ["b.wav"]);
            Assert.Equal(1, added);
            Assert.Equal(2, set.File.Entries.Count);
            Assert.Equal("b.wav", set.File.Entries[1].FileName);
            Assert.Equal(string.Empty, set.File.Entries[1].Alias);
            Assert.Equal("a.wav=あ,0,100,0,200,50\nb.wav=,,,,,\n", set.File.ToText());
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string CreateVoicebank()
    {
        var root = Path.Combine(Path.GetTempPath(), "setparam-layout-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(root, "A3"));
        File.WriteAllText(Path.Combine(root, "character.txt"), "name=TestSinger\n");
        File.Copy(TestPaths.TestData("jp_cp932_kana.ini"), Path.Combine(root, "oto.ini"));
        File.Copy(TestPaths.TestData("jp_cp932_float.ini"), Path.Combine(root, "A3", "oto.ini"));
        return root;
    }
}
