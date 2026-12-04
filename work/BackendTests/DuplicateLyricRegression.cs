using LumiBar;

internal static class DuplicateLyricRegression
{
    internal static void Run(Action<bool,string> check)
    {
        Timeline(check);
        LegacyDisplay(check);
        LyricLibraryCleanupRegression.Run(check);
    }

    private static void Timeline(Action<bool,string> check)
    {
        var start=new DateTimeOffset(2026,12,3,0,0,0,TimeSpan.Zero);
        MediaTimelineReading At(double duration,double position,double seconds=0)=>new(duration,position,start.AddSeconds(seconds),Playing:true);
        var gate=new MediaTimelineIdentity();
        var first=At(172.5,33);
        check(gate.Read(false,false,first,100).Duration==0&&gate.ShouldRetrySoon(325)&&
            gate.Read(true,true,first,460).Duration==172.5,
            "Two stable timeline observations admit a duration while the switch remains provisional");
        check(gate.Read(true,true,At(172.53,34,1),510).Duration==172.5&&
            MediaRules.TrackKey("p","a","b","c",172.53)!=MediaRules.TrackKey("p","a","b","c",172.5)&&
            MediaTimelineIdentity.SameDuration(172.53,172.5),
            "Subsecond jitter across a rounding boundary retains the existing playback and seek identity");

        var changed=gate.Read(true,false,At(172.53,35,1.5),700);
        var advancingOldClock=gate.Read(true,true,At(172.53,36,3),1950);
        check(changed.Duration==0&&!changed.UseTimeline&&advancingOldClock.Duration==0&&
            !MediaRules.CanObserveLyrics(advancingOldClock.Duration,PlaybackKind.Music,false),
            "Title-first switch does not write a placeholder from a naturally advancing previous timeline");
        check(gate.Read(true,true,At(204.213,.8,3.2),2000).Duration==0&&
            gate.Read(true,true,At(204.213,1.2,3.6),2400).Duration==204.213,
            "New duration is accepted once observed twice, rather than carrying over the old time");

        var nextTimelineEarly=gate.Read(true,true,At(256,0,4),2500);
        check(nextTimelineEarly.Duration==204.213&&!nextTimelineEarly.UseTimeline,
            "Duration-first switch keeps last key and does not apply the next track position to old lyrics");
        check(gate.Read(true,false,At(256,.2,4.2),2700).Duration==0&&
            gate.Read(true,true,At(256,.7,4.7),3100).Duration==256,
            "The delayed metadata attaches the already reported timeline to the next track");

        gate.Read(false,false,At(200,.4),0);
        gate.Read(true,true,At(200,.4),400);
        check(gate.Read(true,false,At(200,.4),500).Duration==0&&
            gate.Read(true,true,At(200,1.1,.7),700).Duration==0&&
            gate.Read(true,true,At(200,1.5,1.1),1150).Duration==0,
            "Naturally advancing timeline with newer timestamps stays unconfirmed for an equal-length next track");
        check(gate.Read(true,true,At(200,1.1,2),1600).Duration==0&&
            gate.Read(true,true,At(200,1.55,2.45),2050).Duration==200,
            "An equal-length next track is recognized when its first fresh reading is already past the first second");

        gate.Read(false,false,At(256,250),0);
        gate.Read(true,true,At(256,250),400);
        gate.Read(true,true,At(256,.2,6.2),6500);
        check(gate.Read(true,false,At(256,.2,6.2),6680).Duration==0&&
            gate.Read(true,true,At(256,.6,6.6),7090).Duration==256,
            "An end-to-start clock wrap still identifies an equal-length next song when its title arrives later");

        gate.Read(false,false,new(160,20,default),0);
        gate.Read(true,true,new(160,20,default),400);
        check(gate.Read(true,false,new(160,20,default),500).Duration==0&&
            gate.Read(true,true,new(160,20,default),5000).Duration==0&&!gate.ShouldRetrySoon(5000)&&
            gate.Read(true,true,new(160,0,default),5100).Duration==0&&
            gate.Read(true,true,new(160,.5,default),5550).Duration==160,
            "Providers with repeated or zero timestamps need a real rewind for same-length tracks and do not poll fast indefinitely");

        // A quick metadata change can inherit an unconfirmed clock already
        // delivered by the player. Use the lengths and positions from the real trace.
        void StartLateMetadata(MediaTimelineIdentity identity)
        {
            identity.Reset();
            identity.Read(false,false,At(150.893,30),0);
            identity.Read(true,true,At(150.893,30.4,.4),400);
            identity.Read(true,false,At(199.013,121.63,.5),500);
            identity.Read(true,false,At(199.013,121.63,.5),600);
        }
        StartLateMetadata(gate);
        check(gate.Read(true,true,At(199.013,123.68,2.55),2650).Duration==0&&
            gate.Read(true,true,At(199.013,124.70,3.57),3670).Duration==0&&
            gate.Read(true,true,At(199.013,125.72,4.59),4690) is {Duration:199.013,UseTimeline:true,Status:MediaTimelineStatus.Recovered}&&
            gate.Read(true,true,At(199.013,126.72,5.59),5690).UseTimeline&&!gate.IsVerified&&
            !MediaRules.CanObserveLyrics(199.013,PlaybackKind.Music,false,gate.IsVerified),
            "A progressing clock from an unconfirmed quick-skip candidate recovers after late metadata");
        StartLateMetadata(gate);
        check(gate.Read(true,true,At(199.013,123.68,2.55),2650).Duration==0&&
            gate.Read(true,true,At(199.013,124.70,3.57),2670).Duration==0&&
            gate.Read(true,true,At(199.013,125.72,4.59),2690).Duration==0,
            "A burst of delayed timestamps cannot qualify as live recovery");
        StartLateMetadata(gate);
        check(gate.Read(true,true,At(199.013,123.68,2.55),2650).Duration==0&&
            gate.Read(true,true,At(199.013,123.68,2.55),3750).Duration==0&&
            gate.Read(true,true,At(199.013,123.68,4.65),4750).Duration==0&&
            gate.Read(true,true,At(199.013,123.68,5.65),5750).Duration==0,
            "Frozen clocks and repeated timestamps cannot recover an unconfirmed duration");
        StartLateMetadata(gate);
        check(gate.Read(true,true,At(199.013,123.68,2.55),2650).Duration==0&&
            gate.Read(true,true,At(199.013,124.70,3.57),3670).Duration==0&&
            gate.Read(true,false,At(199.013,125.72,4.59),4690).Duration==0&&
            gate.Read(true,true,At(199.013,126.74,5.61),5710).Duration==0&&
            gate.Read(true,true,At(199.013,127.76,6.63),6730) is {Duration:199.013,UseTimeline:true},
            "A second metadata change clears collected recovery evidence and reevaluates the current clock");
        gate.Reset();
        gate.Read(false,false,At(199.013,25),0);
        gate.Read(true,true,At(199.013,25.4,.4),400);
        check(gate.Read(true,false,At(199.013,25.5,.5),500).Duration==0&&
            gate.Read(true,true,At(199.013,31,6),6000).Duration==0&&
            gate.Read(true,true,At(199.013,32,7),7000).Duration==0&&
            gate.Read(true,true,At(199.013,33,8),8000).Duration==0,
            "A verified previous song continuing at the same pace remains blocked even after fast polling ends");
    }

