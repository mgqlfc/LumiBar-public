using System.Globalization;
using System.Text;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace LumiBar;

// The normal text keeps WinUI's shaping and line wrapping. A clipped colored copy
// reveals the fraction of the current word, using the same native text bounds.
internal sealed class KaraokeLyricLine : Grid
{
    private const int MaxRevealSegments=16;
    private static readonly SolidColorBrush WhiteInk=new(Colors.White);
    private readonly SolidColorBrush _sungInk;
    private readonly bool _usesAccentInk;
    private readonly TextBlock _text;
    private readonly List<(Run Run,bool Chinese)> _runs=[];
    private readonly List<(LyricWord Word,Run[] Runs)> _words=[];
    private readonly List<(TextBlock Text,RectangleGeometry Clip)> _overlays=[];
    private readonly SolidColorBrush _pendingInk=new(),_fallbackInk=new();
    private List<SweepSegment>? _segments;
    private Grid? _shadowHost;
    private SpriteVisual? _shadow;
    private int _completed,_current=-1;
    private double? _position;

    internal KaraokeLyricLine(IReadOnlyList<LyricWord> words,double size,SolidColorBrush? accentInk=null)
    {
        _sungInk=accentInk??WhiteInk;
        _usesAccentInk=accentInk!=null;
        _text=new TextBlock{FontSize=size,TextWrapping=TextWrapping.Wrap};
        if(_usesAccentInk)_text.FontFamily=Typography.Default;
        else _text.FontWeight=Microsoft.UI.Text.FontWeights.SemiBold;
        Children.Add(_text);
        foreach(var word in words)
        {
            var firstRun=_runs.Count;
            var value=new StringBuilder();
            bool? previous=null;
            void AppendRun()
            {
                if(value.Length==0)return;
                var chinese=previous==true;
                var run=new Run{Text=value.ToString()};
                if(!_usesAccentInk)run.FontFamily=Typography.LyricFamily(chinese);
                _text.Inlines.Add(run);
                _runs.Add((run,chinese));
                value.Clear();
            }
            foreach(var rune in word.Text.EnumerateRunes())
            {
                var chinese=Typography.IsChinese(rune);
                if(previous.HasValue&&previous.Value!=chinese)AppendRun();
                previous=chinese;
                value.Append(rune.ToString());
            }
            AppendRun();
            if(double.IsFinite(word.Start)&&double.IsFinite(word.End)&&word.End>word.Start&&_runs.Count>firstRun)
                _words.Add((word,_runs.Skip(firstRun).Select(item=>item.Run).ToArray()));
        }
        _text.SizeChanged+=(_,_)=>InvalidateGeometry();
        ActualThemeChanged+=(_,_)=>{UpdateInk();if(_position.HasValue)SetPosition(_position);};
    }

    internal void ApplyFonts()
    {
        var changed=false;
        if(_usesAccentInk)
        {
            var family=Typography.Default;
            changed=_text.FontFamily.Source!=family.Source;
            if(changed)_text.FontFamily=family;
        }
        else foreach(var (run,chinese) in _runs)
        {
            var family=Typography.LyricFamily(chinese);
            if(run.FontFamily.Source==family.Source)continue;
            run.FontFamily=family;
            changed=true;
        }
        if(!changed)return;
        foreach(var (copy,_) in _overlays)Children.Remove(copy);
        _overlays.Clear();
        InvalidateGeometry();
    }

