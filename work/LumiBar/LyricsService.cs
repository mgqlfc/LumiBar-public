using System.Net.Http;
using System.Text.Json;

namespace LumiBar;

internal sealed class LyricsService
{
    private readonly object _attemptGate=new();
    private readonly Dictionary<(string Key,bool Words,long Epoch),DateTimeOffset> _onlineAttempts=new();

    private bool RecentlyAttempted((string Key,bool Words,long Epoch) attempt)
    {
        lock(_attemptGate)return _onlineAttempts.TryGetValue(attempt,out var until)&&DateTimeOffset.UtcNow<until;
    }
    private void MarkAttempted((string Key,bool Words,long Epoch) attempt,bool transient=false)
    {
        lock(_attemptGate)
        {
            if(_onlineAttempts.Count>=128)_onlineAttempts.Remove(_onlineAttempts.MinBy(pair=>pair.Value).Key);
            _onlineAttempts[attempt]=DateTimeOffset.UtcNow+(transient?TimeSpan.FromSeconds(30):TimeSpan.FromHours(3));
        }
    }

    internal LyricLibraryStore Library {get;}=new(Path.Combine(Preferences.DataPath,"lyric-library"));
    internal LibraryArtworkCache Artwork {get;}=new();
    private byte[]? _rememberedCover;
    private string? _rememberedCoverKey;
    private bool _savingCover;

    internal async Task RememberArtwork(Track track)
    {
        if(_savingCover||!track.TimelineVerified||track.Duration<=0||track.Cover is not {Length:>0} bytes||
            track.Kind==PlaybackKind.Video||MediaRules.BrowserLyricsBlocked(track.Source,track.Kind,
                App.Instance.Prefs.StrictBrowserLyrics,track.BrowserSite))return;
        var entry=new LyricLibraryEntry(track.Key,track.Title,track.Artist,track.Album,track.Source,track.Duration,DateTimeOffset.UtcNow);
        var key=LibraryArtworkCache.Key(entry);
        if(_rememberedCoverKey==key&&ReferenceEquals(_rememberedCover,bytes))return;
        _savingCover=true;
        try
        {
            await Task.Run(()=>Artwork.RememberAsync(entry,bytes));
            _rememberedCoverKey=key;_rememberedCover=bytes;
        }
        catch(Exception ex){App.Log("lyric artwork cache",ex);}
        finally{_savingCover=false;}
    }
    private static string CacheFile(string key,bool imported=false,string extension=".lrc")=>
        LyricLibraryStore.CacheFile(Preferences.DataPath,key,imported,extension);

    internal LyricLibraryEntry[] StalePlaceholderSnapshot(IReadOnlySet<string> protectedKeys,string? activeKey)=>
        new LyricLibraryCleanup(Library,Preferences.DataPath).GetSnapshot(protectedKeys,activeKey);

    internal LyricLibraryCleanupResult ClearStalePlaceholders(IReadOnlyList<LyricLibraryEntry> snapshot,
        IReadOnlySet<string> protectedKeys,Func<string?> activeKey,CancellationToken cancellationToken=default)=>
        new LyricLibraryCleanup(Library,Preferences.DataPath).Apply(snapshot,protectedKeys,activeKey,cancellationToken,
            error=>App.Log("lyric library duplicate cleanup",error));

    internal LyricLibraryEntry Observe(Track track)=>Library.Observe(track.Key,track.Title,track.Artist,track.Album,track.Source,track.Duration,
        confirmedBrowserMusic:MediaRules.IsBrowser(track.Source)&&!MediaRules.BrowserLyricsBlocked(track.Source,track.Kind,false,track.BrowserSite),
        timelineVerified:track.TimelineVerified&&double.IsFinite(track.Duration)&&track.Duration>0);

    internal Task<(LyricCandidate[] Items,bool PartialFailure)> SearchCandidates(LyricLibraryEntry track,string keywords,bool online,CancellationToken ct,bool exactRecording=false)=>
        SearchCandidates(track,new LyricSearchTerms(null,null,keywords),online,ct,exactRecording);

