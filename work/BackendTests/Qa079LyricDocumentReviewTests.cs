using LumiBar;

internal static class Qa079LyricDocumentReviewTests
{
    internal static void Run(Action<bool,string> check)
    {
        var legacy=new LyricLine(4,"First\nSecond",[new(double.NaN,double.NaN,"First\n"),new(4,6,"Second")],6,"译文","来源",7);
        var editable=LyricDocument.EditableWords(legacy);
        var changed=editable.Replace("0 | 2 |Second","0 | 1.5 |Second",StringComparison.Ordinal);
        var edited=LyricDocument.EditedLine(4,legacy.Text,legacy.Translation!,changed,legacy);
        check(edited.Text==legacy.Text&&edited.Words is [{Text:"First\n"},{Start:4,End:5.5,Text:"Second"}]&&
            edited.Translation==legacy.Translation&&edited.TranslationSource==legacy.TranslationSource,
            "Retiming one word preserves the literal newline in an unchanged untimed legacy segment");

        var timed=legacy with{Words=[new(4,5,"First\r\n"),new(5,6,"Second")],Text="First\r\nSecond"};
        var timedWords=LyricDocument.EditableWords(timed);
        var timedEdit=LyricDocument.EditedLine(4,timed.Text,timed.Translation!,timedWords.Replace("0 | 1 |First ","0 | 0.8 |First ",StringComparison.Ordinal),timed);
        check(timedWords.Split('\n').Length==2&&timedEdit.Text==timed.Text&&
            timedEdit.Words is [{Start:4,End:4.8,Text:"First\r\n"},{Text:"Second"}],
            "Timed legacy multiline segments use one editor row and retain exact line breaks when their own time changes");

        var mismatch=false;
        try{LyricDocument.EditedLine(4,legacy.Text,"",changed.Replace("First ","Other ",StringComparison.Ordinal),legacy);}
        catch(InvalidDataException){mismatch=true;}
        check(mismatch,"A changed legacy segment cannot silently replace an unchanged multiline original");
        var countMismatch=false;
        try{LyricDocument.EditedLine(4,legacy.Text,"","0 | 1 |First Second",legacy);}
        catch(InvalidDataException){countMismatch=true;}
        check(countMismatch,"Removing a legacy segment requires explicit source editing or clearing word timing");

        var cleared=LyricDocument.EditedLine(4,legacy.Text,legacy.Translation!,"",legacy);
        check(cleared.Text==legacy.Text&&cleared.Words==null,
            "Explicitly clearing word segments keeps a legacy multiline original intact");
        var replacement=LyricDocument.EditedLine(4,"A new sentence",legacy.Translation!,"",legacy);
        check(replacement.Text=="A new sentence"&&replacement.Words==null,
            "Explicitly replacing a legacy original after clearing word segments remains available");

        var newMultiline=false;
        try{LyricDocument.EditedLine(4,"A first line\nA second line","","",null);}
        catch(InvalidDataException){newMultiline=true;}
        var changedMultiline=false;
        try{LyricDocument.EditedLine(4,"First\nChanged",legacy.Translation!,"",legacy);}
        catch(InvalidDataException){changedMultiline=true;}
        check(newMultiline&&changedMultiline,
            "New or changed multiline originals still require separate lyric rows or explicit source editing");

        var noPriorSegments=false;
        var plainLegacy=legacy with{Words=null};
        try{LyricDocument.EditedLine(4,plainLegacy.Text,"","0 | 1 |First Second",plainLegacy);}
        catch(InvalidDataException){noPriorSegments=true;}
        check(noPriorSegments,
            "Adding incompatible word segments to a multiline legacy line cannot flatten its original text");
    }
}