    internal void SetPosition(double? seconds)
    {
        var wasActive=_position.HasValue;
        _position=seconds;
        if(!seconds.HasValue)
        {
            if(!wasActive)return;
            SetWordInk(_current,null);
            for(var i=0;i<_completed;i++)SetWordInk(i,null);
            _completed=0;
            _current=-1;
            _segments=null;
            _text.ClearValue(TextBlock.ForegroundProperty);
            HideOverlays();
            if(_shadow!=null)_shadow.IsVisible=false;
            return;
        }
        if(!wasActive)
        {
            _text.Foreground=_pendingInk;
            UpdateInk();
        }

        var low=0;
        var high=_words.Count;
        while(low<high)
        {
            var middle=(low+high)/2;
            if(_words[middle].Word.Start<=seconds.Value)low=middle+1;
            else high=middle;
        }
        var current=low-1;
        var completed=low;
        var progress=0d;
        if(current>=0)
        {
            var word=_words[current].Word;
            var end=word.End;
            if(low<_words.Count&&_words[low].Word.Start>word.Start)end=Math.Min(end,_words[low].Word.Start);
            if(seconds.Value<end)
            {
                completed=current;
                progress=Math.Clamp((seconds.Value-word.Start)/(end-word.Start),0,1);
            }
            else current=-1;
        }
        if(_current!=current)
        {
            SetWordInk(_current,null);
            _current=current;
            _segments=null;
        }
        for(var i=completed;i<_completed;i++)SetWordInk(i,null);
        for(var i=_completed;i<completed;i++)SetWordInk(i,_sungInk);
        _completed=completed;
        Sweep(progress);
    }

    private void SetWordInk(int index,Brush? brush)
    {
        if(index<0)return;
        foreach(var run in _words[index].Runs)
        {
            if(brush==null)run.ClearValue(TextElement.ForegroundProperty);
            else if(!ReferenceEquals(run.Foreground,brush))run.Foreground=brush;
        }
    }