    internal async Task<(LyricCandidate[] Items,bool PartialFailure)> SearchCandidates(
        LyricLibraryEntry track,LyricSearchTerms terms,bool online,CancellationToken ct,bool exactRecording=false)
    {
        var local=await Task.Run(()=>Candidates(track,terms),ct);
        if(!online)return(local,false);
        try
        {
            var reference=terms.Reference(track);
            var search=SearchCatalog();
            var exact=exactRecording?SearchExact(reference,ct):Task.FromResult<(LyricCandidate? Candidate,bool Failed)>((null,false));
            await Task.WhenAll(search,exact);
            var remote=await search;
            var (recording,exactFailed)=await exact;
            var candidates=(recording==null?remote.Items:remote.Items.Prepend(recording))
                .DistinctBy(item=>(item.Source,item.CatalogId)).ToArray();
            var withTranslation=candidates.Select(item=>item with{Lines=LyricTranslation.Fill(reference,item,candidates)});
            var ordered=local.Concat(withTranslation)
                .DistinctBy(item=>(item.Source,item.CatalogId,item.Title,item.Artist,item.Album,item.Duration,item.Lines.FirstOrDefault()?.Text))
                .OrderByDescending(item=>LyricMatchScore.RankValue(reference,item)).Take(30).ToArray();
            return(ordered,remote.PartialFailure||exactFailed);

            async Task<(LyricCandidate[] Items,bool PartialFailure)> SearchCatalog()
            {
                try{return await OnlineLyricCatalog.Search(track,terms,ct);}
                catch(HttpRequestException) when(exactRecording){return([],true);}
            }
        }
        catch(HttpRequestException) when(local.Length>0){return(local,true);}
    }

    private static async Task<(LyricCandidate? Candidate,bool Failed)> SearchExact(LyricLibraryEntry track,CancellationToken token)
    {
        using var budget=CancellationTokenSource.CreateLinkedTokenSource(token);
        budget.CancelAfter(TimeSpan.FromSeconds(9));
        try{return((await OnlineLyricCatalog.FindLrclib(track,budget.Token)).Candidate,false);}
        catch(Exception ex) when(!token.IsCancellationRequested&&ex is (HttpRequestException or JsonException or InvalidDataException or OperationCanceledException))
        {return(null,true);}
    }

    internal async Task<LyricLibraryEntry?> UpgradeOnlineLyrics(string key,bool allowWordTiming,CancellationToken ct,bool preserveTiming=false)
    {
        var entry=Library.Find(key);
        if(entry==null||!LyricTranslation.Eligible(entry))return null;
        var source=OnlineLyricCatalog.SourceName(entry.Source!)??entry.Source!;
        var review=!preserveTiming&&LyricMatchScore.NeedsAutomaticReview(entry);
        var wantsWords=allowWordTiming&&!preserveTiming&&
            (!LyricMatchScore.HasWordCoverage(entry.Lines!)||LyricTranslation.HasWordTimingGaps(entry));
        var wantsTranslation=entry.Lines!.Any(line=>double.IsFinite(line.Seconds)&&!TimedLyrics.IsCredit(line.Text)&&
            string.IsNullOrWhiteSpace(line.Translation));
        if(!review&&!wantsWords&&!wantsTranslation)return null;
        var attempt=(key,wantsWords,entry.MatchEpoch);
        if(RecentlyAttempted(attempt))return null;

        try
        {
            var (catalog,partialFailure)=await OnlineLyricCatalog.Search(entry,default(LyricSearchTerms),ct,includeLrclib:review);
            ct.ThrowIfCancellationRequested();
            var original=new LyricCandidate(entry.Title,entry.Artist,entry.Album,entry.Duration,source,entry.Lines!);
            var enriched=catalog.Select(item=>item with{Lines=LyricTranslation.Fill(entry,item,catalog.Append(original))}).ToArray();
            var better=!preserveTiming?LyricMatchScore.PickCachedUpgrade(entry,enriched,allowWordTiming,review):null;
            if(better!=null)better=ApplyWordPreference(better,allowWordTiming);
            var lines=better?.Lines??LyricTranslation.Fill(entry,original,catalog,preserveLineBoundaries:true);
            if(wantsWords||better!=null&&allowWordTiming)
                lines=LyricTranslation.FillWordTiming(entry,(better??original) with{Lines=lines},catalog.Append(original));
            var changed=!ReferenceEquals(lines,entry.Lines)&&!lines.SequenceEqual(entry.Lines!);
            var reviewed=review&&(!partialFailure||better!=null);
            MarkAttempted(attempt,partialFailure);
            if(!changed&&!reviewed)return null;

            ct.ThrowIfCancellationRequested();
            var committed=Library.Replace(entry,entry with
            {
                Lines=lines,
                Source=better==null?entry.Source:LyricStatus(better with{Lines=lines}),
                AutomaticMatchingRestored=better==null&&entry.AutomaticMatchingRestored,
                AutomaticMatchRevision=reviewed?LyricMatchScore.AutomaticMatchRevision:entry.AutomaticMatchRevision
            });
            return changed?committed:null;
        }
        catch(Exception ex) when(!ct.IsCancellationRequested&&ex is
            (HttpRequestException or InvalidOperationException or OperationCanceledException or JsonException or InvalidDataException or IOException or UnauthorizedAccessException))
        {
            MarkAttempted(attempt,transient:true);
            App.Trace("lyrics","optional lyric enrichment unavailable");
            return null;
        }
    }

