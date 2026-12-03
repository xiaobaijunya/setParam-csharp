using System.Text;
using SetParam.Core.Oto;

namespace SetParam.Core.Tests;

internal static class TestPaths
{
    public static string TestData(string name)
        => Path.Combine(AppContext.BaseDirectory, "TestData", name);

    public static Encoding EncodingFor(string name) => name switch
    {
        "shift_jis" => OtoEncodings.ShiftJis,
        "gbk" => OtoEncodings.Gbk,
        "utf-8" => OtoEncodings.Utf8,
        "utf-8-bom" => OtoEncodings.Utf8,
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "未知测试编码"),
    };
}
