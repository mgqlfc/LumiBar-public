using System.Net.Http;
using System.Text.Json;

namespace LumiBar;

internal static class WeatherProxyHealth
{
    internal const int MaxBytes=16*1024;

    internal static async Task<bool> IsConfigured(HttpResponseMessage response,CancellationToken ct)
    {
        response.EnsureSuccessStatusCode();
        if(response.Content.Headers.ContentLength>MaxBytes)throw new InvalidDataException("天气服务状态响应过大。");
        using var stream=await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        var buffer=new byte[MaxBytes+1];
        var count=await stream.ReadAtLeastAsync(buffer,buffer.Length,false,ct).ConfigureAwait(false);
        if(count>MaxBytes)throw new InvalidDataException("天气服务状态响应过大。");
        using var doc=JsonDocument.Parse(buffer.AsMemory(0,count));
        return PublicWeatherPayload.Property(doc.RootElement,"configured").ValueKind==JsonValueKind.True;
    }
}
