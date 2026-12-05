using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;

namespace LumiBar;
/// <summary>Move HWNDs independently of network/UI timers. DwmFlush paces active frames; idle waits consume no CPU.</summary>
internal sealed class WindowMotion : IDisposable
{
    [DllImport("dwmapi.dll")]private static extern int DwmFlush();
    private sealed class State{public nint Handle;public double FromX,FromY,X,Y,FromWidth,FromHeight,CurrentWidth,CurrentHeight;public int ToX,ToY,Width,Height;public long Start;public bool Active,Resize;}
    private readonly Dictionary<nint,State> _states=[];private readonly object _gate=new();private readonly AutoResetEvent _wake=new(false);private readonly Thread _thread;private volatile bool _stop;
    public WindowMotion(){_thread=new Thread(Run){IsBackground=true,Name="LumiBar window motion"};_thread.Start();}
    internal void Target(Window window,int x,int y,int width,int height,bool animate,bool followVertical=false)
    {
        var hwnd=WinRT.Interop.WindowNative.GetWindowHandle(window);lock(_gate){
            if(_stop)return;
            if(!_states.TryGetValue(hwnd,out var state)){state=new(){Handle=hwnd,X=x,Y=y,FromX=x,FromY=y,ToX=x,ToY=y,Width=width,Height=height,CurrentWidth=width,CurrentHeight=height,FromWidth=width,FromHeight=height,Resize=window is not CapsuleWindow};_states.Add(hwnd,state);Native.Place(window,x,y,width,height);if(window is CapsuleWindow)Native.RoundCapsule(window,width,height);return;}
            if(followVertical&&state.ToX==x&&state.Width==width&&state.Height==height){
                var moved=state.Y!=y;
                state.Y=state.FromY=state.ToY=y;
                if(Math.Abs(state.X-x)<.5)state.Active=false;
                if(moved)Native.SetWindowPos(hwnd,0,(int)Math.Round(state.X),y,0,0,0x10|0x4|0x1);
                if(!window.Visible)Native.Show(window);return;
            }
            if(state.ToX==x&&state.ToY==y&&state.Width==width&&state.Height==height){if(!window.Visible)Native.Show(window);return;}
            state.FromX=state.X;state.FromY=followVertical?y:state.Y;state.Y=state.FromY;state.FromWidth=state.CurrentWidth;state.FromHeight=state.CurrentHeight;state.ToX=x;state.ToY=y;state.Width=width;state.Height=height;state.Start=Stopwatch.GetTimestamp();
            state.Active=animate&&Math.Abs(state.X-x)<600&&Math.Abs(state.Y-y)<(state.Resize?800:150);
            if(!state.Active){state.X=x;state.Y=y;state.CurrentWidth=width;state.CurrentHeight=height;Native.Place(window,x,y,width,height);}else{Native.Show(window);_wake.Set();}
        }
    }
    private void Run()
    {
        long logAfter=0;
        try
        {
            while(!_stop)
            {
                try{MoveFrame();}
                catch(Exception ex)
                {
                    var now=Environment.TickCount64;
                    if(!_stop&&now>=logAfter)
                    {
                        App.Log("window-motion",ex);
                        logAfter=now+5000;
                    }
                    _wake.WaitOne(50);
                }
            }
        }
        finally{lock(_gate)_wake.Dispose();}
    }
    private void MoveFrame()
    {
        bool active;
        lock(_gate)active=_states.Values.Any(s=>s.Active);
        if(!active){_wake.WaitOne();return;}
        if(DwmFlush()!=0)Thread.Sleep(8);
        lock(_gate)
        {
            if(_stop)return;
            foreach(var s in _states.Values.Where(s=>s.Active))
            {
                var elapsed=Stopwatch.GetElapsedTime(s.Start).TotalMilliseconds;var t=Math.Clamp(elapsed/(s.Resize?320:220),0,1);var ease=s.Resize?t*t*(3-2*t):1-Math.Pow(1-t,3);s.X=s.FromX+(s.ToX-s.FromX)*ease;s.Y=s.FromY+(s.ToY-s.FromY)*ease;
                // Capsule artwork and its acrylic mask share a fixed slot extent.
                s.CurrentWidth=s.Resize?s.FromWidth+(s.Width-s.FromWidth)*ease:s.Width;
                s.CurrentHeight=s.Resize?s.FromHeight+(s.Height-s.FromHeight)*ease:s.Height;
                Native.SetWindowPos(s.Handle,0,(int)Math.Round(s.X),(int)Math.Round(s.Y),(int)Math.Round(s.CurrentWidth),(int)Math.Round(s.CurrentHeight),0x10|0x4|0x4000);if(t>=1)s.Active=false;
            }
        }
    }
    internal void Forget(Window window){lock(_gate)_states.Remove(WinRT.Interop.WindowNative.GetWindowHandle(window));}
    public void Dispose()
    {
        lock(_gate)
        {
            if(_stop)return;
            _stop=true;
            _wake.Set();
        }
        _thread.Join(500);
    }
}
internal sealed class TaskbarWatcher : IDisposable
{
    private delegate void WinEvent(nint hook,uint ev,nint hwnd,int idObject,int idChild,uint thread,uint time);
    [DllImport("user32.dll")]private static extern nint SetWinEventHook(uint min,uint max,nint module,WinEvent callback,uint process,uint thread,uint flags);
    [DllImport("user32.dll")]private static extern bool UnhookWinEvent(nint hook);
    [DllImport("user32.dll")]private static extern nint GetAncestor(nint hwnd,uint flags);
    private readonly WinEvent _callback;private nint _hook,_foregroundHook;
    private bool _shellForeground;
    public TaskbarWatcher(Action changed,Action? layerChanged=null,Action? shellTransition=null){_callback=(_,ev,hwnd,obj,child,thread,time)=>{
        // A top-level reorder can be reported on the desktop rather than the
        // taskbar HWND. Overflow dismissal also raises Explorer's taskbar.
        // Repair the order in this callback, before queued geometry work.
        if(Volatile.Read(ref _hook)==0&&Volatile.Read(ref _foregroundHook)==0)return;
        try
        {
            if(ev==0x0003)
            {
                var shell=IsShellForeground(hwnd);
                var transitioning=shell||_shellForeground;
                _shellForeground=shell;
                if(transitioning)shellTransition?.Invoke();
                return;
            }
            if(ev is 0x8004 or 0x8003)layerChanged?.Invoke();
            if(hwnd==0||obj!=0||child!=0)return;
            var taskbar=Native.FindWindow("Shell_TrayWnd",null);
            if(taskbar!=0&&(hwnd==taskbar||GetAncestor(hwnd,2)==taskbar))changed();
        }
        catch(Exception ex){App.Log("taskbar-watcher",ex);}
    };_hook=SetWinEventHook(0x8002,0x800B,0,_callback,0,0,2);
        if(shellTransition!=null)_foregroundHook=SetWinEventHook(0x0003,0x0003,0,_callback,0,0,2);
    }

    private static bool IsShellForeground(nint hwnd)
    {
        if(hwnd==0)return false;
        var kind=new System.Text.StringBuilder(80);
        Native.GetClassName(hwnd,kind,kind.Capacity);
        if(kind.ToString() is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "Progman" or "WorkerW")return true;
        if(kind.ToString() is not ("Windows.UI.Core.CoreWindow" or "XamlExplorerHostIslandWindow" or "Windows.UI.Composition.DesktopWindowContentBridge"))return false;
        Native.GetWindowThreadProcessId(hwnd,out var pid);
        if(pid==0)return false;
        try
        {
            using var process=Process.GetProcessById((int)pid);
            return process.ProcessName is "StartMenuExperienceHost" or "SearchHost" or "SearchApp" or "ShellExperienceHost";
        }
        catch(ArgumentException){return false;}
    }

    public void Dispose()
    {
        var hook=Interlocked.Exchange(ref _hook,0);if(hook!=0)UnhookWinEvent(hook);
        var foreground=Interlocked.Exchange(ref _foregroundHook,0);if(foreground!=0)UnhookWinEvent(foreground);
    }
}
