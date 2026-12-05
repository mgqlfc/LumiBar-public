using System.Globalization;
using LumiBar;

internal static class Qa077LibraryTests
{
    internal static async Task<List<string>> Run()
    {
        var results=new List<string>();
        void Check(bool pass,string name)=>results.Add($"{(pass?"PASS":"FAIL")} {name}");
        var track=new LyricLibraryEntry("qa","Song","Artist","Album","player",180,DateTimeOffset.UtcNow);
        var folder=Path.Combine(AppContext.BaseDirectory,"test-data","qa077-artwork-"+Guid.NewGuid().ToString("N"));
        var calls=0;
        var cache=new LibraryArtworkCache(folder,(_,_)=>{calls++;throw new InvalidDataException("chunked image exceeds limit");});
        Check(await cache.GetAsync(track,true)==null&&await cache.GetAsync(track,true)==null&&calls==1,
            "Oversized chunked artwork becomes a bounded negative cache instead of escaping to the UI");
        Directory.CreateDirectory(folder);
        for(var index=0;index<LibraryArtworkCache.MaxEntries+3;index++)
        {
            var file=Path.Combine(folder,index.ToString("x64")+".img");
            await File.WriteAllBytesAsync(file,[1]);
            File.SetLastWriteTimeUtc(file,DateTime.UtcNow.AddMinutes(-index));
        }
        cache.Prune();
        Check(Directory.GetFiles(folder,"*.img").Length==LibraryArtworkCache.MaxEntries,
            "Artwork LRU enforces a maximum of 300 files");
        var obsolete=Path.Combine(folder,"old-orphan.img");
        await File.WriteAllBytesAsync(obsolete,[1]);File.SetLastWriteTimeUtc(obsolete,DateTime.UtcNow.AddDays(-8));
        var recent=Path.Combine(folder,"recent-native.img");await File.WriteAllBytesAsync(recent,[1]);
        cache.Prune(new HashSet<string>{"0".PadLeft(64,'0')});
        Check(!File.Exists(obsolete)&&File.Exists(recent),"Orphan cover cleanup protects covers arriving before their lyric entry");
        var quota=Path.Combine(folder,"quota");Directory.CreateDirectory(quota);
        var quotaCache=new LibraryArtworkCache(quota,(_,_)=>Task.FromResult<byte[]?>(null));
        for(var index=0;index<5;index++)
            await File.WriteAllBytesAsync(Path.Combine(quota,index+".img"),new byte[8*1024*1024]);
        quotaCache.Prune();
        Check(new DirectoryInfo(quota).GetFiles("*.img").Sum(file=>file.Length)<=LibraryArtworkCache.MaxCacheBytes,
            "Artwork cache enforces the 32 MB disk quota independently of file count");
        Check(LyricDocument.TryReadEditorTime("01:23.5",out var time)&&Math.Abs(time-83.5)<.001,
            "Inline lyric timestamps accept minute and second notation");
        var prior=CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("fr-FR");
            Check(LyricDocument.TryReadEditorTime("12.5",out time)&&time==12.5&&
                LyricDocument.TryReadEditorTime("12,5",out time)&&time==12.5,
                "Inline timestamps accept invariant and local decimal input");
        }
        finally{CultureInfo.CurrentCulture=prior;}
        Check(!LyricDocument.TryReadEditorTime("NaN",out _)&&!LyricDocument.TryReadEditorTime("-4",out _),
            "Inline timestamps reject nonfinite and negative times");
        try{LyricDocument.Export([new(1,"Timed"),new(double.PositiveInfinity,"Untimed")],false);
            Check(false,"Mixed timeline export refuses silent loss of untimed lyrics");}
        catch(InvalidDataException){Check(true,"Mixed timeline export refuses silent loss of untimed lyrics");}
        var exported=LyricDocument.Export([new(1,"Word",VocalEnd:5,ParagraphEnd:3)],true);
        Check(exported.Contains("end=\"5s\"",StringComparison.Ordinal),"TTML export never truncates vocal timing to an earlier paragraph end");
        return results;
    }
}
