using System.Diagnostics;
using Microsoft.UI.Xaml.Media;

namespace LumiBar;

// Update the native client and all XAML layers on the same UI frame. Keeping
// a physical pixel rectangle also keeps the two windows in the same rounding space.
internal sealed class CapsuleMotion : IDisposable
{
    private sealed class Move
    {
        internal ScreenRect Current,From,Target;
        internal double Scale;
        internal long Started;
        internal bool Active;
    }

    private readonly Dictionary<CapsuleWindow,Move> _moves=[];
    private bool _rendering;

    internal void Target(CapsuleWindow window,ScreenRect target,double scale,bool animate,bool followVertical,long started)
    {
        if(!_moves.TryGetValue(window,out var move))
        {
            _moves.Add(window,new(){Current=target,From=target,Target=target,Scale=scale});
            window.SetPixelExtent(target.Right-target.Left,target.Bottom-target.Top,scale);
            Native.Place(window,target.Left,target.Top,target.Right-target.Left,target.Bottom-target.Top);
            return;
        }

        var sameScale=move.Scale==scale;
        if(followVertical&&sameScale&&target.Top!=move.Current.Top)
        {
            // An auto-hide taskbar supplies its own vertical animation.
            var current=move.Current;
            Apply(window,move,current with{Top=target.Top,Bottom=target.Top+current.Bottom-current.Top});
            var origin=move.From;
            move.From=origin with{Top=target.Top,Bottom=target.Top+origin.Bottom-origin.Top};
            var previous=move.Target;
            move.Target=previous with{Top=target.Top,Bottom=target.Top+previous.Bottom-previous.Top};
        }

        if(sameScale&&move.Target==target&&(animate||!move.Active))return;
        move.From=move.Current;
        move.Target=target;
        move.Started=started;
        move.Scale=scale;
        move.Active=animate&&sameScale&&move.Current!=target&&
            Math.Abs(move.Current.Left-target.Left)<600*scale&&Math.Abs(move.Current.Top-target.Top)<150*scale&&
            move.Current.Bottom-move.Current.Top==target.Bottom-target.Top;
        if(!move.Active)
        {
            Apply(window,move,target,!sameScale);
            StopWhenIdle();
        }
        else if(!_rendering)
        {
            CompositionTarget.Rendering+=Render;
            _rendering=true;
        }
    }

    private void Render(object? sender,object args)
    {
        var now=Stopwatch.GetTimestamp();
        foreach(var (window,move) in _moves)
        {
            if(!move.Active)continue;
            var progress=Math.Clamp(Stopwatch.GetElapsedTime(move.Started,now).TotalMilliseconds/220,0,1);
            var ease=1-Math.Pow(1-progress,3);
            var origin=move.From;
            var target=move.Target;
            var frame=new ScreenRect(Interpolate(origin.Left,target.Left,ease),Interpolate(origin.Top,target.Top,ease),
                Interpolate(origin.Right,target.Right,ease),Interpolate(origin.Bottom,target.Bottom,ease));
            Apply(window,move,frame);
            move.Active=progress<1;
        }
        StopWhenIdle();
    }

    internal static int Interpolate(int start,int end,double ease)=>(int)Math.Round(start+(end-start)*ease,MidpointRounding.AwayFromZero);

    private static void Apply(CapsuleWindow window,Move move,ScreenRect frame,bool dpiChanged=false)
    {
        if(!dpiChanged&&frame==move.Current)return;
        var width=frame.Right-frame.Left;
        var height=frame.Bottom-frame.Top;
        window.SetPixelExtent(width,height,move.Scale);
        var hwnd=WinRT.Interop.WindowNative.GetWindowHandle(window);
        Native.SetWindowPos(hwnd,0,frame.Left,frame.Top,width,height,0x10|0x4);
        move.Current=frame;
    }

    private void StopWhenIdle()
    {
        if(!_rendering||_moves.Values.Any(move=>move.Active))return;
        CompositionTarget.Rendering-=Render;
        _rendering=false;
    }

    internal void Forget(CapsuleWindow window)
    {
        _moves.Remove(window);
        StopWhenIdle();
    }

    public void Dispose()
    {
        _moves.Clear();
        StopWhenIdle();
    }
}
