using SetParam.Core.OpenUtau;

namespace SetParam.Core.Tests;

public class VLabelerProtocolTests
{
    [Fact]
    public void Heartbeat_IsAnswered()
    {
        var reply = VLabelerProtocol.Handle(
            """{"type":"Heartbeat","sentAt":1700000000000}""",
            out var type,
            out var request);

        Assert.Equal(VLabelerRequestType.Heartbeat, type);
        Assert.Null(request);
        Assert.Contains("Heartbeat", reply, StringComparison.Ordinal);
    }

    [Fact]
    public void OpenOrCreate_ParsesOpenUtauFields()
    {
        const string json = """
        {
          "type": "OpenOrCreate",
          "projectFile": "E:\\Voicebanks\\BaiNi\\_vlabeler.lbp",
          "gotoEntryByName": {
            "parentFolderName": "C5_kuo",
            "entryName": "a BR C5"
          },
          "newProjectArgs": {
            "encoding": "shift_jis",
            "labelerParams": { "useRootDirectory": { "type": "boolean", "value": true } }
          },
          "sentAt": 1700000000000
        }
        """;

        _ = VLabelerProtocol.Handle(json, out var type, out var request);

        Assert.Equal(VLabelerRequestType.OpenOrCreate, type);
        Assert.NotNull(request);
        Assert.Equal(@"E:\Voicebanks\BaiNi\_vlabeler.lbp", request!.ProjectFile);
        Assert.Equal("C5_kuo", request.ParentFolderName);
        Assert.Equal("a BR C5", request.EntryName);
        Assert.Equal("shift_jis", request.EncodingName);
    }

    [Fact]
    public void UnknownType_IsRejectedWithoutThrowing()
    {
        var reply = VLabelerProtocol.Handle("""{"type":"SomethingElse"}""", out var type, out var request);

        Assert.Equal(VLabelerRequestType.Unknown, type);
        Assert.Null(request);
        Assert.Contains("Error", reply, StringComparison.Ordinal);
    }

    [Fact]
    public void InvalidJson_IsRejectedWithoutThrowing()
    {
        var reply = VLabelerProtocol.Handle("{not json", out var type, out var request);

        Assert.Equal(VLabelerRequestType.Unknown, type);
        Assert.Null(request);
        Assert.Contains("Error", reply, StringComparison.Ordinal);
    }
}