    internal static LyricCandidate ApplyWordPreference(LyricCandidate item,bool allowWordTiming)=>
        allowWordTiming||!item.Lines.Any(line=>line.Words!=null||line.VocalEnd!=null)?item:
            item with{Lines=item.Lines.Select(line=>line with{Words=null,VocalEnd=null}).ToArray()};

    internal static string LyricStatus(LyricCandidate item)=>
        (item.Lines.Any(LyricMatchScore.HasWordTiming)?"逐字歌词":item.Lines.Any(line=>double.IsFinite(line.Seconds))?"同步歌词":"文本歌词")+" · "+item.Source;

    public async Task<(List<LyricLine> lines,string status)> Get(Track track,CancellationToken ct,bool allowOnline=true,bool browserBlocked=false,bool allowWordTiming=true)
    {
        browserBlocked|=MediaRules.BrowserLyricsBlocked(track.Source,track.Kind,false,track.BrowserSite);
        var video=track.Kind==PlaybackKind.Video||track.BrowserSite==BrowserMediaSite.Video;
        LyricLibraryEntry? entry=null;
        try
        {
            entry=Library.Find(track.Key);
            if(!video&&!string.IsNullOrWhiteSpace(track.Artist)&&
                MediaRules.CanObserveLyrics(track.Duration,track.Kind,browserBlocked,track.TimelineVerified)&&
                (entry==null||entry is {HasLyrics:false,Deleted:false,TimelineVerified:false,ExplicitlyManaged:false,MatchEpoch:0}||
                    MediaRules.IsBrowser(track.Source)&&!entry.ConfirmedBrowserMusic))
                entry=Observe(track);
        }
        catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException){App.Log("lyrics library",ex);}
        if(video||browserBlocked)
        {
            if(entry is {ExplicitlyManaged:true,Deleted:false,HasLyrics:true,Instrumental:false})
                return(entry.Lines!.ToList(),entry.Source??"本地歌词");
            return([],video?"当前是视频，提供播放控制":track.BrowserSite==BrowserMediaSite.Checking?
                "正在确认发声标签页的音乐网站…":"暂时无法确认音乐网站，切回播放音乐的标签页后会重试");
        }
        if(entry is {Deleted:true})return([],"暂无歌词，可导入 LRC 或 TTML");
        if(entry is {Instrumental:true})return([],"纯音乐，静静听一会儿");
        if(entry is {HasLyrics:true})return(entry.Lines!.ToList(),entry.Source??"本地歌词");
        if(entry?.ExplicitlyManaged==true)return([],"已锁定歌词，可手动选择来源");
        var legacyCutoff=entry is {MatchEpoch:>0}?entry.Updated.UtcDateTime:DateTime.MinValue;
        var result=await Resolve(track,ct,allowOnline,allowWordTiming,legacyCutoff);
        ct.ThrowIfCancellationRequested();
        var response=(result.lines,result.status);
        if(result.matched)
        {
            MarkAttempted((track.Key,false,entry?.MatchEpoch??0));
            if(allowWordTiming)MarkAttempted((track.Key,true,entry?.MatchEpoch??0));
        }
        // A recovered clock can drive the current view and a verified online
        // match. It alone does not establish a durable recording identity.
        if(entry==null||result.lines.Count==0||!track.TimelineVerified)return response;
        try
        {
            var latest=LyricMatchCommit.Save(Library,entry,result.lines.ToArray(),result.status,result.matched,ct);
            if(latest is {Deleted:true})return([],"暂无歌词，可导入 LRC 或 TTML");
            if(latest is {Instrumental:true})return([],"纯音乐，静静听一会儿");
            if(latest is {HasLyrics:true})return(latest.Lines!.ToList(),latest.Source??"本地歌词");
            if(latest?.ExplicitlyManaged==true)return([],"已锁定歌词，可手动选择来源");
            if(latest!=null&&latest.MatchEpoch!=entry.MatchEpoch)return([],"歌词已清空，可重新匹配或手动导入");
        }
        catch(Exception ex) when(ex is IOException or InvalidDataException or UnauthorizedAccessException or LyricLibraryConflictException){App.Log("lyrics library",ex);}
        return response;
    }

    private async Task<(List<LyricLine> lines,string status,bool matched)> Resolve(Track track,CancellationToken ct,
        bool allowOnline,bool allowWordTiming,DateTime legacyCutoff)
    {
        var file=CacheFile(track.Key);
        var imported=CacheFile(track.Key,true);
        var ttml=CacheFile(track.Key,true,".ttml");
        var imports=new List<(string Path,bool Ttml,string Source)>
        {
            (ttml,true,"本地 TTML 歌词"),(imported,false,"本地 LRC 歌词")
        };
        DateTime Stamp(string path)
        {
            try{return File.GetLastWriteTimeUtc(path);}
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){return DateTime.MinValue;}
        }
        foreach(var entry in imports.OrderByDescending(item=>Stamp(item.Path)).Append((Path:file,Ttml:false,Source:"LRCLIB 歌词 · 缓存")))
        {
            try
            {
                if(!File.Exists(entry.Path)||Stamp(entry.Path)<legacyCutoff||new FileInfo(entry.Path).Length>1024*1024)continue;
                var parsed=LyricDocument.Parse(await File.ReadAllTextAsync(entry.Path,ct),entry.Ttml);
                if(parsed.Count>0)return(parsed,entry.Source,false);
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Xml.XmlException)
            {App.Log("local lyrics",ex);}
        }
        var metadata=new LyricLibraryEntry(track.Key,track.Title,track.Artist,track.Album,track.Source,track.Duration,DateTimeOffset.UtcNow);
        if(track.Duration<=0||!double.IsFinite(track.Duration))
        {
            // Display exact recording text as a preview until the player has a reliable
            // timeline. This path is read-only and never creates a guessed recording.
            if(legacyCutoff!=DateTime.MinValue||string.IsNullOrWhiteSpace(track.Title)||
                string.IsNullOrWhiteSpace(track.Artist)||string.IsNullOrWhiteSpace(track.Album))
                return([],allowOnline?AwaitingDuration:"自动匹配已关闭，可手动导入 LRC / TTML",false);
            var exact=await Task.Run(()=>LyricLibraryStore.PreviewRecordings(metadata,Library.List(includeDeleted:true)),ct);
            ct.ThrowIfCancellationRequested();
            if(exact is [{Deleted:false,Instrumental:false,HasLyrics:true} cached]&&ReferenceEquals(Library.Find(cached.Key),cached))
                return(LyricMatchScore.WithoutTiming(cached.Lines!),"文本预览 · "+(cached.Source??"本地歌词"),false);
            if(exact is [{Instrumental:true,Deleted:false}])return([],"纯音乐，静静听一会儿",false);
            if(exact is [{Deleted:true}])return([],"暂无歌词，可导入 LRC 或 TTML",false);
            if(exact.Length!=0||!allowOnline)
                return([],allowOnline?AwaitingDuration:"自动匹配已关闭，可手动导入 LRC / TTML",false);
            try
            {
                var (candidates,_)=await OnlineLyricCatalog.Search(metadata,default(LyricSearchTerms),ct);
                if(LyricMatchScore.PickTextPreview(metadata,candidates) is {} preview)
                    return(LyricMatchScore.WithoutTiming(preview.Lines),"文本预览 · "+preview.Source,false);
            }
            catch(Exception ex) when(!ct.IsCancellationRequested&&ex is
                (HttpRequestException or OperationCanceledException or JsonException or InvalidDataException))
            {App.Trace("lyrics","text preview source unavailable");}
            return([],AwaitingDuration,false);
        }
        if(!allowOnline)return([],"自动匹配已关闭，可手动导入 LRC / TTML",false);
        var (winner,status)=await MatchOnline(metadata,allowWordTiming,ct);
        return(winner?.Lines.ToList()??[],status,winner!=null);
    }

    internal const string AwaitingDuration="暂未确认歌曲时长，恢复后会自动匹配歌词";
    internal const string SourcesTemporarilyUnavailable="部分歌词来源暂未响应，可重试或导入 LRC / TTML";

    internal static async Task<(LyricCandidate? Winner,string Status)> MatchOnline(
        LyricLibraryEntry metadata,bool allowWordTiming,CancellationToken ct,bool keepExisting=false)
    {
        async Task<(LyricCandidate? Candidate,bool Instrumental,bool Mismatch)> Exact()
        {
            try{return await OnlineLyricCatalog.FindLrclib(metadata,ct);}
            catch(Exception ex) when(!ct.IsCancellationRequested&&ex is
                (HttpRequestException or OperationCanceledException or JsonException or InvalidDataException))
            {return default;}
        }
        async Task<(LyricCandidate[] Items,bool PartialFailure)> Search()
        {
            try{return await OnlineLyricCatalog.Search(metadata,default(LyricSearchTerms),ct);}
            catch(Exception ex) when(!ct.IsCancellationRequested&&ex is
                (HttpRequestException or OperationCanceledException or JsonException or InvalidDataException))
            {return ([],true);}
        }

        var exactTask=Exact();
        var searchTask=Search();
        await Task.WhenAll(exactTask,searchTask);
        ct.ThrowIfCancellationRequested();
        var exact=exactTask.Result;
        var (catalog,partial)=searchTask.Result;
        var pool=exact.Candidate is {} primary?catalog.Prepend(primary):catalog.AsEnumerable();
        var distinct=pool.DistinctBy(item=>(item.Source,item.CatalogId,item.Title,item.Artist,item.Album,item.Duration,
            item.Lines.FirstOrDefault()?.Text)).ToArray();
        var cached=keepExisting&&metadata.Lines is {Length:>0} previous
            ?new LyricCandidate(metadata.Title,metadata.Artist,metadata.Album,metadata.Duration,
                OnlineLyricCatalog.SourceName(metadata.Source??"")??"LRCLIB",previous)
            :null;
        var donors=cached==null?distinct:distinct.Append(cached).ToArray();
        var enriched=distinct.Select(item=>item with{Lines=LyricTranslation.Fill(metadata,item,donors)});
        if(exact.Instrumental)enriched=enriched.Where(item=>LyricMatchScore.Compare(metadata,item).Percent>=95);
        var winner=keepExisting&&metadata.HasLyrics
            ?LyricMatchScore.PickCachedUpgrade(metadata,enriched.ToArray(),allowWordTiming,review:true)
            :LyricMatchScore.PickAutomatic(metadata,enriched,allowWordTiming);
        if(winner!=null)
        {
            winner=ApplyWordPreference(winner,allowWordTiming);
            if(allowWordTiming&&winner.Lines.Any(LyricMatchScore.HasWordTiming))
                winner=winner with{Lines=LyricTranslation.FillWordTiming(metadata,winner,donors)};
            return(winner,LyricStatus(winner));
        }
        var status=keepExisting&&metadata.HasLyrics&&distinct.Any(item=>LyricMatchScore.Compare(metadata,item).Automatic)
            ?"没有找到综合评分更高的歌词，继续使用当前版本":
            exact.Instrumental?"纯音乐，静静听一会儿":
            partial?SourcesTemporarilyUnavailable:
            exact.Mismatch?"歌词版本不匹配，可导入正确的 LRC / TTML":
            "暂时没有匹配的歌词，可导入 LRC / TTML";
        return(null,status);
    }
    internal Task<LyricLibraryEntry> Import(Track track,string text,bool ttml)=>Task.Run(()=>
    {
        List<LyricLine> lines;
        try{lines=LyricDocument.Parse(text,ttml);}
        catch(Exception ex) when(ex is InvalidDataException or System.Xml.XmlException){throw new InvalidOperationException(ex.Message,ex);}
        var source=ttml?"本地 TTML 歌词":"本地 LRC 歌词";
        var entry=Observe(track);
        LyricLibraryEntry Store(LyricLibraryEntry current)=>
            Library.Replace(current,current with{Lines=lines.ToArray(),Source=source,Locked=true,Instrumental=false,
                Deleted=false,ManualSource=true,AutomaticMatchingRestored=false});
        try{return Store(entry);}
        catch(InvalidOperationException)
        {
            var latest=Library.Find(track.Key);
            if(latest==null||latest.Locked&&!ReferenceEquals(latest,entry))throw;
            return Store(latest);
        }
    });

    internal LyricCandidate[] Candidates(LyricLibraryEntry track,LyricSearchTerms search)
    {
        var candidates=new List<LyricCandidate>();
        foreach(var (path,ttml,source) in new[]
        {
            (CacheFile(track.Key,true,".ttml"),true,"本地 TTML 歌词"),
            (CacheFile(track.Key,true),false,"本地 LRC 歌词"),
            (CacheFile(track.Key),false,"LRCLIB 歌词 · 缓存")
        })
        {
            try
            {
                if(!File.Exists(path)||track.MatchEpoch>0&&File.GetLastWriteTimeUtc(path)<track.Updated.UtcDateTime||
                    new FileInfo(path).Length>1024*1024)continue;
                var lines=LyricDocument.Parse(File.ReadAllText(path),ttml);
                candidates.Add(new(track.Title,track.Artist,track.Album,track.Duration,source,lines.ToArray()));
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Xml.XmlException){App.Log("lyrics candidate",ex);}
        }
        var reference=search.Reference(track);
        var terms=search.Query.Split((char[]?)null,StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
        foreach(var entry in Library.List())
        {
            if(entry.Key==track.Key||!entry.HasLyrics||entry.Instrumental)continue;
            if(terms.Length>0&&!terms.All(word=>($"{entry.Title} {entry.Artist} {entry.Album}").Contains(word,StringComparison.CurrentCultureIgnoreCase)))continue;
            var candidate=new LyricCandidate(entry.Title,entry.Artist,entry.Album,entry.Duration,entry.Source??"本地歌词",entry.Lines!);
            if(terms.Length==0&&LyricMatchScore.Compare(reference,candidate).Percent<65)continue;
            candidates.Add(candidate);
        }
        return candidates.OrderByDescending(candidate=>LyricMatchScore.RankValue(reference,candidate)).Take(30).ToArray();
    }

    internal LyricLibraryEntry Clear(LyricLibraryEntry entry,bool forRescan=false)
    {
        void RemoveCaches()=>LyricLibraryStore.RemoveCaches(ex=>App.Log("lyric cache cleanup",ex),
            CacheFile(entry.Key,true,".ttml"),CacheFile(entry.Key,true),CacheFile(entry.Key));

        return forRescan?Library.ClearForRescan(entry,RemoveCaches):Library.Delete(entry,RemoveCaches);
    }
}
