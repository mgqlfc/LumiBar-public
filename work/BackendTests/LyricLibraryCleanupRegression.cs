using System.Text.Json;
using System.Text.Json.Nodes;
using LumiBar;

internal static class LyricLibraryCleanupRegression
{
    internal static void Run(Action<bool,string> check)
    {
        ArchiveAndRestore(check);
        ProtectCacheFiles(check);
        KeepChangedRecords(check);
        ReportPartialFailure(check);
    }

    private static void ArchiveAndRestore(Action<bool,string> check)
    {
        using var fixture=new Fixture();
        var placeholder=fixture.CreateLegacyPair("旧占位");
        var path=fixture.FilePath(placeholder.Key);
        var rawBefore=JsonNode.Parse(File.ReadAllText(path))!.AsObject();
        var selected=fixture.Cleanup.GetSnapshot(fixture.Protected,null);
        check(selected.Length==1&&ReferenceEquals(selected[0],placeholder)&&!rawBefore.ContainsKey("TimelineVerified"),
            "Cleanup previews legacy hashed records with missing optional fields and no verified timeline");
        var result=fixture.Cleanup.Apply(selected,fixture.Protected,()=>null);
        var archive=fixture.Reopen().Find(placeholder.Key);
        check(result==new LyricLibraryCleanupResult(1,0,0)&&archive is {Deleted:true,MatchEpoch:1,HasLyrics:false}&&
            fixture.Reopen().List(includeDeleted:true).Any(entry=>entry.Key==placeholder.Key&&entry.Deleted)&&
            fixture.Reopen().List().All(entry=>entry.Key!=placeholder.Key)&&File.Exists(path)&&archive.Duration==placeholder.Duration,
            "Cleanup archives the same record and keeps its full identity available through deleted history");

        var lateLines=new LyricLine[]{new(1,"旧异步结果")};
        var late=LyricMatchCommit.Save(fixture.Library,placeholder,lateLines,"同步歌词 · 网易云音乐",true,CancellationToken.None);
        var recovered=fixture.Library.Recover(fixture.Library.Find(placeholder.Key)!);
        var lateAfterRecovery=LyricMatchCommit.Save(fixture.Library,placeholder,lateLines,"同步歌词 · 网易云音乐",true,CancellationToken.None);
        check(late is {Deleted:true,HasLyrics:false}&&recovered is {Deleted:false,MatchEpoch:2,HasLyrics:false}&&
            lateAfterRecovery is {Deleted:false,HasLyrics:false}&&
            LyricLibraryDisplay.WithoutStalePlaceholders(fixture.Library.List(),fixture.Protected).Any(entry=>entry.Key==placeholder.Key)&&
            fixture.Cleanup.GetSnapshot(fixture.Protected,null).Length==0,
            "Deleted history can be restored and a late automatic match cannot resurrect or update the previous epoch");
    }

    private static void ProtectCacheFiles(Action<bool,string> check)
    {
        foreach(var (imported,extension) in new[]{(false,".lrc"),(false,".ttml"),(true,".lrc"),(true,".ttml")})
        {
            using var fixture=new Fixture();
            var placeholder=fixture.CreateLegacyPair("缓存占位");
            var existingSnapshot=fixture.Cleanup.GetSnapshot(fixture.Protected,null);
            var lrc=LyricLibraryStore.CacheFile(fixture.Root,placeholder.Key,imported,extension);
            Directory.CreateDirectory(Path.GetDirectoryName(lrc)!);
            File.WriteAllText(lrc,"旧歌词缓存");
            var result=fixture.Cleanup.Apply(existingSnapshot,fixture.Protected,()=>null);
            check(existingSnapshot.Length==1&&fixture.Cleanup.GetSnapshot(fixture.Protected,null).Length==0&&
                result==new LyricLibraryCleanupResult(0,1,0)&&File.ReadAllText(lrc)=="旧歌词缓存"&&fixture.Library.Find(placeholder.Key)?.Deleted==false,
                $"Cleanup protects {extension} {(imported?"imported":"normal")} caches present at preview or arriving after confirmation");
        }
    }

