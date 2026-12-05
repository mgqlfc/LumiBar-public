namespace LumiBar;

internal static class BoundedWeatherResponse
{
    internal const int MaximumBytes=2_000_000;

    internal static async Task<byte[]> Read(Stream stream,CancellationToken cancellationToken)
    {
        using var output=new MemoryStream();
        var buffer=new byte[8192];
        while(true)
        {
            var remaining=MaximumBytes-(int)output.Length;
            var count=await stream.ReadAsync(buffer.AsMemory(0,Math.Min(buffer.Length,remaining+1)),cancellationToken);
            if(count==0)return output.ToArray();
            if(count>remaining)throw new InvalidDataException("云端天气响应过大。");
            output.Write(buffer,0,count);
        }
    }
}
