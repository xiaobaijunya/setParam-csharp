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
            var result = VoicebankLayout.LoadAll(root);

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
