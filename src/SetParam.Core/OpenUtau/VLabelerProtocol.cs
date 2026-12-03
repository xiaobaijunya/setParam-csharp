using System.Text.Json;

namespace SetParam.Core.OpenUtau;

public enum VLabelerRequestType
{
    Unknown,
    Heartbeat,
    OpenOrCreate,
}

/// <summary>OpenUtau 通过 VLabeler 协议发来的“打开/跳转”请求。</summary>
public sealed record VLabelerOpenRequest(
    string ProjectFile,
    string? ParentFolderName,
    string? EntryName,
    string? EncodingName);

/// <summary>
/// OpenUtau 的 VLabeler 协议（<c>OpenUtau/Integrations/VLabelerClient.cs</c>）：
/// ZeroMQ REQ/REP + JSON，地址 tcp://localhost:32342。
/// 这里只负责纯解析/应答，不碰网络和 UI，方便单测。
/// </summary>
public static class VLabelerProtocol
{
    public const int Port = 32342;

    public static string Handle(string json, out VLabelerRequestType type, out VLabelerOpenRequest? openRequest)
    {
        type = VLabelerRequestType.Unknown;
        openRequest = null;

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return "{\"type\":\"Error\",\"message\":\"invalid json\"}";
        }

        using (document)
        {
            var root = document.RootElement;
            var messageType = GetString(root, "type");

            if (string.Equals(messageType, "Heartbeat", StringComparison.OrdinalIgnoreCase))
            {
                type = VLabelerRequestType.Heartbeat;
                return "{\"type\":\"HeartbeatReply\"}";
            }

            if (!string.Equals(messageType, "OpenOrCreate", StringComparison.OrdinalIgnoreCase))
            {
                return "{\"type\":\"Error\",\"message\":\"unknown type\"}";
            }

            type = VLabelerRequestType.OpenOrCreate;

            var projectFile = GetString(root, "projectFile") ?? string.Empty;
            string? parentFolder = null;
            string? entryName = null;
            string? encoding = null;

            if (root.TryGetProperty("gotoEntryByName", out var gotoEntry) &&
                gotoEntry.ValueKind == JsonValueKind.Object)
            {
                parentFolder = GetString(gotoEntry, "parentFolderName");
                entryName = GetString(gotoEntry, "entryName");
            }

            if (root.TryGetProperty("newProjectArgs", out var args) &&
                args.ValueKind == JsonValueKind.Object)
            {
                encoding = GetString(args, "encoding");
            }

            openRequest = new VLabelerOpenRequest(projectFile, parentFolder, entryName, encoding);
            return "{\"type\":\"Ok\"}";
        }
    }

    private static string? GetString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property))
        {
            return null;
        }

        return property.ValueKind switch
        {
            JsonValueKind.String => property.GetString(),
            JsonValueKind.Number => property.GetRawText(),
            _ => null,
        };
    }
}
