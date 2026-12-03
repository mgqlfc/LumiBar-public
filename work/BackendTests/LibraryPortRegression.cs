using LumiBar;

internal static class LibraryPortRegression
{
    internal static void Run(Action<bool,string> check)
    {
        var folder=Path.Combine(Path.GetTempPath(),"LumiBar-library-regression-"+Guid.NewGuid().ToString("N"));
        var libraryFolder=Path.Combine(folder,"library");
        try
        {
            var library=new LyricLibraryStore(libraryFolder);
            var entry=library.Observe("fresh","Song","Artist","Album","Player",180);
            var persistedBeforeCleanup=false;
            var missingCache=Path.Combine(folder,"not-created","song.lrc");
            var warnings=0;
            library.Delete(entry,()=>
            {
                persistedBeforeCleanup=new LyricLibraryStore(libraryFolder).Find(entry.Key)?.Deleted==true;
                LyricLibraryStore.RemoveCaches(_=>warnings++,missingCache);
            });
            check(persistedBeforeCleanup&&warnings==0&&new LyricLibraryStore(libraryFolder).List().Length==0,
                "H3: first-run lyric deletion commits its tombstone before cleaning nonexistent legacy directories");

            var staleDeletionTouchedCache=false;
            try{library.Delete(entry,()=>staleDeletionTouchedCache=true);}
            catch(LyricLibraryConflictException){}
            check(!staleDeletionTouchedCache,"H3: a stale delete cannot remove caches");

            var deleted=library.Find(entry.Key)!;
            check(library.List().Length==0&&library.List(includeDeleted:true).Single()==deleted,
                "T-20 H-L4: a deleted recording is hidden by default but available to explicit recovery");
            var recovered=library.Recover(deleted);
            var reopened=new LyricLibraryStore(libraryFolder).List().Single();
            check(!reopened.Deleted&&!reopened.HasLyrics&&reopened.Key==entry.Key&&reopened.MatchEpoch==recovered.MatchEpoch&&
                reopened.MatchEpoch>deleted.MatchEpoch&&reopened.Duration==entry.Duration,
                "T-20 H-L4: restoring a deleted recording preserves its metadata across reopening");
            var staleRecovery=false;
            try{library.Recover(deleted);}
            catch(LyricLibraryConflictException){staleRecovery=true;}
            check(staleRecovery,"T-20 H-L4: recovery cannot replace a newer row");

            var beforeReset=library.Observe("explicit-reset","Reset","Artist","Album","Player",180);
            var resetCached=false;
            var reset=library.ClearForRescan(beforeReset,()=>
            {
                resetCached=new LyricLibraryStore(libraryFolder).Find(beforeReset.Key) is {Deleted:false,HasLyrics:false,MatchEpoch:>0};
            });
            var oldMatch=LyricMatchCommit.Save(library,beforeReset,[new(2,"old query")],"LRCLIB",true,default);
            var freshMatch=LyricMatchCommit.Save(library,reset,[new(2,"fresh query")],"LRCLIB",true,default);
            check(resetCached&&oldMatch==reset&&freshMatch?.Lines?.Single().Text=="fresh query",
                "T-20 H-L4: a clear keeps the song searchable and fences off matches started before the clear");
            var staleResetTouchedCache=false;
            try{library.ClearForRescan(reset,()=>staleResetTouchedCache=true);}
            catch(LyricLibraryConflictException){}
            var locked=library.Replace(freshMatch!,freshMatch! with{Source="本地 TTML 歌词",Locked=true,ManualSource=true});
            var cleared=library.ClearForRescan(locked,()=>{});
            check(!staleResetTouchedCache&&!cleared.HasLyrics&&!cleared.Deleted&&!cleared.Locked&&!cleared.ManualSource&&
                cleared.Source==null&&cleared.AutomaticMatchRevision==0,
                "T-20 H-L4: stale clear cannot clean caches and confirmed clear removes manual match state");

            var local=library.Replace(cleared,cleared with{Lines=[new(2,"saved original",Translation:"原译文")],
                Source="本地 TTML 歌词",Locked=true,ManualSource=true,Instrumental=true});
            var restoredAuto=library.RestoreAutomaticMatching(local);
            var autoReload=new LyricLibraryStore(libraryFolder).Find(local.Key)!;
            check(!LyricTranslation.Eligible(local)&&LyricTranslation.Eligible(autoReload)&&!autoReload.IsAdjusted(0)&&
                autoReload.IsAdjusted(.5)&&autoReload.Source==local.Source&&ReferenceEquals(restoredAuto.Lines,local.Lines)&&
                autoReload.Lines?.Single().Translation=="原译文"&&LyricMatchScore.NeedsAutomaticReview(autoReload),
                "T-20 M-L2: opting back into automation preserves saved lyrics and their source until a safe better match");

            var original=library.Observe("editor","Song","Artist","Album","Player",180);
            var newer=library.Replace(original,original with{Source="new match",Lines=[new LyricLine(2,"new automatic lyrics")]});
            var conflict=false;
            try{library.Replace(original,original with{Source="stale draft"});}
            catch(LyricLibraryConflictException){conflict=true;}
            var manual=library.Replace(newer,newer with{Source="manual",Lines=[new LyricLine(2,"retained draft")],Locked=true});
            check(conflict&&manual.Locked&&manual.Lines?.Single().Text=="retained draft",
                "H7: a stale editor detects its version conflict and can explicitly save against the newer version");

            var selectedSource=library.Replace(manual,manual with{Source="AMLL",Locked=false,ManualSource=true});
            check(new LyricLibraryStore(libraryFolder).Find(manual.Key)?.IsAdjusted(0)==true&&
                !(selectedSource with{Instrumental=true}).IsAdjusted(.2)&&
                !(original with{Source="AMLL"}).IsAdjusted(0)&&original.IsAdjusted(.2),
                "M9: adjusted lyrics include manual source and timing, while excluding instrumental tracks");

            foreach(var problem in new[]{"[null]","[{\"Seconds\":1,\"Text\":\"word\",\"Words\":[null]}]"})
            {
                var key="corrupt"+problem.Length;
                var invalid=Path.Combine(libraryFolder,LyricLibraryStore.FileToken(key)+".json");
                File.WriteAllText(invalid,$$"""{"Key":"{{key}}","Title":"Song","Artist":"","Album":"","Player":"","Lines":{{problem}}}""");
                check(new LyricLibraryStore(libraryFolder).Find(key)==null,
                    $"M15: damaged lyric arrays do not load ({key})");
            }

            var held=library.Observe("cleanup","First","Artist","Album","Player",180);
            var unrelated=library.Observe("read","Second","Artist","Album","Player",180);
            library.List();
            using var entered=new ManualResetEventSlim();
            using var release=new ManualResetEventSlim();
            var deleting=Task.Run(()=>library.Delete(held,()=>{entered.Set();release.Wait();}));
            try
            {
                var running=entered.Wait(TimeSpan.FromSeconds(3));
                var listing=Task.Run(()=>library.Find(unrelated.Key)==unrelated&&library.List().Contains(unrelated));
                check(running&&listing.Wait(TimeSpan.FromSeconds(3))&&listing.Result,
                    "M15: cache cleanup for one recording leaves other in-memory library reads available");
            }
            finally{release.Set();deleting.GetAwaiter().GetResult();}
        }
        finally
        {
            if(Directory.Exists(libraryFolder))
            {
                foreach(var file in Directory.EnumerateFiles(libraryFolder))File.Delete(file);
                Directory.Delete(libraryFolder);
            }
            if(Directory.Exists(folder))Directory.Delete(folder);
        }

        var line=LyricDocument.Parse("""
            <tt><body><div><p begin="5s" end="6s"><span begin="4.98s" end="5s">Hello</span> <span begin="5.01s" end="5.02s">world</span>  </p></div></body></tt>
            """,true).Single();
        var wordRows=LyricDocument.EditableWords(line);
        var edited=LyricDocument.EditedLine(LyricDocument.EditableStart(line),line.Text,"",wordRows.Replace("\n","\r\n   \r\n"));
        var loaded=LyricDocument.Parse(LyricDocument.Export([edited],true),true).Single();
        check(loaded.Text=="Hello world  "&&loaded.Words?.Count==4&&loaded.Words[1].Text==" "&&
            loaded.Words[0].Start==4.98&&loaded.Words[0].End==5,
            "H9: TTML editor and export round-trip standalone spaces and a word starting just before the paragraph");
        var preserved=LyricDocument.EditedLine(LyricDocument.EditableStart(line),line.Text,"",wordRows,line);
        var paragraph=LyricDocument.Parse(LyricDocument.Export([preserved],true),true).Single();
        check(Math.Abs((paragraph.ParagraphEnd??0)-6)<1e-8&&Math.Abs((paragraph.VocalEnd??0)-5.02)<1e-8,
            "H9: editing preserves a paragraph ending after the last sung word");
        var timedSpace=LyricDocument.EditedLine(4,"","","0|.5|Hi\n.5|.75| \n.75|1|all");
        check(timedSpace is {Text:"Hi all",Words.Count:3},
            "H9: editing accepts both timestamped separators and blank editor rows");
        var literalWords=LyricDocument.EditedLine(4,"Hi, all!","大家好","0|.5|Hi\n||, \n.5|1|all\n||!");
        var literalReload=LyricDocument.Parse(LyricDocument.Export([literalWords],true),true).Single();
        check(literalReload is {Text:"Hi, all!",Translation:"大家好",Words.Count:4}&&
            double.IsNaN(literalReload.Words[1].Start)&&literalReload.Words[1].Text==", "&&literalReload.Words[2].Start==4.5,
            "T-20 H-L7: an untimed nonblank fragment stays between word timings through TTML round-trip");
        var manualConflict=false;
        try{LyricDocument.EditedLine(4,"Edited raw original","",LyricDocument.EditableWords(literalWords),literalWords);}
        catch(InvalidDataException){manualConflict=true;}
        var typedAfterClearing=LyricDocument.EditedLine(4,"Edited raw original","","",literalWords);
        var editedSegments=LyricDocument.EditedLine(4,literalWords.Text,"", "0|1|Words edited",literalWords);
        check(manualConflict&&typedAfterClearing is {Text:"Edited raw original",Words:null}&&editedSegments.Text=="Words edited",
            "T-20 H-L7: timed words cannot silently overwrite a raw edit and either deliberate edit remains available");
        var plain=LyricDocument.ParsePlain("New line\r\n\r\nold original\rchanged",[
            new(double.PositiveInfinity,"old original",Translation:"旧译文",TranslationSource:"QQ 音乐"),
            new(double.PositiveInfinity,"no longer present",Translation:"其他译文")]);
        check(plain.Count==3&&plain.All(line=>double.IsPositiveInfinity(line.Seconds))&&
            plain[1] is {Translation:"旧译文",TranslationSource:"QQ 音乐"}&&plain[2].Translation==null&&
            LyricDocument.ParsePlain(LyricDocument.Export(plain,false)).Select(line=>line.Text)
                .SequenceEqual(plain.Select(line=>line.Text)),"T-20 M-L3: plain text round-trips without fake timestamps and keeps translation on unchanged lines");
        var plainLimit=false;
        try{LyricDocument.ParsePlain(string.Join('\n',Enumerable.Repeat("line",2001)));}
        catch(InvalidDataException){plainLimit=true;}
        var ttmlLimit=false;
        try{LyricDocument.Parse("<tt><body>"+string.Concat(Enumerable.Repeat("<p begin='1s'>line</p>",2001))+"</body></tt>",true);}
        catch(InvalidDataException){ttmlLimit=true;}
        check(plainLimit&&ttmlLimit,"T-20 M-L3: both plain text and TTML surface the line limit instead of silently truncating a draft");
        var cleaned=LyricDocument.Parse(LyricDocument.Export(
            [new LyricLine(2,"a\u0001b\U0001F3B5",Translation:"甲\u0000乙")],true),true).Single();
        check(cleaned.Text=="ab\U0001F3B5"&&cleaned.Translation=="甲乙",
            "H9: TTML export filters XML-illegal control characters and retains supplementary Unicode");
        var ttmlDigits=TimedLyrics.ParseTtml("""<tt><body><p begin="０１:００">invalid</p><p begin="1s">valid</p></body></tt>""");
        check(ttmlDigits.Count==1&&ttmlDigits[0].Text=="valid",
            "M14: non-ASCII TTML clock digits skip only the invalid line");
        var timeline=new CapsuleLyricTimeline(
        [
            new(0,"作词：测试"),
            new(4,"Hello 🌙 tomorrow",[new(4,5,"Hello"),new(double.NaN,double.NaN," "),new(5,6,"🌙"),new(6,7," tomorrow")],
                VocalEnd:7,Translation:"你好\n明天"),
            new(12,"Next line",VocalEnd:13),
            new(15,"One more line")
        ]);
        check(timeline.Read(2,0,45) is {Original:"Hello 🌙 tomorrow",Secondary:"你好 明天",IsTranslation:true,
                Countdown:.5,IsIntro:true,Sweep:{Start:0,End:0,Fraction:0}},
            "Capsule intro previews original and translation without revealing any sung glyph");
        check(timeline.Read(5.5,0,45) is {Original:"Hello 🌙 tomorrow",Sweep:{Start:6,End:8,Fraction:.5}}&&
            timeline.Read(4.25,0,45) is {Sweep:{Start:0,End:5,Fraction:.25}},
            "Capsule word sweep tracks UTF-16 ranges and follows a backward seek");
        check(timeline.Read(9,0,45) is {Original:"Next line",Secondary:"One more line",IsTranslation:false,
                Countdown:.4,IsIntro:false,Sweep:{Fraction:0}},
            "Capsule interlude uses the upcoming line and its secondary row");
        check(timeline.Read(11.5,.5,45) is {Original:"Next line",IsTranslation:false,Sweep:null,Countdown:null}&&
            timeline.Read(16,0,45) is {Original:"One more line",Secondary:""},
            "Line-only lyrics honor timing offset and use an empty secondary row after the last line");
        check(new CapsuleLyricTimeline([new(double.PositiveInfinity,"Plain unsynced text")]).Read(10,0,45)==null,
            "Unsynced lyrics leave the capsule metadata visible");
        check(timeline.Read(5.5,0,45) is {LineProgress:.5}&&timeline.Read(9,0,45) is {LineProgress:0},
            "Capsule segments use vocal duration and stay on their first phrase in gaps");
        static CapsuleLyricPage[] Pages(string text,int width)=>
            CapsuleLyricPages.Split(text,width,value=>new System.Globalization.StringInfo(value).LengthInTextElements);
        check(Pages("A short line",20).SequenceEqual([new CapsuleLyricPage(0,"A short line")]),
            "Capsule pagination preserves text that fits in the previously measured row");
        check(Pages("Come along, take the road",13).Select(page=>page.Text)
                .SequenceEqual(["Come along,","take the road"]),
            "Overlong Latin lyrics split at punctuation and spaces");
        check(Pages("Drive away it's the same,drive away it's the same",45).SequenceEqual(
                [new(0,"Drive away it's the same,"),new(25,"drive away it's the same")]),
            "Repeated English clauses split at the comma even without a space and leave no one-word tail");
        check(Pages("夜色渐深，我们回家。",6).Select(page=>page.Text)
                .SequenceEqual(["夜色渐深，","我们回家。"]),
            "Mandarin lyric and translation clauses keep punctuation with the preceding phrase");
        check(Pages("我们的月光终会到来",5).SequenceEqual([new(0,"我们的月光终会到来")])&&
            Pages("在这样的夜里想见你，啊",11).SequenceEqual([new(0,"在这样的夜里想见你，啊")])&&
            Pages("I know you came back, tonight",22).SequenceEqual([new(0,"I know you came back, tonight")]),
            "Unpunctuated lyrics and fragments with an isolated tail fall back to scrolling the whole line");
        check(Pages("I think you'll be here, and we can stay, forever",26).Select(page=>page.Text)
                .SequenceEqual(["I think you'll be here,","and we can stay, forever"]),
            "The planner joins a tiny fragment to its adjacent clause when it fits");
        check(Pages("🎤👩🏽‍🎤e\u0301",1).SequenceEqual([new(0,"🎤👩🏽‍🎤e\u0301")])&&
            Pages("I waited until 3.14 before you came",21).Length==1&&
            Pages("I waited for Dr. Moon to arrive",20).Length==1&&
            Pages("You said \"we can stay, town is safe\"",24).Length==1,
            "Emoji, accents, decimals, abbreviated titles and punctuation inside quotes do not force artificial breaks");
        check(Pages("“我仍听见你的声音。”然后我看着月亮。",13).Select(page=>page.Text)
                .SequenceEqual(["“我仍听见你的声音。”","然后我看着月亮。"]),
            "A complete quotation may split after its closing quote without stranding the quote");
        check(Pages("遠くへ歩いて、明日を待とう。",8).Select(page=>page.Text)
                .SequenceEqual(["遠くへ歩いて、","明日を待とう。"])&&
            Pages("‘We can stay,still we walk home",21).Select(page=>page.Text)
                .SequenceEqual(["‘We can stay,","still we walk home"]),
            "Japanese punctuation divides complete phrases and an unmatched quote does not hide other boundaries");
        var page=new CapsuleLyricPage(5,"BCD");
        check(page.Project(new CapsuleLyricSweep(3,9,.5))==new CapsuleLyricSweep(0,3,1d/3)&&
            page.Project(new CapsuleLyricSweep(8,9,.5))==new CapsuleLyricSweep(3,3,0),
            "Native karaoke clipping projects sentence-relative timing back onto the visible phrase");
    }
}
