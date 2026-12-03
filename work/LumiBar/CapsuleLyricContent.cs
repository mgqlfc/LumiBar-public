using System.Diagnostics;
using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace LumiBar;

internal sealed class CapsuleLyricContent : Grid
{
    private static readonly TimeSpan LineFadeDuration=TimeSpan.FromMilliseconds(150);
    private readonly SolidColorBrush _sung=new(),_pending=new(),_translated=new(),_dotInk=new();
    private readonly LyricPair _first,_second;
    private LyricPair _current;
    private LyricPair? _outgoing;
    private CompositionScopedBatch? _fade;
    private string? _trackKey;
    private long _fadeStarted;
    private (Color Primary,Color Secondary,bool Dark)? _lastPalette;

    internal CapsuleLyricContent(double originalSize,double secondarySize)
    {
        _first=new(this,originalSize,secondarySize);
        _second=new(this,originalSize,secondarySize){Visibility=Visibility.Collapsed};
        _current=_first;
        Children.Add(_first);
        Children.Add(_second);
        Unloaded+=(_,_)=>FinishFade();
    }

    internal void Render(CapsuleLyricFrame frame,Track track,bool animate)
    {
        UpdatePalette(track);
        var sameTrack=string.Equals(_trackKey,track.Key,StringComparison.Ordinal);
        _trackKey=track.Key;
        if(!sameTrack||!animate)
        {
            if(_outgoing!=null)FinishFade();
        }
        else if(_current.Line>=0&&_current.Line!=frame.Index)
        {
            CrossFade(frame);
            return;
        }
        _current.Render(frame);
    }

    private void CrossFade(CapsuleLyricFrame frame)
    {
        var previous=_current;
        var next=ReferenceEquals(previous,_first)?_second:_first;
        var reversing=ReferenceEquals(next,_outgoing)&&next.Line==frame.Index&&next.Original==frame.Original;
        if(!reversing&&_outgoing!=null&&Stopwatch.GetElapsedTime(_fadeStarted)<LineFadeDuration/2)
        {
            // When scrubbing again before the new pair has come into view,
            // retain the older, still more legible pair as the outgoing layer.
            next=previous;
            previous=_outgoing;
        }

        var cancelled=_fade;
        _fade=null;
        cancelled?.Dispose();
        _outgoing=previous;
        _current=next;
        _fadeStarted=Stopwatch.GetTimestamp();
        next.Render(frame);
        next.SetActive(true);
        previous.SetAccessible(false);
        next.SetAccessible(true);
        Canvas.SetZIndex(previous,0);
        Canvas.SetZIndex(next,1);
        if(!reversing)Ui.Fade(next,0,false);
        next.Visibility=Visibility.Visible;

        var incoming=ElementCompositionPreview.GetElementVisual(next);
        var outgoing=ElementCompositionPreview.GetElementVisual(previous);
        var compositor=incoming.Compositor;
        var batch=_fade=compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
        batch.Completed+=(_,_)=>
        {
            if(ReferenceEquals(_fade,batch))FinishFade();
        };
        try
        {
            Fade(outgoing,0);
            Fade(incoming,1);
        }
        finally{batch.End();}

        void Fade(Visual layer,float target)
        {
            using var animation=compositor.CreateScalarKeyFrameAnimation();
            animation.Duration=LineFadeDuration;
            animation.StopBehavior=AnimationStopBehavior.LeaveCurrentValue;
            animation.InsertKeyFrame(1,target,compositor.CreateLinearEasingFunction());
            layer.StartAnimation("Opacity",animation);
        }
    }

    private void FinishFade()
    {
        var batch=_fade;
        _fade=null;
        batch?.Dispose();
        if(_outgoing is not {} outgoing)return;
        _outgoing=null;
        Ui.Fade(_current,1,false);
        Ui.Fade(outgoing,0,false);
        outgoing.Visibility=Visibility.Collapsed;
        outgoing.SetActive(false);
    }

    internal void SetActive(bool active)
    {
        if(!active){FinishFade();_trackKey=null;}
        _current.SetActive(active);
    }

    internal void SetReserved(double reserved,bool animate)
    {
        _first.SetReserved(reserved,animate);
        _second.SetReserved(reserved,animate);
    }

    internal void RefreshLayout()
    {
        _first.RefreshLayout();
        _second.RefreshLayout();
    }

    private sealed class LyricPair : StackPanel
    {
        private readonly CapsuleLyricContent _owner;
        private readonly TextBlock _original,_secondary;
        private readonly MarqueeTitle _originalMarquee,_secondaryMarquee;
        private readonly LyricCountdownView _countdown;

        internal int Line{get;private set;}=-1;
        internal string Original=>_original.Text;

