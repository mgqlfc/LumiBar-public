using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace LumiBar;

internal sealed class WeatherBodyStage : Grid
{
    private readonly RectangleGeometry _clip=new();
    private FrameworkElement? _active,_visible;
    private CompositionScopedBatch? _batch;
    private long _revision;

    internal WeatherBodyStage()
    {
        SizeChanged+=(_,_)=>UpdateClip();
    }

    internal bool IsCurrent(FrameworkElement body)=>ReferenceEquals(_active,body);

    internal void Show(FrameworkElement body,bool animate,int direction)
    {
        var previous=_visible;
        var revision=++_revision;
        _batch?.Dispose();_batch=null;
        _active=body;
        if(!animate||previous==null)
        {
            Stop(clearAll:true);
            _active=_visible=body;
            Children.Add(body);
            return;
        }

        MinHeight=Math.Max(MinHeight,previous.ActualHeight);
        Clip=_clip;UpdateClip();
        KeepOnly(previous);
        previous.IsHitTestVisible=false;
        var shift=direction==0?1:direction;
        Reset(body,new(shift*56f,0,0),0);

        void Begin(object sender,RoutedEventArgs args)
        {
            body.Loaded-=Begin;
            if(revision!=_revision)return;
            _visible=body;
            // WinUI only exposes Translation after explicit opt-in. The first
            // outgoing card may have entered without an animation.
            ElementCompositionPreview.SetIsTranslationEnabled(previous,true);
            var incoming=Reset(body,new(shift*56f,0,0),0);
            var outgoing=ElementCompositionPreview.GetElementVisual(previous);
            var compositor=incoming.Compositor;
            var ease=compositor.CreateCubicBezierEasingFunction(new(.22f,1f),new(.36f,1f));
            var batch=_batch=compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            batch.Completed+=(_,_)=>
            {
                if(ReferenceEquals(_batch,batch)){_batch=null;batch.Dispose();}
                if(revision==_revision)Stop(clearAll:false);
            };
            try
            {
                Move(outgoing,-shift*44f,250);
                Fade(outgoing,0,180);
                Move(incoming,0,250);
                Fade(incoming,1,250);
            }
            catch(Exception ex){App.Log("weather-card-slide",ex);}
            finally{batch.End();}

            void Move(Visual visual,float x,int duration)
            {
                var animation=compositor.CreateVector3KeyFrameAnimation();
                animation.InsertKeyFrame(1,new(x,0,0),ease);
                animation.Duration=TimeSpan.FromMilliseconds(duration);
                visual.StartAnimation("Translation",animation);
            }
            void Fade(Visual visual,float opacity,int duration)
            {
                var animation=compositor.CreateScalarKeyFrameAnimation();
                animation.InsertKeyFrame(1,opacity,ease);
                animation.Duration=TimeSpan.FromMilliseconds(duration);
                visual.StartAnimation("Opacity",animation);
            }
        }
        body.Loaded+=Begin;
        Children.Add(body);
        _=Watchdog(revision);
    }

    internal void Stop(bool clearAll)
    {
        ++_revision;
        _batch?.Dispose();_batch=null;
        Clip=null;MinHeight=0;
        if(clearAll)_active=null;
        KeepOnly(_active);
        _visible=_active;
        if(_active is {} current)
        {
            Reset(current,Vector3.Zero,1);
            current.IsHitTestVisible=true;
        }
    }

    private async Task Watchdog(long revision)
    {
        await Task.Delay(500);
        if(revision==_revision)Stop(clearAll:false);
    }

    private void KeepOnly(FrameworkElement? keep)
    {
        for(var i=Children.Count-1;i>=0;i--)
        {
            if(ReferenceEquals(Children[i],keep))continue;
            Reset(Children[i],Vector3.Zero,1);
            Children.RemoveAt(i);
        }
    }

    private void UpdateClip()=>_clip.Rect=new Rect(0,0,Math.Max(0,ActualWidth),Math.Max(0,Math.Max(ActualHeight,MinHeight)));

    private static Visual Reset(UIElement element,Vector3 offset,float opacity)
    {
        ElementCompositionPreview.SetIsTranslationEnabled(element,true);
        var visual=ElementCompositionPreview.GetElementVisual(element);
        visual.StopAnimation("Translation");visual.StopAnimation("Opacity");
        visual.Properties.InsertVector3("Translation",offset);visual.Opacity=opacity;
        return visual;
    }
}
