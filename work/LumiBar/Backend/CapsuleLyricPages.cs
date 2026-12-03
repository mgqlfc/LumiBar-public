using System.Globalization;

namespace LumiBar;

internal readonly record struct CapsuleLyricPage(int Start,string Text)
{
    internal int End=>Start+Text.Length;

    internal CapsuleLyricSweep Project(CapsuleLyricSweep sweep)
    {
        var start=Math.Clamp(sweep.Start-Start,0,Text.Length);
        var end=Math.Clamp(sweep.End-Start,start,Text.Length);
        if(sweep.End<=sweep.Start||end==start)return new(start,end,0);
        var cursor=sweep.Start+(sweep.End-sweep.Start)*sweep.Fraction;
        return new(start,end,Math.Clamp((cursor-Start-start)/(end-start),0,1));
    }
}

internal static class CapsuleLyricPages
{
    private const string Opening="([{‘“「『（［｛《〈【〔〖";
    private const string Closing=")]}’”」』）］｝》〉】〕〗、，。；：！？,.!?;:%…";

    internal static CapsuleLyricPage[] Split(string text,double width,Func<string,double> measure,
        Func<string,IEnumerable<int>> wordEnds)
    {
        if(text.Length==0||width<=0||measure(text)<=width)return [new(0,text)];
        var points=StringInfo.ParseCombiningCharacters(text);
        var boundaries=new HashSet<int>(wordEnds(text));
        var pages=new List<CapsuleLyricPage>();
        var begin=0;
        while(begin<points.Length)
        {
            var start=points[begin];
            if(char.IsWhiteSpace(text[start])){begin++;continue;}
            var low=begin+1;
            var high=Math.Min(begin+8,points.Length);
            while(high<points.Length&&Fits(high))
            {
                low=high;
                high=begin+Math.Min(points.Length-begin,(high-begin)*2);
            }
            while(low<high)
            {
                var middle=low+(high-low+1)/2;
                if(Fits(middle))low=middle;
                else high=middle-1;
            }
            var cut=low;
            if(cut<points.Length)
            {
                var furthestNatural=-1;
                var furthestLegal=-1;
                for(var candidate=cut;candidate>begin;candidate--)
                {
                    var offset=Offset(candidate);
                    var before=offset-1;
                    while(before>start&&char.IsWhiteSpace(text[before]))before--;
                    var after=offset;
                    while(after<text.Length&&char.IsWhiteSpace(text[after]))after++;
                    if(Opening.Contains(text[before])||after<text.Length&&Closing.Contains(text[after]))continue;
                    if(furthestLegal<0)furthestLegal=candidate;
                    var punctuation=Closing.Contains(text[before]);
                    if(punctuation&&before>start&&after<text.Length&&after==offset)
                    {
                        if(text[before]=='’'&&char.IsLetterOrDigit(text[before-1])&&char.IsLetterOrDigit(text[after]))
                            punctuation=false;
                        if(text[before] is '.' or ','&&char.IsDigit(text[before-1])&&char.IsDigit(text[after]))
                            punctuation=false;
                    }
                    var natural=punctuation||boundaries.Contains(offset)||
                        char.IsWhiteSpace(text[offset-1])||char.IsWhiteSpace(text[offset]);
                    if(natural&&furthestNatural<0)furthestNatural=candidate;
                    if(punctuation&&candidate-begin>=(cut-begin)*.72)
                    {
                        furthestNatural=candidate;
                        break;
                    }
                }
                if(furthestNatural>begin)cut=furthestNatural;
                else if(furthestLegal>begin)cut=furthestLegal;
            }
            pages.Add(new(start,text[start..Offset(cut)].TrimEnd()));
            begin=cut;

            bool Fits(int index)=>measure(text[start..Offset(index)].TrimEnd())<=width;
        }
        return [..pages];

        int Offset(int index)=>index<points.Length?points[index]:text.Length;
    }

    internal static int IndexAt(IReadOnlyList<CapsuleLyricPage> pages,double index)
    {
        for(var i=1;i<pages.Count;i++)
            if(index<pages[i].Start)return i-1;
        return pages.Count-1;
    }
}