    private static void LegacyDisplay(Action<bool,string> check)
    {
        var date=new DateTimeOffset(2026,12,3,20,49,0,TimeSpan.FromHours(8));
        LyricLibraryEntry Recording(string title,double duration,int seconds,bool populated=false,string player="cloudmusic.exe")=>
            new(MediaRules.TrackKey(player,title,"曲库歌手","曲库专辑",duration),title,"曲库歌手","曲库专辑",player,duration,date.AddSeconds(seconds),
                Source:populated?"同步歌词 · 网易云音乐":null,Lines:populated?[new(1,"原文歌词")]:null);
        var songA=Recording("中文曲目甲",172.5,60,true);
        var staleA=Recording(songA.Title,256,180);
        var songB=Recording("中文曲目乙",268.226,11,true);
        var staleB=Recording(songB.Title,172.5,55);
        var songC=Recording("中文曲目丙",204.213,334,true);
        var staleC=Recording(songC.Title,172.5,343);
        var actual256=Recording("另一首有歌词的曲目",256,187,true);
        var realAlternate=Recording(songA.Title,319.04,190);
        var sameDurationOnOtherPlayer=Recording("另一播放器的曲目",319.04,200,true,"Spotify.exe");
        var keys=new HashSet<string>();
        LyricLibraryEntry[] Rows(params LyricLibraryEntry[] others)=>[songA,staleA,songB,staleB,songC,staleC,actual256,..others];
        var visible=LyricLibraryDisplay.WithoutStalePlaceholders(Rows(realAlternate,sameDurationOnOtherPlayer),keys);
        check(visible.Length==6&&new[]{songA,songB,songC,actual256,realAlternate,sameDurationOnOtherPlayer}.All(visible.Contains)&&
            !visible.Contains(staleA)&&!visible.Contains(staleB)&&!visible.Contains(staleC),
            "The three real Chinese mixed-record patterns hide only the unverified borrowed-duration placeholder");

        var ownLengthJitter=Recording(songB.Title,267.48,26);
        check(!LyricLibraryDisplay.WithoutStalePlaceholders(Rows(ownLengthJitter),keys).Contains(ownLengthJitter),
            "Historic keys split by slight unconfirmed duration jitter display only the populated version");
        var knownDifferent=staleA with{TimelineVerified=true};
        var adjustedEmpty=staleB with{MatchEpoch=2};
        var instrumental=staleC with{Instrumental=true};
        var protectedVariants=LyricLibraryDisplay.WithoutStalePlaceholders([songA,knownDifferent,songB,adjustedEmpty,
            songC,instrumental,actual256],keys);
        check(protectedVariants.Contains(knownDifferent)&&protectedVariants.Contains(adjustedEmpty)&&protectedVariants.Contains(instrumental),
            "Confirmed different recordings, cleared lyrics, and instrumental records keep their own rows");
        check(LyricLibraryDisplay.WithoutStalePlaceholders(Rows(),new HashSet<string>{staleA.Key}).Contains(staleA),
            "An explicit lyric offset keeps the historical row visible");
        var deleted=staleA with{Deleted=true};
        var locked=staleB with{Locked=true};
        var manual=staleC with{ManualSource=true};
        var explicitlyPreserved=LyricLibraryDisplay.WithoutStalePlaceholders([songA,deleted,songB,locked,songC,manual,actual256],keys);
        check(explicitlyPreserved.Contains(deleted)&&explicitlyPreserved.Contains(locked)&&explicitlyPreserved.Contains(manual),
            "Deleted history, manual choices and locks are preserved");
        var alternateFilled=Recording(songA.Title,realAlternate.Duration,195,true);
        check(LyricLibraryDisplay.WithoutStalePlaceholders(Rows(alternateFilled),keys).Contains(staleA),
            "More than one populated same-metadata version prevents ambiguous legacy suppression");

        var dir=Directory.CreateTempSubdirectory("lumibar-identity-");
        try
        {
            var store=new LyricLibraryStore(dir.FullName);
            var old=store.Observe(staleA.Key,staleA.Title,staleA.Artist,staleA.Album,staleA.Player,staleA.Duration);
            var seen=store.Observe(old.Key,old.Title,old.Artist,old.Album,old.Player,old.Duration,timelineVerified:true);
            var reopened=new LyricLibraryStore(dir.FullName).Find(old.Key);
            check(!old.TimelineVerified&&seen.TimelineVerified&&reopened is {TimelineVerified:true}&&reopened.Key==old.Key&&reopened.Updated==old.Updated,
                "A later confirmed playback retains the same historic key and reveals its genuinely distinct recording");
        }
        finally{dir.Delete(recursive:true);}
    }
}