        internal LyricPair(CapsuleLyricContent owner,double originalSize,double secondarySize)
        {
            _owner=owner;Tag="capsule-lyric-pair";
            _original=Ui.Text("",originalSize);
            _original.FontWeight=Microsoft.UI.Text.FontWeights.SemiBold;
            _original.TextWrapping=TextWrapping.NoWrap;_original.Foreground=owner._pending;_original.Tag="capsule-original";
            var sweep=Ui.Text("",originalSize);
            sweep.FontWeight=_original.FontWeight;sweep.TextWrapping=TextWrapping.NoWrap;sweep.Foreground=owner._sung;
            _originalMarquee=new(_original,sweep);
            _countdown=new(false,owner._dotInk)
            {
                Tag="capsule-countdown",Visibility=Visibility.Collapsed,Height=12,
                VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,0,0)
            };
            var first=new Grid();
            first.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
            first.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});
            first.Children.Add(_countdown);
            Grid.SetColumn(_originalMarquee,1);first.Children.Add(_originalMarquee);
            Children.Add(first);

            _secondary=Ui.Text("",secondarySize);
            _secondary.Tag="capsule-secondary";_secondary.TextWrapping=TextWrapping.NoWrap;
            _secondary.Foreground=owner._pending;
            _secondaryMarquee=new(_secondary);
            Children.Add(_secondaryMarquee);
        }

        internal void Render(CapsuleLyricFrame frame)
        {
            Line=frame.Index;
            if(_original.Text!=frame.Original)_original.Text=frame.Original;
            if(_secondary.Text!=frame.Secondary)_secondary.Text=frame.Secondary;
            var secondInk=frame.IsTranslation?_owner._translated:_owner._pending;
            if(!ReferenceEquals(_secondary.Foreground,secondInk))_secondary.Foreground=secondInk;
            var waiting=frame.Countdown.HasValue;
            _originalMarquee.SetScrollPaused(waiting);
            _secondaryMarquee.SetScrollPaused(waiting);
            var dots=waiting?Visibility.Visible:Visibility.Collapsed;
            if(_countdown.Visibility!=dots)_countdown.Visibility=dots;
            if(frame.Countdown is {} progress)
            {
                var label=frame.IsIntro?"前奏倒计时":"间奏倒计时";
                if(Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(_countdown)!=label)
                    Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_countdown,label);
                _countdown.SetProgress(progress);
            }
            if(frame.Sweep is {} sweep)
            {
                if(!ReferenceEquals(_original.Foreground,_owner._pending))_original.Foreground=_owner._pending;
                _originalMarquee.SetKaraoke(sweep.Start,sweep.End,sweep.Fraction,follow:!waiting);
            }
            else
            {
                if(!ReferenceEquals(_original.Foreground,_owner._sung))_original.Foreground=_owner._sung;
                _originalMarquee.ClearKaraoke();
            }
        }

        internal void SetActive(bool active)
        {
            _originalMarquee.SetActive(active);_secondaryMarquee.SetActive(active);
        }

        internal void SetAccessible(bool accessible)
        {
            var view=accessible?AccessibilityView.Content:AccessibilityView.Raw;
            AutomationProperties.SetAccessibilityView(_original,view);
            AutomationProperties.SetAccessibilityView(_secondary,view);
            AutomationProperties.SetAccessibilityView(_countdown,view);
        }

        internal void SetReserved(double reserved,bool animate)
        {
            _originalMarquee.SetReserved(reserved,animate);_secondaryMarquee.SetReserved(reserved,animate);
        }

        internal void RefreshLayout()
        {
            _originalMarquee.SetEnabled(true);_secondaryMarquee.SetEnabled(true);
        }
    }

    private void UpdatePalette(Track track)
    {
        var primary=track.Accent;
        var secondary=track.SecondaryAccent??Color.FromArgb(255,166,148,221);
        var dark=ActualTheme==ElementTheme.Dark;
        if(_lastPalette==(primary,secondary,dark))return;
        _lastPalette=(primary,secondary,dark);
        var neutral=dark?Colors.White:Color.FromArgb(255,18,28,41);
        _sung.Color=Ink(primary,neutral,dark?.92:.94,dark?238:0);
        _dotInk.Color=Ink(primary,neutral,dark?.78:.81,dark?218:0);
        // Keep the next line and unsung glyphs on the same opaque ink, with
        // a small contrast step between them and the sung part of the line.
        _pending.Color=Ink(primary,neutral,dark?.58:.74,dark?182:0);
        _translated.Color=Ink(secondary,neutral,dark?.79:.82,dark?200:0);
    }

    private static Color Ink(Color sample,Color neutral,double neutralShare,double minimumBrightness)
    {
        var color=Blend(sample,neutral,neutralShare);
        // Saturated blue and red can still look dark after the first tint.
        var brightness=.2126*color.R+.7152*color.G+.0722*color.B;
        return brightness<minimumBrightness
            ?Blend(color,neutral,(minimumBrightness-brightness)/(255-brightness))
            :color;
    }

    private static Color Blend(Color first,Color next,double fraction)
    {
        byte Channel(byte from,byte to)=>(byte)Math.Round(from+(to-from)*fraction);
        return Color.FromArgb(255,Channel(first.R,next.R),Channel(first.G,next.G),Channel(first.B,next.B));
    }
}
