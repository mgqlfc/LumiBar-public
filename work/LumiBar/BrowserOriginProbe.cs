using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace LumiBar;

// The Windows media session does not include a tab URL. Only inspect browser chrome
// when its selected tab can be tied to the session. Never inspect a document or history.
internal sealed class BrowserOriginProbe
{
    private sealed record Request(string Key,long Revision,nint Foreground,string Source,string Title,long Deadline,Evidence? Previous,bool Initial);
    private sealed record Evidence(BrowserMediaSite Site,nint Window,uint Pid,string Caption,string Source);
    private (Request Request,Task<Evidence?> Work)? _pending;
    private string? _key;
    private long _revision;
    private nint _window;
    private long _retryAt;
    private BrowserMediaSite _site;
    private bool _firstProbe;
    private Evidence? _previous;
    private int _workers;
    private const int ProbeBudgetMs=2400;
    private const int MaxWorkers=2;
    private const int ControlTypeProperty=30003,NameProperty=30005,HasKeyboardFocusProperty=30008,
        AutomationIdProperty=30011,HelpTextProperty=30013,ValueProperty=30045,IsSelectedProperty=30079;
    private const int EditControl=50004,TabItemControl=50019,DocumentControl=50030;

    internal BrowserMediaSite Read(string key,long revision,string source,string title,Action ready)
    {
        if(_key!=key||_revision!=revision)
        {
            _key=key;
            _revision=revision;
            _site=BrowserMediaSite.Unknown;
            _retryAt=0;
            _firstProbe=true;
        }
        var foreground=Native.GetForegroundWindow();
        if(_window!=foreground){_window=foreground;_retryAt=0;}
        var now=Environment.TickCount64;
        if(_pending is {} pending&&(pending.Work.IsCompleted||now>=pending.Request.Deadline))
        {
            _pending=null;
            if(pending.Request.Key==key&&pending.Request.Revision==revision)
            {
                _firstProbe=false;
                if(pending.Work.IsCompletedSuccessfully&&pending.Work.Result is {} result&&IsCurrent(result))
                {
                    _site=result.Site;
                    if(result.Site==BrowserMediaSite.Music)_previous=result;
                    else if(_previous?.Window==result.Window)_previous=null;
                }
            }
        }
        if(_site==BrowserMediaSite.Unknown&&_pending==null&&now>=_retryAt&&Volatile.Read(ref _workers)<MaxWorkers)
        {
            _retryAt=now+1800;
            var request=new Request(key,revision,foreground,source,title,now+ProbeBudgetMs,_previous,_firstProbe);
            Interlocked.Increment(ref _workers);
            var worker=Task.Run(()=>
            {
                try{return Inspect(request);}
                finally{Interlocked.Decrement(ref _workers);}
            });
            _pending=(request,worker);
            _=worker.ContinueWith(completed=>
            {
                if(completed.IsFaulted)App.Log("browser media origin",completed.Exception!);
                if(request.Initial||completed.IsCompletedSuccessfully&&completed.Result!=null)ready();
            },CancellationToken.None,TaskContinuationOptions.ExecuteSynchronously,TaskScheduler.Default);
        }
        return _site==BrowserMediaSite.Unknown&&_firstProbe&&_pending!=null?BrowserMediaSite.Checking:_site;
    }

    private static bool IsCurrent(Evidence evidence)=>
        Native.IsWindowVisible(evidence.Window)&&
        GetWindowThreadProcessId(evidence.Window,out var pid)!=0&&pid==evidence.Pid&&
        evidence.Caption==Caption(evidence.Window);

    private static Evidence? Inspect(Request request)
    {
        // A matching selected tab in a non-foreground browser window still belongs
        // to the current media session. Prior evidence only identifies a window to recheck.
        var candidates=new List<nint>();
        if(request.Foreground!=0)candidates.Add(request.Foreground);
        if(request.Previous is {} previous&&previous.Source==request.Source&&
            previous.Window!=request.Foreground&&IsCurrent(previous))candidates.Add(previous.Window);
        EnumWindows((candidate,_)=>
        {
            if(candidates.Count>=12)return false;
            if(!candidates.Contains(candidate)&&Native.IsWindowVisible(candidate)&&
                BrowserMediaSites.CaptionMatches(request.Title,Caption(candidate)))candidates.Add(candidate);
            return true;
        },0);
        Evidence? match=null;
        foreach(var window in candidates)
        {
            if(Environment.TickCount64>=request.Deadline)return match;
            if(InspectWindow(request,window) is not {} evidence)continue;
            if(evidence.Site==BrowserMediaSite.Video)return evidence;
            if(match!=null)return null; // Two plausible media tabs cannot establish a music source.
            match=evidence;
        }
        return match;
    }

