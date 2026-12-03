using SetParam.Core.Oto;

namespace SetParam.Core.Tests;

public class OtoBackupTests
{
    [Fact]
    public void BackupBeforeSave_KeepsTwoGenerations()
    {
        var dir = Path.Combine(Path.GetTempPath(), "setparam-backup-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var oto = Path.Combine(dir, "oto.ini");
            File.WriteAllText(oto, "v1");
            OtoBackup.BackupBeforeSave(oto);
            File.WriteAllText(oto, "v2");
            OtoBackup.BackupBeforeSave(oto);

            Assert.Equal("v2", File.ReadAllText(Path.Combine(dir, "setParam-backup.ini")));
            Assert.Equal("v1", File.ReadAllText(Path.Combine(dir, "setParam-backup.1.ini")));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Save_WritesAtomically_AndRoundTrips()
    {
        var dir = Path.Combine(Path.GetTempPath(), "setparam-backup-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "oto.ini");
            var file = OtoFile.Parse("a.wav=a,1,2,3,4,5\n"u8, OtoEncodings.Utf8);
            file.Save(path);

            Assert.True(File.Exists(path));
            Assert.False(File.Exists(path + ".tmp"));
            Assert.Equal("a.wav=a,1,2,3,4,5\n", File.ReadAllText(path));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}
