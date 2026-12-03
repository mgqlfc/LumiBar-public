namespace LumiBar;

internal readonly record struct CapsuleLyricSweep(int Start,int End,double Fraction);
internal readonly record struct CapsuleLyricFrame(int Index,string Original,string Secondary,bool IsTranslation,
    CapsuleLyricSweep? Sweep,double? Countdown,bool IsIntro,double LineProgress,int PageIndex=0);

internal sealed class CapsuleLyricTimeline
{
    private readonly record struct Word(int Start,int End,double StartsAt,double EndsAt);
    private sealed record PreparedLine(string Text,Word[] Words);
    private readonly LyricLine[] _lines;
    private readonly LyricCue[] _cues;
    private readonly PreparedLine?[] _prepared;

    internal CapsuleLyricTimeline(IReadOnlyList<LyricLine> lines)
    {
        _lines=lines.Where(line=>double.IsFinite(line.Seconds)&&!string.IsNullOrWhiteSpace(line.Text)&&
            !TimedLyrics.IsCredit(line.Text)).OrderBy(line=>line.Seconds).ToArray();
        _cues=TimedLyrics.Cues(_lines).ToArray();
        _prepared=new PreparedLine?[_lines.Length];
    }

    internal CapsuleLyricFrame? Read(double position,double offset,double duration)
    {
        if(_lines.Length==0||!double.IsFinite(position)||!double.IsFinite(offset))return null;
        var clock=position+offset;
        foreach(var cue in _cues)
        {
            if(cue.NextStart<=clock)continue;
            if(cue.Progress(position,offset,duration) is {} progress)
                return Frame(cue.NextIndex,clock,duration,progress,cue.VocalEnd==null);
            break;
        }

        // A short lead-in still previews the first timed line, without dots.
        return Frame(Math.Max(0,Lrc.Active(_lines,clock)),clock,duration,null,false);
    }

    private CapsuleLyricFrame Frame(int index,double clock,double duration,double? countdown,bool intro)
    {
        var line=_lines[index];
        var prepared=_prepared[index]??=Prepare(line);
        var translated=!string.IsNullOrWhiteSpace(line.Translation);
        var secondary=translated?OneLine(line.Translation!).Trim():
            index+1<_lines.Length?(_prepared[index+1]??=Prepare(_lines[index+1])).Text:"";
        CapsuleLyricSweep? sweep=null;
        if(countdown!=null||clock<line.Seconds)
            sweep=new(0,0,0);
        else if(prepared.Words.Length>0)
        {
            var words=prepared.Words;
            int lo=0,hi=words.Length;
            while(lo<hi)
            {
                var mid=lo+(hi-lo)/2;
                if(words[mid].StartsAt<=clock)lo=mid+1;
                else hi=mid;
            }
            if(lo==0)sweep=new(0,0,0);
            else
            {
                var word=words[lo-1];
                sweep=new(word.Start,word.End,Math.Clamp((clock-word.StartsAt)/(word.EndsAt-word.StartsAt),0,1));
            }
        }
        var nextStart=index+1<_lines.Length?_lines[index+1].Seconds:duration;
        if(!double.IsFinite(nextStart)||nextStart<=line.Seconds)nextStart=line.Seconds+5;
        var end=line.VocalEnd is {} vocalEnd&&double.IsFinite(vocalEnd)&&vocalEnd>line.Seconds
            ?Math.Min(vocalEnd,nextStart):nextStart;
        var lineProgress=countdown.HasValue?0:Math.Clamp((clock-line.Seconds)/(end-line.Seconds),0,1);
        return new(index,prepared.Text,secondary,translated,sweep,countdown,intro,lineProgress);
    }

    private static PreparedLine Prepare(LyricLine line)
    {
        var display=OneLine(line.Text).Trim();
        if(line.Words is not {Count:>0} source)return new(display,[]);
        var tokens=source.Select(word=>OneLine(word.Text)).ToArray();
        var combined=string.Concat(tokens);
        if(!StringComparer.Ordinal.Equals(display,combined.Trim()))return new(display,[]);
        var leading=combined.Length-combined.TrimStart().Length;
        var words=new List<Word>(tokens.Length);
        var cursor=-leading;
        for(var i=0;i<tokens.Length;i++)
        {
            var token=tokens[i];
            var word=source[i];
            var start=Math.Max(0,cursor);
            cursor+=token.Length;
            var end=Math.Min(display.Length,cursor);
            if(end<=start||string.IsNullOrWhiteSpace(token)||!double.IsFinite(word.Start)||
                !double.IsFinite(word.End)||word.End<=word.Start)continue;
            if(words.Count>0&&word.Start<words[^1].StartsAt)return new(display,[]);
            words.Add(new(start,end,word.Start,word.End));
        }
        return new(display,words.ToArray());
    }

    private static string OneLine(string text)=>text.Replace('\r',' ').Replace('\n',' ').Replace('\t',' ');
}
