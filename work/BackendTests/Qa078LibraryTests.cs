using LumiBar;

internal static class Qa078LibraryTests
{
    internal static async Task<List<string>> Run()
    {
        var results=new List<string>();
        void Check(bool pass,string name)=>results.Add($"{(pass?"PASS":"FAIL")} {name}");
        try{LyricDocument.EditedLine(4,"First line\nSecond line","","",null);
            Check(false,"Inline originals reject accidental multiline records without dropping text");}
        catch(InvalidDataException){Check(true,"Inline originals reject accidental multiline records without dropping text");}
        var previous=new LyricLine(4,"First\nSecond",[new(4,5,"First\n"),new(5,6,"Second")],6,"原译文","译文来源",7);
        var moved=LyricDocument.EditedLine(7,previous.Text,"新译文",LyricDocument.EditableWords(previous),previous);
        Check(moved.Text==previous.Text&&moved.Words is [{Start:7,End:8,Text:"First\n"},{Start:8,End:9,Text:"Second"}]&&
            moved.VocalEnd==9&&moved.ParagraphEnd==10&&moved.Translation=="新译文"&&moved.TranslationSource==null,
            "Retiming a legacy multiline word keeps literal line breaks and translates all endpoints");
        var untimed=previous with{Words=[new(double.NaN,double.NaN,"First\n"),new(4,6,"Second")]};
        var kept=LyricDocument.EditedLine(5,untimed.Text,untimed.Translation!,LyricDocument.EditableWords(untimed),untimed);
        Check(kept.Text==untimed.Text&&kept.Words?[0].Text=="First\n"&&double.IsNaN(kept.Words![0].Start)&&
            kept.TranslationSource=="译文来源","Retiming retains untimed multiline annotations and an unchanged translation source");

        var folder=Path.Combine(AppContext.BaseDirectory,"test-data","qa078-library-"+Guid.NewGuid().ToString("N"));
        var library=new LyricLibraryStore(folder);
        const string player="cloudmusic.exe",artist="QA Artist",album="QA Album",title="Archive target";
        LyricLibraryEntry Observe(string name,double duration)=>library.Observe(MediaRules.TrackKey(player,name,artist,album,duration),name,artist,album,player,duration);
        var actual=Observe(title,269);
        actual=library.Replace(actual,actual with{Lines=[new(1,"Real lyric")],Source="online"});
        var evidence=Observe("Previous song",172.5);
        evidence=library.Replace(evidence,evidence with{Lines=[new(1,"Other lyric")],Source="online"});
        var placeholder=Observe(title,172.5);
        var other=Observe("Unrelated",181);
        for(var index=0;(StringComparer.Ordinal.GetHashCode(other.Key)&63)==(StringComparer.Ordinal.GetHashCode(placeholder.Key)&63);index++)
            other=Observe("Unrelated "+index,181);
        var rowCount=library.List().Length;
        var protectedKeys=new HashSet<string>(StringComparer.Ordinal);
        Check(LyricLibraryDisplay.IsStalePlaceholder(placeholder,library.List(),protectedKeys),"Concurrent archive fixture has corroborated duplicate evidence");
        var completedRead=false;var completedWrite=false;
        var archived=await Task.Run(()=>library.TryArchiveStalePlaceholder(placeholder,protectedKeys,()=>
        {
            var read=Task.Run(()=>{completedRead=library.List().Length==rowCount;});
            var write=Task.Run(()=>{library.Replace(other,other with{Instrumental=true});completedWrite=true;});
            return Task.WaitAll([read,write],TimeSpan.FromSeconds(2));
        })).WaitAsync(TimeSpan.FromSeconds(5));
        Check(archived&&completedRead&&completedWrite&&library.Find(placeholder.Key) is {Deleted:true,MatchEpoch:1},
            "Archive cache checks do not block unrelated cached reads or cross-key writes");

        var rejected=Observe("New target",172.5);
        var correct=Observe("New target",269);
        correct=library.Replace(correct,correct with{Lines=[new(1,"Known version")],Source="online"});
        var invalidated=library.TryArchiveStalePlaceholder(rejected,protectedKeys,()=>
        {
            library.Replace(correct,correct with{Deleted=true});
            return true;
        });
        Check(!invalidated&&library.Find(rejected.Key)?.Deleted==false,
            "Archive rechecks duplicate evidence after a callback changes another recording");
        return results;
    }
}
