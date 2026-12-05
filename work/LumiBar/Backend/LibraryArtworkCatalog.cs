using System.Net.Http;
using System.Text.Json;

namespace LumiBar;

internal static partial class OnlineLyricCatalog
{
    internal static bool ArtworkMatches(LyricLibraryEntry track,string title,string artist,string album,double? duration,
        bool requireDuration=false)=>
        LyricMatchScore.Same(track.Title,title)&&LyricMatchScore.Same(track.Artist,artist)&&
        (string.IsNullOrWhiteSpace(track.Album)||LyricMatchScore.Same(track.Album,album))&&
        (!requireDuration&&!string.IsNullOrWhiteSpace(track.Album)||
            double.IsFinite(track.Duration)&&track.Duration>0&&duration is >0&&double.IsFinite(duration.Value)&&Math.Abs(track.Duration-duration.Value)<=2);

    internal static bool TrustedArtworkUri(Uri uri)=>uri.IsAbsoluteUri&&uri.Scheme==Uri.UriSchemeHttps&&uri.IsDefaultPort&&
        uri.UserInfo.Length==0&&uri.Fragment.Length==0&&
        (uri.IdnHost.Equals("y.gtimg.cn",StringComparison.OrdinalIgnoreCase)||
         uri.IdnHost.EndsWith(".music.126.net",StringComparison.OrdinalIgnoreCase));

    private static Uri? ArtworkUri(string value)
    {
        if(!Uri.TryCreate(value,UriKind.Absolute,out var uri))return null;
        // Older NetEase catalog replies still advertise the CDN using HTTP.
        // Upgrade only those same allowlisted hosts; never fetch plain HTTP.
        if(uri.Scheme==Uri.UriSchemeHttp&&uri.IsDefaultPort)
            uri=new UriBuilder(uri){Scheme=Uri.UriSchemeHttps,Port=-1}.Uri;
        return TrustedArtworkUri(uri)?uri:null;
    }

    internal static Task<byte[]?> FindArtwork(LyricLibraryEntry track,CancellationToken token)=>
        FindArtwork(track,token,false);

    internal static async Task<byte[]?> FindArtwork(LyricLibraryEntry track,CancellationToken token,bool requireDuration)
    {
        foreach(var provider in new Func<CancellationToken,Task<Uri?>>[]{ct=>NeteaseArtwork(track,ct,requireDuration),ct=>QqArtwork(track,ct,requireDuration)})
        {
            token.ThrowIfCancellationRequested();
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            var ct=timeout.Token;
            try
            {
                if(await provider(ct) is not {} uri)continue;
                using var request=new HttpRequestMessage(HttpMethod.Get,uri);
                using var response=await Client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,ct);
                // Client disables redirects. A redirect or non-image response
                // cannot turn a public album-cover request into another fetch.
                response.EnsureSuccessStatusCode();
                if(response.Content.Headers.ContentLength is >LibraryArtworkCache.MaxBytes)continue;
                var media=response.Content.Headers.ContentType?.MediaType;
                if(media!=null&&!media.StartsWith("image/",StringComparison.OrdinalIgnoreCase)&&media!="application/octet-stream")continue;
                await using var stream=await response.Content.ReadAsStreamAsync(ct);
                var bytes=await LibraryArtworkCache.ReadBounded(stream,ct);
                if(LibraryArtworkCache.IsValidImage(bytes))return bytes;
            }
            catch(Exception ex) when(!token.IsCancellationRequested&&ex is
                (HttpRequestException or IOException or InvalidDataException or JsonException or OperationCanceledException)){}
        }
        return null;
    }

    private static async Task<Uri?> NeteaseArtwork(LyricLibraryEntry track,CancellationToken token,bool requireDuration)
    {
        const string host="https://music.163.com";
        using var search=await Read(host+"/api/search/get/web?s="+Encode(track.Title+" "+track.Artist)+"&type=1&limit=12",token,host+"/");
        if(search==null)return null;
        foreach(var song in Array(Property(search.RootElement,"result"),"songs").Take(12))
        {
            var album=Property(song,"album");
            if(!ArtworkMatches(track,Text(song,"name"),Names(song,"artists"),Text(album,"name"),Seconds(song,"duration",.001),requireDuration))continue;
            if(ArtworkUri(Text(album,"picUrl")) is {} url)return SizedNeteaseArtwork(url);
            if(PositiveId(album,"id") is not {} id)continue;
            using var detail=await Read(host+"/api/album/"+id,token,host+"/");
            if(detail!=null&&ArtworkUri(Text(Property(detail.RootElement,"album"),"picUrl")) is {} cover)return SizedNeteaseArtwork(cover);
        }
        return null;
    }

    private static Uri SizedNeteaseArtwork(Uri uri)
    {
        var builder=new UriBuilder(uri);
        builder.Query=string.IsNullOrWhiteSpace(builder.Query)?"param=256y256":builder.Query.TrimStart('?')+"&param=256y256";
        return builder.Uri;
    }

    private static async Task<Uri?> QqArtwork(LyricLibraryEntry track,CancellationToken token,bool requireDuration)
    {
        using var search=await Read("https://c.y.qq.com/soso/fcgi-bin/client_search_cp?format=json&w="+
            Encode(track.Title+" "+track.Artist)+"&n=12&p=1&new_json=1",token,"https://y.qq.com/",true);
        if(search==null)return null;
        foreach(var song in Array(Property(Property(search.RootElement,"data"),"song"),"list").Take(12))
        {
            var album=Property(song,"album");
            if(!ArtworkMatches(track,FirstText(song,"name","title"),Names(song,"singer"),Text(album,"name"),Seconds(song,"interval"),requireDuration))continue;
            var mid=Text(album,"mid");
            if(mid.Length is >0 and <=64&&mid.All(char.IsAsciiLetterOrDigit))
                return new Uri("https://y.gtimg.cn/music/photo_new/T002R300x300M000"+mid+".jpg");
        }
        return null;
    }
}
