using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Streams;

namespace LumiBar;

internal static class AlbumArtwork
{
    private static readonly ConditionalWeakTable<byte[],Dictionary<int,Task<BitmapImage>>> Images=new();

    internal static async Task<BitmapImage?> Load(byte[] bytes,int width)
    {
        var sizes=Images.GetOrCreateValue(bytes);
        if(!sizes.TryGetValue(width,out var load))sizes[width]=load=Decode(bytes,width);
        try{return await load;}
        catch(Exception ex)
        {
            if(sizes.TryGetValue(width,out var cached)&&ReferenceEquals(load,cached))sizes.Remove(width);
            App.Log("album artwork",ex);
            return null;
        }
    }

    private static async Task<BitmapImage> Decode(byte[] bytes,int width)
    {
        using var stream=new InMemoryRandomAccessStream();
        using(var writer=new DataWriter(stream))
        {
            writer.WriteBytes(bytes);
            await writer.StoreAsync();
            writer.DetachStream();
        }
        stream.Seek(0);
        var bitmap=new BitmapImage{DecodePixelWidth=width};
        await bitmap.SetSourceAsync(stream);
        return bitmap;
    }
}
