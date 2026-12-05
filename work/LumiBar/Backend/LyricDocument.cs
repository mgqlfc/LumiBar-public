using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace LumiBar;

internal static class LyricDocument
{
    internal const int MaxLines=2000;
    internal const string UntimedWordRole="x-lumibar-untimed";

    internal static string NormalizeNewlines(string text)=>text.Replace("\r\n","\n").Replace('\r','\n');

    internal static List<LyricLine> Parse(string text,bool ttml)
    {
        text=ValidateInput(text);
        var lines=ttml?TimedLyrics.ParseTtml(text,MaxLines+1):Lrc.Parse(text);
        if(lines.Count==0)throw new InvalidDataException(ttml?"找不到有效的 TTML 时间标签。":"找不到有效的 LRC 时间标签。");
        CheckLineCount(lines.Count);
        return lines;
    }

    internal static List<LyricLine> ParsePlain(string text,IReadOnlyList<LyricLine>? previous=null)
    {
        var originals=ValidateInput(text).Split('\n').Where(line=>!string.IsNullOrWhiteSpace(line)).ToArray();
        CheckLineCount(originals.Length);
        if(previous is not {Count:>0})return originals.Select(line=>new LyricLine(double.PositiveInfinity,line)).ToList();

        var oldUnique=previous.GroupBy(line=>line.Text,StringComparer.Ordinal)
            .Where(group=>group.Count()==1).ToDictionary(group=>group.Key,group=>group.Single(),StringComparer.Ordinal);
        var newUnique=originals.GroupBy(line=>line,StringComparer.Ordinal)
            .Where(group=>group.Count()==1).Select(group=>group.Key).ToHashSet(StringComparer.Ordinal);
        var lines=new List<LyricLine>(originals.Length);
        for(var index=0;index<originals.Length;index++)
        {
            var original=originals[index];
            var prior=index<previous.Count&&previous[index].Text==original?previous[index]:null;
            if(prior==null&&newUnique.Contains(original))oldUnique.TryGetValue(original,out prior);
            lines.Add(new(double.PositiveInfinity,original,Translation:prior?.Translation,TranslationSource:prior?.TranslationSource));
        }
        return lines;
    }

    private static string ValidateInput(string text)
    {
        if(string.IsNullOrWhiteSpace(text))throw new InvalidDataException("歌词是空的。");
        if(Encoding.UTF8.GetByteCount(text)>1024*1024)throw new InvalidDataException("歌词文件超过 1 MB。");
        return NormalizeNewlines(text);
    }

    private static void CheckLineCount(int count)
    {
        if(count>MaxLines)throw new InvalidDataException($"歌词最多支持 {MaxLines} 行。");
    }

    internal static string Export(IReadOnlyList<LyricLine> lines,bool ttml)
    {
        if(lines.Count==0)throw new InvalidDataException("这首歌还没有歌词。");
        if(lines.Any(line=>double.IsFinite(line.Seconds))&&lines.Any(line=>!double.IsFinite(line.Seconds)))
            throw new InvalidDataException("歌词同时含有定时和不定时的行，请先为所有行设置时间，或移除同步时间后导出。");
        return ttml?ExportTtml(lines):ExportLrc(lines);
    }

