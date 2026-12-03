namespace SetParam.App;

/// <summary>进程级共享服务（插件 daemon 生命周期）。</summary>
internal static class AppServices
{
    public static VLabelerServer? VLabeler { get; private set; }

    public static void StartVLabelerServer()
    {
        var server = new VLabelerServer();
        if (server.TryStart())
        {
            VLabeler = server;
        }
        else
        {
            server.Dispose();
        }
    }
}
