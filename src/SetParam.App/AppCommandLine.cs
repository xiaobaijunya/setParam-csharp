namespace SetParam.App;

/// <summary>普通桌面启动时识别的参数（插件模式后续单独扩展）。</summary>
internal static class AppCommandLine
{
    public static string? WavPath { get; private set; }

    public static string? VoicebankPath { get; private set; }

    public static void Parse(string[] args)
    {
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], "--wav", StringComparison.Ordinal))
            {
                WavPath = args[i + 1];
            }
            else if (string.Equals(args[i], "--voicebank", StringComparison.Ordinal))
            {
                VoicebankPath = args[i + 1];
            }
        }
    }
}