    internal static bool TryReadEditorTime(string value,out double seconds)
    {
        var text=value.Trim();
        if(text.Contains(':'))
        {
            var parts=text.Split(':');
            seconds=0;
            if(parts.Length is <2 or >3)return false;
            for(var index=0;index<parts.Length;index++)
            {
                if(!double.TryParse(parts[index],NumberStyles.Float,CultureInfo.InvariantCulture,out var number)||!double.IsFinite(number)||number<0||
                    index>0&&number>=60||index<parts.Length-1&&number!=Math.Truncate(number))return false;
                seconds=seconds*60+number;
            }
            return double.IsFinite(seconds)&&seconds<=86400;
        }
        return (double.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out seconds)||
            double.TryParse(text,NumberStyles.Float,CultureInfo.CurrentCulture,out seconds))&&double.IsFinite(seconds)&&seconds is >=0 and <=86400;
    }

    private static string ExportLrc(IReadOnlyList<LyricLine> lines)
    {
        if(!lines.Any(line=>double.IsFinite(line.Seconds)))return string.Join(Environment.NewLine,lines.Select(line=>line.Text));
        var builder=new StringBuilder();
        foreach(var line in lines.Where(line=>double.IsFinite(line.Seconds)&&line.Seconds>=0))
        {
            var time=TimeSpan.FromMilliseconds(Math.Round(line.Seconds*1000));
            var tag=FormattableString.Invariant($"[{(int)time.TotalMinutes:00}:{time.Seconds:00}.{time.Milliseconds:000}]");
            foreach(var phrase in line.Text.Split('\n'))builder.Append(tag).AppendLine(phrase.TrimEnd('\r'));
        }
        return builder.ToString();
    }

    private static string ExportTtml(IReadOnlyList<LyricLine> lines)
    {
        XNamespace tt="http://www.w3.org/ns/ttml",ttm="http://www.w3.org/ns/ttml#metadata";
        var div=new XElement(tt+"div");
        foreach(var line in lines.Where(line=>double.IsFinite(line.Seconds)&&line.Seconds>=0))
        {
            var start=EditableStart(line);
            var paragraph=new XElement(tt+"p",new XAttribute("begin",Seconds(start)));
            var end=new[]{line.ParagraphEnd,line.VocalEnd}.Where(value=>value is {} n&&double.IsFinite(n)).Select(value=>value!.Value).DefaultIfEmpty(double.NaN).Max();
            if(end is {} endpoint&&double.IsFinite(endpoint)&&endpoint>start)paragraph.SetAttributeValue("end",Seconds(endpoint));
            if(line.Words is {Count:>0} words)
            {
                foreach(var word in words)
                    if(IsTimed(word))
                        paragraph.Add(new XElement(tt+"span",new XAttribute("begin",Seconds(word.Start-start)),
                            new XAttribute("end",Seconds(word.End-start)),XmlText(word.Text)));
                    else paragraph.Add(new XElement(tt+"span",new XAttribute(ttm+"role",UntimedWordRole),XmlText(word.Text)));
            }
            else paragraph.Add(new XText(XmlText(line.Text)));
            if(!string.IsNullOrWhiteSpace(line.Translation))
                paragraph.Add(new XElement(tt+"span",new XAttribute(ttm+"role","x-translation"),XmlText(line.Translation)));
            div.Add(new XText("\n      "),paragraph);
        }
        if(!div.HasElements)throw new InvalidDataException("没有同步时间，无法导出 TTML。");
        div.Add(new XText("\n    "));
        var body=new XElement(tt+"body",new XText("\n    "),div,new XText("\n  "));
        return new XElement(tt+"tt",new XAttribute(XNamespace.Xmlns+"ttm",ttm),new XText("\n  "),body,new XText("\n")).ToString(SaveOptions.DisableFormatting);
    }

    private static string Seconds(double value)=>Math.Max(0,value).ToString("0.#########",CultureInfo.InvariantCulture)+"s";

    private static bool IsTimed(LyricWord word)=>double.IsFinite(word.Start)&&double.IsFinite(word.End)&&
        word.Start>=0&&word.End>word.Start;

    internal static double EditableStart(LyricLine line)=>line.Words?
        .Where(IsTimed).Select(word=>word.Start).Append(line.Seconds).Min()??line.Seconds;

    internal static string EditableWords(LyricLine line)
    {
        if(line.Words is not {Count:>0} words)return "";
        var start=EditableStart(line);
        return string.Join("\n",words.Select(word=>IsTimed(word)?
            FormattableString.Invariant($"{word.Start-start:0.#########} | {word.End-start:0.#########} |")+EditorWordText(word.Text):
            "||"+EditorWordText(word.Text)));
    }

    private static string EditorWordText(string text)=>NormalizeNewlines(text).Replace('\n',' ');

    private static string XmlText(string value)
    {
        var result=new StringBuilder(value.Length);
        foreach(var rune in value.EnumerateRunes())
            if(!rune.IsBmp||XmlConvert.IsXmlChar((char)rune.Value))result.Append(rune.ToString());
        return result.ToString();
    }

    internal static List<LyricLine> EnsureLineIds(IEnumerable<LyricLine> lines)
    {
        var seen=new HashSet<string>(StringComparer.Ordinal);
        return lines.Select(line=>
        {
            var identity=line.LineId;
            if(identity!=null&&Guid.TryParseExact(identity,"N",out _)&&seen.Add(identity))return line;
            do{identity=Guid.NewGuid().ToString("N");}while(!seen.Add(identity));
            return line with{LineId=identity};
        }).ToList();
    }

    internal static void RecoverUnambiguousLineIds(IList<LyricLine> lines,IEnumerable<LyricLine> previous)
    {
        static (double Time,string Text) Anchor(LyricLine line)=>
            (Math.Round(EditableStart(line),6),NormalizeNewlines(line.Text));
        var old=previous.GroupBy(Anchor).Where(group=>group.Count()==1)
            .ToDictionary(group=>group.Key,group=>group.Single().LineId);
        var duplicates=lines.GroupBy(Anchor).Where(group=>group.Count()>1).Select(group=>group.Key).ToHashSet();
        for(var index=0;index<lines.Count;index++)
        {
            var line=lines[index];
            var key=Anchor(line);
            if(line.LineId==null&&!duplicates.Contains(key)&&old.TryGetValue(key,out var identity)&&identity!=null)
                lines[index]=line with{LineId=identity};
        }
    }

    internal static LyricLine EditedLine(double start,string text,string translation,string words,LyricLine? previous=null)
    {
        if(!double.IsFinite(start)||start is <0 or >86400)throw new InvalidDataException("请输入有效的入唱时间。");
        var normalizedText=NormalizeNewlines(text);
        if(normalizedText.Contains('\n')&&normalizedText!=NormalizeNewlines(previous?.Text??""))
            throw new InvalidDataException("每行请填写一句原文。需要换行时请使用「新增一行」，或在源码中粘贴多行歌词。");
        // The compact word editor cannot spell a literal line break inside one
        // segment. Moving an unchanged legacy line must retain those exact words.
        if(previous?.Words is {Count:>0} previousWords&&previousWords.Any(word=>word.Text.Contains('\r')||word.Text.Contains('\n'))&&
            normalizedText==NormalizeNewlines(previous.Text)&&NormalizeNewlines(words)==NormalizeNewlines(EditableWords(previous)))
        {
            var delta=start-EditableStart(previous);
            double Move(double value)=>double.IsFinite(value)?value+delta:value;
            var moved=previousWords.Select(word=>word with{Start=Move(word.Start),End=Move(word.End)}).ToArray();
            if(moved.Where(IsTimed).Any(word=>word.Start<0||word.End>86400))throw new InvalidDataException("逐字时间超出有效范围。");
            var legacyTranslation=string.IsNullOrWhiteSpace(translation)?null:translation;
            return previous with{Seconds=start,Words=moved,VocalEnd=previous.VocalEnd is {} vocal?Move(vocal):null,
                ParagraphEnd=previous.ParagraphEnd is {} end?Move(end):null,Translation=legacyTranslation,
                TranslationSource=previous.Translation==legacyTranslation?previous.TranslationSource:null};
        }
        var segments=new List<LyricWord>();
        var latestStart=double.NegativeInfinity;
        foreach(var row in NormalizeNewlines(words).Split('\n'))
        {
            if(string.IsNullOrWhiteSpace(row))continue;
            var parts=row.Split('|',3);
            if(parts.Length==3&&string.IsNullOrWhiteSpace(parts[0])&&string.IsNullOrWhiteSpace(parts[1])&&parts[2].Length>0)
            {
                segments.Add(new LyricWord(double.NaN,double.NaN,parts[2]));
                continue;
            }
            if(parts.Length!=3||!double.TryParse(parts[0],NumberStyles.Float,CultureInfo.InvariantCulture,out var begin)||
                !double.TryParse(parts[1],NumberStyles.Float,CultureInfo.InvariantCulture,out var end)||
                !double.IsFinite(begin)||!double.IsFinite(end)||begin<0||end<=begin||start+end>86400||parts[2].Length==0||
                start+begin<latestStart)
                throw new InvalidDataException("逐字时间需按顺序，结束晚于开始。请检查使用 | 分隔的时间和文字。");
            latestStart=start+begin;
            segments.Add(new LyricWord(start+begin,start+end,parts[2]));
        }
        if(segments.Any(segment=>segment.Text.Contains('\n')||segment.Text.Contains('\r')))
            throw new InvalidDataException("逐字片段请保留在同一句内；需要换行时请新增歌词行。");
        var unchangedOriginal=previous!=null&&normalizedText==NormalizeNewlines(previous.Text);
        var legacyWords=previous?.Words;
        var hasLegacyWordBreaks=legacyWords?.Any(word=>word.Text.Contains('\r')||word.Text.Contains('\n'))==true;
        if(unchangedOriginal&&hasLegacyWordBreaks&&segments.Count>0)
        {
            if(segments.Count!=legacyWords!.Count||segments.Where((segment,index)=>segment.Text!=EditorWordText(legacyWords[index].Text)).Any())
                throw new InvalidDataException("这一句的逐字片段含有换行。请保留片段文字再调整时间，或在源码里修改。");
            // The row editor displays one segment per row. Restore exact legacy
            // text only when every segment still aligns, even if its time changed.
            for(var index=0;index<segments.Count;index++)segments[index]=segments[index] with{Text=legacyWords[index].Text};
        }
        var timed=segments.Where(IsTimed).ToArray();
        if(segments.Count>0)
        {
            var segmentText=string.Concat(segments.Select(segment=>segment.Text));
            if(unchangedOriginal&&(hasLegacyWordBreaks||normalizedText.Contains('\n'))&&
                NormalizeNewlines(segmentText)!=normalizedText)
                throw new InvalidDataException("逐字片段无法对应原文中的换行，请在源码里编辑，或先清空逐字片段。");
            var originalChanged=previous==null?!string.IsNullOrWhiteSpace(text):
                NormalizeNewlines(text)!=NormalizeNewlines(previous.Text);
            if(originalChanged&&NormalizeNewlines(text)!=NormalizeNewlines(segmentText))
                throw new InvalidDataException("原文与逐字片段不同。请修改逐字片段中的文字，或清空逐字片段后修改原文。");
            text=unchangedOriginal&&hasLegacyWordBreaks?previous!.Text:segmentText;
        }
        if(string.IsNullOrWhiteSpace(text))throw new InvalidDataException("请输入该行歌词。");
        var translated=string.IsNullOrWhiteSpace(translation)?null:translation;
        double? vocalEnd=timed.Length==0?null:timed.Max(segment=>segment.End);
        double? paragraphEnd=null;
        if(previous?.ParagraphEnd is {} previousEnd&&double.IsFinite(previousEnd))
        {
            var length=previousEnd-EditableStart(previous);
            var moved=Math.Max(start+length,vocalEnd??start);
            if(length>0&&moved<=86400)paragraphEnd=moved;
        }
        var translationSource=previous?.Translation==translated?previous?.TranslationSource:null;
        return new(start,text,timed.Length==0?null:segments,vocalEnd,translated,translationSource,paragraphEnd);
    }
}
