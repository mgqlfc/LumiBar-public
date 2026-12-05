using System.Runtime.CompilerServices;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Streams;
using Windows.Graphics.Imaging;

namespace LumiBar;

internal static class AlbumArtwork
{
    private static readonly ConditionalWeakTable<byte[],Dictionary<int,Task<BitmapImage>>> Images=new();
    private static readonly ConditionalWeakTable<byte[],Dictionary<int,Task<BitmapImage>>> SoftImages=new();

    internal static async Task<BitmapImage?> LoadSoftened(byte[] bytes,int width)
    {
        var sizes=SoftImages.GetOrCreateValue(bytes);
        if(!sizes.TryGetValue(width,out var load))sizes[width]=load=DecodeSoftened(bytes,width);
        try{return await load;}
        catch(Exception ex)
        {
            if(sizes.TryGetValue(width,out var cached)&&ReferenceEquals(load,cached))sizes.Remove(width);
            App.Log("soft album artwork",ex);
            return null;
        }
    }

    private static async Task<BitmapImage> DecodeSoftened(byte[] bytes,int width)
    {
        using var input=new InMemoryRandomAccessStream();
        using(var writer=new DataWriter(input))
        {
            writer.WriteBytes(bytes);await writer.StoreAsync();writer.DetachStream();
        }
        input.Seek(0);
        var decoder=await BitmapDecoder.CreateAsync(input);
        var scale=Math.Min(1,width/(double)Math.Max(decoder.PixelWidth,decoder.PixelHeight));
        var w=Math.Max(1,(int)Math.Round(decoder.PixelWidth*scale));
        var h=Math.Max(1,(int)Math.Round(decoder.PixelHeight*scale));
        var data=await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Premultiplied,
            new BitmapTransform{ScaledWidth=(uint)w,ScaledHeight=(uint)h,InterpolationMode=BitmapInterpolationMode.Fant},
            ExifOrientationMode.IgnoreExifOrientation,ColorManagementMode.DoNotColorManage);
        var pixels=data.DetachPixelData();
        var blurred=await Task.Run(()=>
        {
            int[] weights=[1,4,6,4,1];
            var horizontal=new byte[pixels.Length];
            var output=new byte[pixels.Length];
            for(var y=0;y<h;y++)
                for(var x=0;x<w;x++)
                    for(var channel=0;channel<4;channel++)
                    {
                        var value=0;
                        for(var offset=-2;offset<=2;offset++)
                            value+=pixels[(y*w+Math.Clamp(x+offset,0,w-1))*4+channel]*weights[offset+2];
                        horizontal[(y*w+x)*4+channel]=(byte)((value+8)/16);
                    }
            for(var y=0;y<h;y++)
                for(var x=0;x<w;x++)
                    for(var channel=0;channel<4;channel++)
                    {
                        var value=0;
                        for(var offset=-2;offset<=2;offset++)
                            value+=horizontal[(Math.Clamp(y+offset,0,h-1)*w+x)*4+channel]*weights[offset+2];
                        output[(y*w+x)*4+channel]=(byte)((value+8)/16);
                    }
            return output;
        });
        using var stream=new InMemoryRandomAccessStream();
        var encoder=await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId,stream);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Premultiplied,(uint)w,(uint)h,96,96,blurred);
        await encoder.FlushAsync();stream.Seek(0);
        var bitmap=new BitmapImage();
        await bitmap.SetSourceAsync(stream);
        return bitmap;
    }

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