    private void InvalidateGeometry()
    {
        _segments=null;
        if(!_position.HasValue)return;
        UpdateShadow();
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low,()=>SetPosition(_position));
    }

    private void UpdateInk()
    {
        _pendingInk.Color=ActualTheme==ElementTheme.Dark
            ?ColorHelper.FromArgb(148,255,255,255):ColorHelper.FromArgb(200,38,38,38);
        UpdateShadow();
    }

    private void UpdateShadow()
    {
        var show=!_usesAccentInk&&_position.HasValue&&ActualTheme!=ElementTheme.Dark&&_text.ActualWidth>0&&_text.ActualHeight>0;
        if(!show)
        {
            if(_shadow!=null)_shadow.IsVisible=false;
            return;
        }

        // The pale glass needs a neutral edge under the white glyphs. Keep the shadow
        // underneath the original line so the revealed glyphs stay pure white.
        if(_shadow==null)
        {
            _shadowHost=new Grid{IsHitTestVisible=false};
            Children.Insert(0,_shadowHost);
            var compositor=ElementCompositionPreview.GetElementVisual(_shadowHost).Compositor;
            var shadow=compositor.CreateDropShadow();
            shadow.Mask=_text.GetAlphaMask();
            shadow.Color=Colors.Black;
            shadow.BlurRadius=3.5f;
            shadow.Opacity=.85f;
            shadow.Offset=new(0,1,0);
            _shadow=compositor.CreateSpriteVisual();
            _shadow.Shadow=shadow;
            ElementCompositionPreview.SetElementChildVisual(_shadowHost,_shadow);
        }
        _shadow.Size=new((float)_text.ActualWidth,(float)_text.ActualHeight);
        _shadow.IsVisible=true;
    }

    private void Sweep(double progress)
    {
        if(_current<0||progress<=0)
        {
            SetWordInk(_current,null);
            HideOverlays();
            return;
        }

        _segments??=Measure(_words[_current].Runs);
        if(_segments is not {Count:>0 and <=MaxRevealSegments} segments)
        {
            // Still progress continuously while WinUI is arranging text, or if
            // a single phrase has an unusually fragmented visual layout.
            var normal=_pendingInk.Color;
            var sung=_sungInk.Color;
            static byte Mix(byte from,byte to,double t)=>(byte)Math.Round(from+(to-from)*t);
            _fallbackInk.Color=ColorHelper.FromArgb(Mix(normal.A,sung.A,progress),Mix(normal.R,sung.R,progress),
                Mix(normal.G,sung.G,progress),Mix(normal.B,sung.B,progress));
            SetWordInk(_current,_fallbackInk);
            HideOverlays();
            return;
        }
        if(ReferenceEquals(_words[_current].Runs[0].Foreground,_fallbackInk))SetWordInk(_current,null);
        var remaining=segments.Sum(segment=>segment.Width)*progress;
        var shown=0;
        foreach(var segment in segments)
        {
            if(remaining<=0)break;
            var width=Math.Min(remaining,segment.Width);
            var edge=segment.From+Math.CopySign(width,segment.To-segment.From);
            var (text,clip)=Overlay(shown++);
            clip.Rect=new Rect(Math.Min(edge,segment.From),segment.Top,width,segment.Height);
            text.Visibility=Visibility.Visible;
            remaining-=width;
        }
        HideOverlays(shown);
    }

    private (TextBlock Text,RectangleGeometry Clip) Overlay(int index)
    {
        if(index<_overlays.Count)return _overlays[index];

        var clip=new RectangleGeometry();
        var block=new TextBlock{FontSize=_text.FontSize,FontWeight=_text.FontWeight,TextWrapping=_text.TextWrapping,
            Foreground=_sungInk,Clip=clip,IsHitTestVisible=false,Visibility=Visibility.Collapsed};
        if(_usesAccentInk)block.FontFamily=_text.FontFamily;
        AutomationProperties.SetAccessibilityView(block,AccessibilityView.Raw);
        foreach(var (run,_) in _runs)
        {
            var copy=new Run{Text=run.Text};
            if(!_usesAccentInk)copy.FontFamily=run.FontFamily;
            block.Inlines.Add(copy);
        }
        Children.Add(block);
        _overlays.Add((block,clip));
        return (block,clip);
    }

    private void HideOverlays(int start=0)
    {
        for(var i=start;i<_overlays.Count;i++)_overlays[i].Text.Visibility=Visibility.Collapsed;
    }

    private List<SweepSegment>? Measure(IReadOnlyList<Run> runs)
    {
        if(!_text.IsLoaded||_text.ActualWidth<=0||_text.ActualHeight<=0)return null;
        var segments=new List<SweepSegment>();
        foreach(var run in runs)
        {
            var start=run.ContentStart.GetCharacterRect(LogicalDirection.Forward);
            var end=run.ContentEnd.GetCharacterRect(LogicalDirection.Backward);
            if(start.IsEmpty||end.IsEmpty)return null;
            if(Math.Abs(start.Y-end.Y)<1)
            {
                AppendSegment(start,end);
                continue;
            }
            // Native wrapping can split a long word or a CJK timed group.
            var boundaries=StringInfo.ParseCombiningCharacters(run.Text);
            var origin=run.ContentStart;
            for(var i=0;i<boundaries.Length;i++)
            {
                var first=origin.GetPositionAtOffset(boundaries[i],LogicalDirection.Forward);
                var last=origin.GetPositionAtOffset(i+1<boundaries.Length?boundaries[i+1]:run.Text.Length,LogicalDirection.Backward);
                if(first!=null&&last!=null)
                    AppendSegment(first.GetCharacterRect(LogicalDirection.Forward),last.GetCharacterRect(LogicalDirection.Backward));
                if(segments.Count>MaxRevealSegments)return segments;
            }
        }
        return segments;

        void AppendSegment(Rect first,Rect last)
        {
            if(first.IsEmpty||last.IsEmpty||Math.Abs(first.Top-last.Top)>=1)return;
            var rtl=first.X>last.X;
            var from=rtl?first.Right:first.Left;
            var to=rtl?last.Left:last.Right;
            var top=Math.Max(0,Math.Min(first.Top,last.Top));
            var bottom=Math.Min(_text.ActualHeight,Math.Max(first.Bottom,last.Bottom));
            if(Math.Abs(to-from)<.01||bottom<=top)return;
            var segment=new SweepSegment(from,to,top,bottom-top);
            if(segments.Count>0)
            {
                var previous=segments[^1];
                if(Math.Abs(previous.Top-segment.Top)<1&&Math.Abs(previous.To-segment.From)<1&&
                    Math.Sign(previous.To-previous.From)==Math.Sign(segment.To-segment.From))
                {
                    segments[^1]=previous with{To=segment.To,Height=Math.Max(previous.Height,segment.Height)};
                    return;
                }
            }
            segments.Add(segment);
        }
    }

    private readonly record struct SweepSegment(double From,double To,double Top,double Height)
    {
        internal double Width=>Math.Abs(To-From);
    }
}

