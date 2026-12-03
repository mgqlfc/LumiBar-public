using System.Text.Json;

namespace LumiBar;

internal static class StartupPipeReply
{
    internal const int MaxChars=16384;

    internal static bool Accepted(string? line)
    {
        if(line==null||line.Length>MaxChars)throw new InvalidDataException("启动控制响应不完整。");
        using var response=JsonDocument.Parse(line);
        var payload=response.RootElement;
        if(payload.ValueKind!=JsonValueKind.Object||
            !payload.TryGetProperty("id",out var id)||id.ValueKind!=JsonValueKind.String||id.GetString()!="startup"||
            !payload.TryGetProperty("ok",out var ok)||ok.ValueKind!=JsonValueKind.True)
            throw new InvalidDataException("启动控制响应无效。");
        if(!payload.TryGetProperty("data",out var result)||result.ValueKind!=JsonValueKind.Object||
            !result.TryGetProperty("accepted",out var accepted))return true;
        return accepted.ValueKind switch
        {
            JsonValueKind.True=>true,
            JsonValueKind.False=>false,
            _=>throw new InvalidDataException("启动控制响应无效。")
        };
    }
}
