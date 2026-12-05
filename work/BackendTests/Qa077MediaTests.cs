using LumiBar;

internal static class Qa077MediaTests
{
    internal static void Run(Action<bool,string> check)
    {
        var indented=TimedLyrics.ParseTtml("""
            <tt xmlns:ttm="http://www.w3.org/ns/ttml#metadata"><body><div>
              <p begin="10s" end="12s">
                <span begin="0s" end="1s">你<span ttm:role="x-roman">ni</span></span>
                <span begin="1s" end="2s">好<span ttm:role="x-bg">background</span></span>
              </p>
            </div></body></tt>
            """);
        check(indented is [{Text:"你好",Words.Count:2}],
            "QA077 TTML formatting indentation and nested annotation text never enter the vocal line");
        check(indented[0].Words?.Select(word=>word.Text).SequenceEqual(new[]{"你","好"})==true,
            "QA077 nested annotations do not pollute individual word timing tokens");
        var spaced=TimedLyrics.ParseTtml("""<tt><body><p begin="0s" end="3s"><span begin="0s" end="1s">hello</span> <span begin="1s" end="2s">world </span><span begin="2s" end="3s">again</span></p></body></tt>""");
        check(spaced is [{Text:"hello world again",Words.Count:4}],
            "QA077 TTML keeps deliberate inline spaces and trailing timed-word spaces");
        var gap=TimedLyrics.ParseTtml("""<tt><body><p begin="0s" end="2s">First</p><p begin="8s" end="10s">Next</p></body></tt>""");
        check(TimedLyrics.Cues(gap).Any(cue=>cue.NextIndex==1&&cue.VocalEnd==2&&cue.NextStart==8),
            "QA077 paragraph end timestamps provide interlude countdowns without word timing");
        var malformedGap=TimedLyrics.ParseTtml("""<tt><body><p begin="0s" end="2s">First</p><p begin="8s" end="10s"><span begin="9s" end="8s">Still readable</span></p></body></tt>""");
        check(malformedGap[1].Text=="Still readable"&&malformedGap[1].ParagraphEnd==null&&TimedLyrics.Cues(malformedGap).Count()==1,
            "QA077 malformed word ranges retain text without creating a fabricated paragraph-only countdown");
        var krc=OnlineLyricCatalog.ParseKugouKrc("\ufeff[offset:500]\n[2000,1000]<0,500,0>first<500,500,0> line");
        check(krc is [{Seconds:1.5,VocalEnd:2.5,ParagraphEnd:2.5}]&&
            krc[0].Words?[0] is {Start:1.5,End:2},
            "QA077 KRC BOM and positive offset shift line, words and paragraph as one timeline");
        var negative=OnlineLyricCatalog.ParseKugouKrc("[offset:-500]\n[2000,1000]<0,1000,0>later");
        check(negative is [{Seconds:2.5,VocalEnd:3.5,ParagraphEnd:3.5}],
            "QA077 a negative KRC offset delays every timing consistently");

        var at=new DateTimeOffset(2026,12,5,0,0,0,TimeSpan.Zero);
        MediaTimelineReading Reading(double duration,double position,double time=0,bool playing=true)=>
            new(duration,position,at.AddSeconds(time),playing);
        var identity=new MediaTimelineIdentity();
        identity.Read(false,false,Reading(150,30),0);
        identity.Read(true,true,Reading(150,30.4,.4),400);
        identity.Read(true,false,Reading(199,121,.5),500);
        identity.Read(true,false,Reading(199,121,.5),600);
        check(identity.Read(true,true,Reading(199,121,.5),2000).Duration==0,
            "QA077 event-driven provisional clocks retain their initial safety hold");
        var recovered=identity.Read(true,true,Reading(199,121,.5),4200);
        check(recovered is {Duration:199,UseTimeline:true,Status:MediaTimelineStatus.Recovered}&&!identity.IsVerified,
            "QA077 stable event-driven playing clocks recover display without becoming a persisted recording identity");
        identity.Read(true,false,Reading(150,31,4.4),4400);
        check(identity.Read(true,true,Reading(150,31.4,4.8),4800) is {Duration:150,UseTimeline:true},
            "QA077 switching after a provisional recovery cannot reuse a two-songs-old previous clock");

        identity.Reset();
        identity.Read(false,false,Reading(150,30),0);
        identity.Read(true,true,Reading(150,30.4,.4),400);
        identity.Read(true,false,Reading(199,121,.5),500);
        identity.Read(true,false,Reading(199,121,.5,playing:false),600);
        check(identity.Read(true,true,Reading(199,121,.5,playing:false),6000).Duration==0,
            "QA077 a paused inherited clock does not qualify for stable-playing recovery");
    }
}
