using System.Text.Json;

namespace LumiBar;

internal sealed partial class FrontendApi
{
    private object ListLibrary(JsonElement args,CancellationToken ct)
    {
        if(args.ValueKind is not (JsonValueKind.Object or JsonValueKind.Undefined))
            throw new FrontendApiException("invalid_params","曲库查询参数必须为对象。");
        var offset=PageValue(args,"offset",0,0,100000);
        var limit=PageValue(args,"limit",50,1,100);
        var query=args.ValueKind==JsonValueKind.Object?OptionalText(args,"query"):"";
        ct.ThrowIfCancellationRequested();
        var matches=_app.Lyrics.Library.List().Where(item=>query.Length==0||
            $"{item.Title} {item.Artist} {item.Album}".Contains(query,StringComparison.CurrentCultureIgnoreCase))
            .OrderByDescending(item=>item.Updated).ThenBy(item=>item.Key,StringComparer.Ordinal).ToArray();
        return new{offset,limit,total=matches.Length,items=matches.Skip(offset).Take(limit).Select(item=>FrontendPortContract.Entry(item)).ToArray()};
    }

    private static int PageValue(JsonElement args,string name,int fallback,int minimum,int maximum)
    {
        if(args.ValueKind!=JsonValueKind.Object||!args.TryGetProperty(name,out _))return fallback;
        var value=Number(args,name);
        if(value<minimum||value>maximum||value%1!=0)
            throw new FrontendApiException("invalid_params",$"{name} 应为 {minimum}–{maximum} 的整数。");
        return (int)value;
    }

    private LyricLibraryEntry GetEntry(JsonElement args)
    {
        var key=Text(args,"trackKey");
        return _app.Lyrics.Library.Find(key) is {VisibleInLibrary:true} entry?entry:
            throw new FrontendApiException("not_found","曲库里没有这首歌。");
    }

    private async Task<object> SetLibraryFlags(JsonElement args,CancellationToken ct)
    {
        var entry=GetEntry(args);
        if(!args.TryGetProperty("expectedUpdated",out var e)||e.ValueKind!=JsonValueKind.String||!e.TryGetDateTimeOffset(out var revision))
            throw new FrontendApiException("invalid_params","请提供读到的曲库更新时间。");
        if(entry.Updated!=revision)
            throw new FrontendApiException("stale_lyrics","歌词记录已有新改动，请刷新后再试。");
        var hasLocked=args.TryGetProperty("locked",out _);
        var hasInstrumental=args.TryGetProperty("instrumental",out _);
        if(!hasLocked&&!hasInstrumental)
            throw new FrontendApiException("invalid_params","请提供 locked 或 instrumental。");
        var locked=hasLocked?Boolean(args,"locked"):entry.Locked;
        var instrumental=hasInstrumental?Boolean(args,"instrumental"):entry.Instrumental;
        if(locked==entry.Locked&&instrumental==entry.Instrumental)return FrontendPortContract.Entry(entry);
        LyricLibraryEntry updated;
        try{updated=await Task.Run(()=>_app.Lyrics.Library.Replace(entry,entry with{Locked=locked,Instrumental=instrumental}),ct);}
        catch(InvalidOperationException){throw new FrontendApiException("stale_lyrics","歌词记录已有新改动，请刷新后再试。");}
        _app.NotifyLyricLibraryChanged(entry.Key);
        return FrontendPortContract.Entry(updated);
    }

    private static async Task<object> ReadOutputVolume(CancellationToken ct)
    {
        try{return await Task.Run(SystemVolume.Read,ct);}
        catch(Exception ex) when(ex is not OperationCanceledException)
        {throw new FrontendApiException("volume_unavailable","当前输出设备暂时无法读取音量。");}
    }

    private static async Task<object> SetOutputVolume(JsonElement args,CancellationToken ct)
    {
        FrontendPortContract.RequireVolumeUserAction(args);
        var level=Number(args,"level");
        if(level is <0 or >1)throw new FrontendApiException("invalid_params","level 应在 0 到 1 之间。");
        var device=Text(args,"deviceId",512);
        try{await Task.Run(()=>SystemVolume.ApplyUserSelection(new OutputVolume(device,level),level),ct);}
        catch(Exception ex) when(ex is not OperationCanceledException)
        {throw new FrontendApiException("volume_unavailable","无法设置该输出设备的音量，请刷新设备后再试。");}
        return new{accepted=true};
    }
}

public partial class App
{
    internal void RefreshLyricTimingViews()
    {
        MusicCapsule.UpdateLyrics();
        MusicWindow.RefreshLyricsTiming();
        _lyricManager?.PlaybackTimingChanged();
        _frontendApi?.Notify("lyrics");
    }

    internal void NotifyLyricLibraryChanged(string trackKey)
    {
        _lyricManager?.LibraryChanged();
        if(Track?.Key==trackKey)_=LoadLyrics();
        _frontendApi?.Notify("lyrics");
    }
}