    private static void KeepChangedRecords(Action<bool,string> check)
    {
        using var fixture=new Fixture();
        var active=fixture.CreateLegacyPair("正在播放");
        var offset=fixture.CreateLegacyPair("独立偏移");
        var changed=fixture.CreateLegacyPair("其他编辑");
        var withoutEvidence=fixture.CreateLegacyPair("证据变化");
        var external=fixture.CreateLegacyPair("磁盘更新");
        var alternate=fixture.CreateLegacyPair("经确认的另一版");
        var snapshot=fixture.Cleanup.GetSnapshot(fixture.Protected,null);
        check(snapshot.Length==6&&fixture.Cleanup.GetSnapshot(new HashSet<string>{offset.Key},active.Key).Length==4,
            "Cleanup preview excludes the active recording and independent lyric offsets");

        var song=fixture.Library.List().Single(entry=>entry.Title==withoutEvidence.Title&&entry.HasLyrics);
        fixture.Library.Replace(song,song with{Deleted=true});
        var edited=fixture.Library.Replace(changed,changed with{Lines=[new(0,"我的歌词")],Locked=true,ManualSource=true});
        fixture.Library.Observe(alternate.Key,alternate.Title,alternate.Artist,alternate.Album,alternate.Player,alternate.Duration,timelineVerified:true);
        var addedLater=fixture.CreateLegacyPair("确认后新增");
        var updatedOnDisk=external with{Locked=true,ManualSource=true,Lines=[new(1,"外部改动")]};
        AtomicStore.Write(fixture.FilePath(external.Key),JsonSerializer.Serialize(updatedOnDisk));

        var result=fixture.Cleanup.Apply(snapshot,new HashSet<string>{offset.Key},()=>active.Key);
        var reopen=fixture.Reopen();
        check(result==new LyricLibraryCleanupResult(0,6,0)&&reopen.Find(active.Key)?.Deleted==false&&reopen.Find(offset.Key)?.Deleted==false&&
            reopen.Find(changed.Key) is {Locked:true,ManualSource:true,HasLyrics:true}&&ReferenceEquals(fixture.Library.Find(changed.Key),edited)&&
            reopen.Find(withoutEvidence.Key)?.Deleted==false&&reopen.Find(alternate.Key) is {Deleted:false,TimelineVerified:true}&&
            reopen.Find(external.Key)?.Lines?[0].Text=="外部改动"&&reopen.Find(addedLater.Key)?.Deleted==false,
            "Cleanup retains records that gained active playback, offsets, edits, evidence ambiguity, confirmed timing or disk changes after preview");
    }

    private static void ReportPartialFailure(Action<bool,string> check)
    {
        using var fixture=new Fixture();
        var broken=fixture.CreateLegacyPair("磁盘失败");
        var healthy=fixture.CreateLegacyPair("继续处理");
        var candidates=fixture.Cleanup.GetSnapshot(fixture.Protected,null);
        using var stopped=new CancellationTokenSource();
        stopped.Cancel();
        var cancelled=fixture.Cleanup.Apply(candidates,fixture.Protected,()=>null,stopped.Token);
        check(cancelled==new LyricLibraryCleanupResult(0,2,0,WasCancelled:true)&&
            candidates.All(entry=>fixture.Library.Find(entry.Key)?.Deleted==false),
            "Cancelling a cleanup leaves pending records in the library");

        var obstruction=fixture.FilePath(broken.Key);
        File.Delete(obstruction);
        Directory.CreateDirectory(obstruction);
        var failures=0;
        var result=fixture.Cleanup.Apply([broken,healthy],fixture.Protected,()=>null,reportFailure:_=>failures++);
        check(result==new LyricLibraryCleanupResult(1,0,1)&&failures==1&&
            fixture.Library.Find(broken.Key)?.Deleted==false&&fixture.Reopen().Find(healthy.Key)?.Deleted==true,
            "A disk error is counted without losing the identity or aborting other safe removals");
    }

    private sealed class Fixture : IDisposable
    {
        private readonly DirectoryInfo _temp=Directory.CreateTempSubdirectory("lumibar-cleanup-");
        internal string Root=>_temp.FullName;
        internal HashSet<string> Protected {get;}=new(StringComparer.Ordinal);
        internal LyricLibraryStore Library {get;}
        internal LyricLibraryCleanup Cleanup {get;}

        internal Fixture()
        {
            Library=Reopen();
            Cleanup=new(Library,Root);
        }

        internal LyricLibraryStore Reopen()=>new(Path.Combine(Root,"lyric-library"));
        internal string FilePath(string key)=>Path.Combine(Root,"lyric-library",LyricLibraryStore.FileToken(key)+".json");

        internal LyricLibraryEntry CreateLegacyPair(string title)
        {
            const string artist="本地歌手",album="曲库专辑",player="cloudmusic.exe";
            var canonical=Library.Observe(MediaRules.TrackKey(player,title,artist,album,269),title,artist,album,player,269);
            Library.Replace(canonical,canonical with{Source="同步歌词 · 网易云音乐",Lines=[new(0,"已收录的歌词")]});
            const string matchingTitle="真实上一首";
            var other=Library.Observe(MediaRules.TrackKey(player,matchingTitle,artist,album,172.5),matchingTitle,artist,album,player,172.5);
            if(!other.HasLyrics)Library.Replace(other,other with{Source="同步歌词 · 网易云音乐",Lines=[new(0,"另一首歌")]});
            var placeholder=new LyricLibraryEntry(MediaRules.TrackKey(player,title,artist,album,172.5),title,artist,album,player,172.5,DateTimeOffset.UtcNow);
            var raw=JsonSerializer.SerializeToNode(placeholder)!.AsObject();
            raw.Remove("TimelineVerified");
            AtomicStore.Write(FilePath(placeholder.Key),raw.ToJsonString());
            return Library.Find(placeholder.Key)!;
        }

        public void Dispose()=>_temp.Delete(recursive:true);
    }
}