    private static Evidence? InspectWindow(Request request,nint window)
    {
        try
        {
            if(!Native.IsWindowVisible(window)||GetWindowThreadProcessId(window,out var pid)==0)return null;
            using var process=Process.GetProcessById((int)pid);
            var processName=process.ProcessName;
            if(!BrowserApplicationIds.MatchesWindow(request.Source,processName,()=>process.MainModule?.FileName))
                return null;
            var caption=Caption(window);
            var titleMatches=BrowserMediaSites.CaptionMatches(request.Title,caption);
            var foreground=window==request.Foreground&&window==Native.GetForegroundWindow();
            var previousMusic=request.Previous is {} previous&&previous.Site==BrowserMediaSite.Music&&
                previous.Source==request.Source&&previous.Window==window&&previous.Pid==pid&&previous.Caption==caption;
            if(!titleMatches&&!foreground&&!previousMusic)return null;
            using var automation=new BrowserAutomationClient();
            if(automation.Root(window) is not {} root)return null;
            var walker=automation.Walker;
            var pending=new Queue<(BrowserAutomationClient.IElement Element,int Depth)>();
            pending.Enqueue((root,0));
            var visited=0;
            var truncated=false;
            var tabs=0;
            var audibleTabs=0;
            var selectedAudible=false;
            var site=BrowserMediaSite.Unknown;
            while(pending.TryDequeue(out var node)&&visited++<300)
            {
                if(Environment.TickCount64>=request.Deadline)return null;
                var element=node.Element;
                var type=element.GetCurrentPropertyValue(ControlTypeProperty);
                if(type is DocumentControl||node.Depth>8)continue;
                if(type is TabItemControl)
                {
                    tabs++;
                    if(AudioPlaying(element.GetCurrentPropertyValue(NameProperty) as string)||
                        AudioPlaying(element.GetCurrentPropertyValue(HelpTextProperty) as string))
                    {
                        audibleTabs++;
                        if(element.GetCurrentPropertyValue(IsSelectedProperty) is true)selectedAudible=true;
                    }
                }
                if(type is EditControl&&element.GetCurrentPropertyValue(HasKeyboardFocusProperty) is false&&
                    IsAddressBar(element.GetCurrentPropertyValue(AutomationIdProperty) as string,
                        element.GetCurrentPropertyValue(NameProperty) as string))
                {
                    site=BrowserMediaSites.FromAddress(element.GetCurrentPropertyValue(ValueProperty) as string);
                    if(titleMatches)break;
                }
                for(var child=walker.GetFirstChildElement(element);child!=null;child=walker.GetNextSiblingElement(child))
                {
                    if(Environment.TickCount64>=request.Deadline)return null;
                    if(pending.Count>=300){truncated=true;break;}
                    pending.Enqueue((child,node.Depth+1));
                }
            }
            if(site==BrowserMediaSite.Unknown||Environment.TickCount64>=request.Deadline)return null;
            var singleWindow=false;
            if(!titleMatches&&!truncated&&visited<=300&&(foreground||previousMusic))
                singleWindow=IsOnlyBrowserWindow(window,processName);
            var matched=BrowserMediaSites.CanUseWindow(titleMatches,foreground&&window==Native.GetForegroundWindow(),previousMusic,
                singleWindow,tabs,audibleTabs,selectedAudible);
            var evidence=new Evidence(site,window,pid,caption,request.Source);
            if(matched&&IsCurrent(evidence))return evidence;
        }
        catch(Exception ex) when(ex is COMException or InvalidOperationException or
            UnauthorizedAccessException or ArgumentException or System.ComponentModel.Win32Exception){}
        return null;
    }

    private static bool AudioPlaying(string? label)=>
        label!=null&&(label.EndsWith(" - Audio playing",StringComparison.OrdinalIgnoreCase)||label=="Audio playing"||
        label.EndsWith("正在播放音频",StringComparison.Ordinal)||label.EndsWith("正在播放音訊",StringComparison.Ordinal));

    private static bool IsOnlyBrowserWindow(nint hwnd,string processName)
    {
        var processes=Process.GetProcessesByName(processName);
        try
        {
            var pids=processes.Select(process=>(uint)process.Id).ToHashSet();
            var expectedClass=new StringBuilder(80);
            if(Native.GetClassName(hwnd,expectedClass,expectedClass.Capacity)==0)return false;
            var windowClass=expectedClass.ToString();
            var competing=false;
            _=EnumWindows((candidate,_)=>
            {
                if(candidate==hwnd||!Native.IsWindowVisible(candidate)||GetWindowThreadProcessId(candidate,out var pid)==0||
                   !pids.Contains(pid))return true;
                var name=new StringBuilder(80);
                _=Native.GetClassName(candidate,name,name.Capacity);
                if(name.ToString()!=windowClass)return true;
                competing=true;
                return false;
            },0);
            return !competing;
        }
        finally{foreach(var process in processes)process.Dispose();}
    }

    private static bool IsAddressBar(string? id,string? name)=>
        id is "addressEditBox" or "urlbar-input" or "address-and-search-bar"||
        name is "Address and search bar" or "Search or enter address" or "Search with Google or enter address" or
            "地址和搜索栏" or "地址栏和搜索栏" or "地址及搜尋列" or "地址栏" or "输入地址或搜索" or "搜索或输入地址";

    private static string Caption(nint hwnd)
    {
        var text=new StringBuilder(512);
        _=GetWindowText(hwnd,text,text.Capacity);
        return text.ToString();
    }

    [DllImport("user32.dll")]private static extern bool EnumWindows(Native.EnumProc callback,nint data);
    [DllImport("user32.dll")]private static extern uint GetWindowThreadProcessId(nint hwnd,out uint pid);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]private static extern int GetWindowText(nint hwnd,StringBuilder text,int count);
}
