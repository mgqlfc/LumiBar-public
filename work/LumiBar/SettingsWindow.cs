using LumiBar.Extensibility;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Streams;
using System.Text.Json;
namespace LumiBar;
internal sealed partial class SettingsWindow:SurfaceWindow
{
    private readonly List<AutoSuggestBox> _fontPickers=[];
    private ScrollViewer _pageScroll=null!;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _rangeSaveTimer;
    private bool _rangeSavePending;
    private int _rangeSaveRetries;
    private int _pageRevision,_pageSyncDepth;
    private Preferences? _renderedPreferences;
    private bool _diagnosticBusy,_compactNavigation,_startupChangeFailed,_weatherHealthInterrupted;
    private TextBlock? _diagnosticStatus;
    private Button? _diagnosticButton;
    private string? _diagnosticMessage,_weatherProxyDraft;
    private Action? _syncLocationSetting;
    private CancellationTokenSource? _weatherHealthRequest;
    private readonly StackPanel _page=Ui.Stack(22),_nav=Ui.Stack(6);private readonly List<Button> _navButtons=[];private WeatherGlyph? _previewWeatherGlyph;private TextBlock? _previewWeatherTemperature;private MusicCapsuleContent? _previewMusic;private string _selected="外观";
    internal SettingsWindow():base("LumiBar · 设置")
    {
        Body.RowDefinitions.Add(new(){Height=new GridLength(54)});Body.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});
        var header=new Grid{Padding=new Thickness(20,8,12,8),BorderThickness=new Thickness(0,0,0,1),BorderBrush=Ui.Brush(ColorHelper.FromArgb(24,128,128,128))};var brand=Ui.Row(10);var mark=new Border{Width=26,Height=26,CornerRadius=new CornerRadius(8),Background=new LinearGradientBrush{StartPoint=new(0,0),EndPoint=new(1,1),GradientStops={new GradientStop{Color=ColorHelper.FromArgb(255,184,170,255)},new GradientStop{Color=ColorHelper.FromArgb(255,115,110,218),Offset=1}}},Child=new Border{Width=15,Height=11,CornerRadius=new CornerRadius(5),Background=Ui.Brush(ColorHelper.FromArgb(180,255,255,255)),Margin=new Thickness(-3,-3,0,0)}};brand.Children.Add(mark);var name=Ui.Text("LumiBar",21);name.FontWeight=Microsoft.UI.Text.FontWeights.SemiBold;brand.Children.Add(name);header.Children.Add(brand);var close=Ui.IconButton("\uE8BB","关闭设置",(_,_)=>{if(App.Instance.Prefs.CloseToTray)HideSurface();else App.Instance.Quit();});close.HorizontalAlignment=HorizontalAlignment.Right;header.Children.Add(close);Body.Children.Add(header);
        header.SizeChanged+=(_,e)=>name.Visibility=e.NewSize.Width<322?Visibility.Collapsed:Visibility.Visible;
        AddSettingsSearch(header);
        var layout=new Grid();layout.ColumnDefinitions.Add(new(){Width=new GridLength(170)});layout.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});Grid.SetRow(layout,1);Body.Children.Add(layout);_nav.Padding=new Thickness(14,24,12,0);layout.Children.Add(_nav);
        foreach(var (label,icon) in new[]{("常规","\uE713"),("外观","\uE70F"),("任务栏","\uE737"),("天气","\uE706"),("音乐与歌词","\uE8D6"),("插件","\uEA86"),("关于","\uE946")})
        {
            var button=NavigationButton(label,icon,label);
            _navButtons.Add(button);_nav.Children.Add(button);
        }
        layout.Children.Remove(_nav);layout.Children.Add(new ScrollViewer{Content=_nav,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});_nav.Children.Add(_pluginNavigation);
        var scroll=_pageScroll=new ScrollViewer{Content=_page,Padding=new Thickness(22,24,24,22),HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};Grid.SetColumn(scroll,1);layout.Children.Add(scroll);Root.AddHandler(UIElement.PointerPressedEvent,new Microsoft.UI.Xaml.Input.PointerEventHandler(ClearFontFocus),true);Render("外观");
        SurfaceVisibilityChanged+=open=>
        {
            _previewMusic?.SetActive(open);
            if(open){FocusSelectedNavigation();return;}
            if(_weatherHealthRequest!=null){_weatherHealthInterrupted=true;_weatherHealthRequest.Cancel();}
            FlushPendingSettings();
        };
        layout.SizeChanged+=(_,e)=>
        {
            var compact=e.NewSize.Width<508;
            if(compact==_compactNavigation)return;
            _compactNavigation=compact;
            layout.ColumnDefinitions[0].Width=new GridLength(compact?64:170);
            _nav.Padding=compact?new Thickness(9,20,9,12):new Thickness(14,24,12,12);
            scroll.Padding=compact?new Thickness(16,20,16,18):new Thickness(22,24,24,22);
            foreach(var button in _navButtons)ApplyNavigationWidth(button);
        };
        Activated+=(_,e)=>{if(e.WindowActivationState==WindowActivationState.Deactivated)FlushPendingSettings();};
        Root.ActualThemeChanged+=(_,_)=>{RefreshPreviewGlass();_syncSamplePreview?.Invoke();};
        AppWindow.Closing+=(_,_)=>FlushPendingSettings();
    }
    internal void ShowQuickMenu(){switch(Native.TrayMenu(this)){case 1:App.Instance.OpenWeather();break;case 2:App.Instance.OpenMusic();break;case 3:App.Instance.OpenSettings();break;case 4:App.Instance.Quit();break;}}
    private Button NavigationButton(string label,string icon,string page)
    {
        var row=Ui.Row(10);
        row.Children.Add(Ui.Icon(icon,18));
        var title=Ui.Text(label,14);
        title.TextWrapping=TextWrapping.NoWrap;title.TextTrimming=TextTrimming.CharacterEllipsis;title.MaxWidth=104;
        row.Children.Add(title);
        var button=new Button{Content=row,Tag=page,HorizontalAlignment=HorizontalAlignment.Stretch,
            Height=42,CornerRadius=new CornerRadius(9),BorderThickness=new Thickness(0),UseSystemFocusVisuals=true};
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button,label);
        ToolTipService.SetToolTip(button,label);
        button.Click+=(_,_)=>Render(page);
        Ui.PressFeedback(button);
        ApplyNavigationWidth(button);
        return button;
    }
    private void ApplyNavigationWidth(Button button)
    {
        if(button.Content is not StackPanel {Children.Count:2} row||row.Children[1] is not TextBlock title)return;
        var fullName=Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(button);
        title.Visibility=_compactNavigation?Visibility.Collapsed:Visibility.Visible;
        title.Text=fullName;
        button.HorizontalContentAlignment=_compactNavigation?HorizontalAlignment.Center:HorizontalAlignment.Left;
        button.Padding=_compactNavigation?new Thickness(0):new Thickness(12,0,8,0);
    }
    private void Heading(string title,string description)
    {
        var group=Ui.Stack(5);
        var text=Ui.Text(title,24);text.FontWeight=Microsoft.UI.Text.FontWeights.SemiBold;
        group.Children.Add(text);group.Children.Add(Ui.Text(description,13,.82));_page.Children.Add(group);
    }
    private void Section(string title)
    {
        var text=Ui.Text(title,17);
        text.Margin=new Thickness(0,5,0,-9);
        text.FontWeight=Microsoft.UI.Text.FontWeights.SemiBold;
        _page.Children.Add(text);
    }
    private void Separator()=>_page.Children.Add(new Border{Height=1,Background=Ui.Brush(ColorHelper.FromArgb(25,128,128,128))});
    private bool CanCommitControl(FrameworkElement control,int revision)=>revision==_pageRevision&&_pageSyncDepth==0&&IsOpen&&control.IsLoaded;
    internal void PrepareToShow()
    {
        if(IsOpen)return;
        if(_selected is not ("常规" or "任务栏" or "插件" or "关于")&&
            !(_selected=="天气"&&_weatherHealthInterrupted)&&
            _renderedPreferences!=null&&!PreferenceChanges.Between(_renderedPreferences,App.Instance.Prefs).Any)return;
        var scroll=_pageScroll.VerticalOffset;
        Render(_selected);
        var page=_pageRevision;
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low,()=>
        {
            if(IsOpen&&page==_pageRevision)_pageScroll.ChangeView(null,Math.Min(scroll,_pageScroll.ScrollableHeight),null,true);
        });
    }
    private void Toggle(string title,string detail,bool value,Action<bool> action)
    {
        var revision=_pageRevision;
        var toggle=AddToggle(title,detail,value);
        toggle.Toggled+=(_,_)=>{if(!CanCommitControl(toggle,revision))return;action(toggle.IsOn);App.Instance.Save();};
    }
    private ToggleSwitch AddToggle(string title,string detail,bool value)
    {
        var row=new Grid{ColumnSpacing=14};row.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});var words=Ui.Stack(5);var label=Ui.Text(title,16);label.FontWeight=Microsoft.UI.Text.FontWeights.SemiBold;words.Children.Add(label);words.Children.Add(Ui.Text(detail,12,.75));row.Children.Add(words);var toggle=new ToggleSwitch{IsOn=value,OnContent="",OffContent="",MinWidth=0,VerticalAlignment=VerticalAlignment.Center};Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(toggle,title);
        Grid.SetColumn(toggle,1);row.Children.Add(toggle);_page.Children.Add(row);
        return toggle;
    }
    private void Range(string title,double value,double min,double max,double step,Action<double> action,bool percent=false,System.Action? preview=null)
    {
        var revision=_pageRevision;var group=Ui.Stack(8);var name=Ui.Text(title,16);name.FontWeight=Microsoft.UI.Text.FontWeights.SemiBold;group.Children.Add(name);var row=new Grid{ColumnSpacing=12};row.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});var number=Ui.Text(percent?$"{value*100:0}%":$"{value:0.#}",12);number.MinWidth=45;number.TextWrapping=TextWrapping.NoWrap;Grid.SetColumn(number,1);row.Children.Add(number);var slider=new Slider{Minimum=min,Maximum=max,StepFrequency=step,Value=value};Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(slider,title);
        slider.ValueChanged+=(_,e)=>
        {
            if(!CanCommitControl(slider,revision)||Math.Abs(e.NewValue-e.OldValue)<1e-8)return;
            var snapped=SnapRangeValue(e.NewValue,min,max,step);
            GlassDiagnostics.Slider(title,e.OldValue,snapped);
            number.Text=percent?$"{snapped*100:0}%":$"{snapped:0.#}";
            action(snapped);QueueRangeSave();
            if(preview!=null)preview();else App.Instance.PreviewSettings();
        };
        slider.LostFocus+=(_,_)=>FlushPendingSettings();slider.AddHandler(UIElement.PointerReleasedEvent,new Microsoft.UI.Xaml.Input.PointerEventHandler((_,_)=>FlushPendingSettings()),true);row.Children.Add(slider);group.Children.Add(row);_page.Children.Add(group);
    }
    private static double SnapRangeValue(double value,double min,double max,double step)
    {
        var stepCount=Math.Round((value-min)/step,MidpointRounding.AwayFromZero);
        return Math.Clamp(Math.Round(min+stepCount*step,8),min,max);
    }
    private void QueueRangeSave()
    {
        _rangeSavePending=true;_rangeSaveRetries=0;
        if(_rangeSaveTimer==null){_rangeSaveTimer=DispatcherQueue.CreateTimer();_rangeSaveTimer.Interval=TimeSpan.FromMilliseconds(250);_rangeSaveTimer.IsRepeating=false;_rangeSaveTimer.Tick+=(_,_)=>FlushPendingSettings();}
        _rangeSaveTimer.Stop();_rangeSaveTimer.Start();
    }
    internal void FlushPendingSettings()
    {
        _rangeSaveTimer?.Stop();if(!_rangeSavePending)return;
        _rangeSavePending=!App.Instance.PersistSettings();
        if(_rangeSavePending&&_rangeSaveRetries++<3&&!App.Instance.Exiting)_rangeSaveTimer?.Start();
    }
    private void Choice(string title,string[] labels,int selected,Action<int> action){var group=Ui.Stack(9);var name=Ui.Text(title,16);name.FontWeight=Microsoft.UI.Text.FontWeights.SemiBold;group.Children.Add(name);var row=new Grid{Padding=new Thickness(3),CornerRadius=new CornerRadius(17),Background=Ui.Brush(ColorHelper.FromArgb(24,145,154,180))};var buttons=new List<Button>();for(int i=0;i<labels.Length;i++){int index=i;row.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});var button=new Button{Content=Ui.Text(labels[i],13),FontSize=13,Padding=new Thickness(6,4,6,4),MinHeight=28,HorizontalAlignment=HorizontalAlignment.Stretch,BorderThickness=new Thickness(0),CornerRadius=new CornerRadius(14)};Ui.SelectionState(button,i==selected);Ui.PressFeedback(button);button.Click+=(_,_)=>{foreach(var b in buttons)Ui.SelectionState(b,b==button);action(index);App.Instance.Save();};buttons.Add(button);Grid.SetColumn(button,i);row.Children.Add(button);}group.Children.Add(row);_page.Children.Add(group);}
    private void Action(string title,System.Action action){var button=SettingsButton(title);button.Click+=(_,_)=>action();_page.Children.Add(button);}
    private static Button SettingsButton(string label)
    {
        var button=new Button{Content=Ui.Text(label),HorizontalAlignment=HorizontalAlignment.Left};
        if(!new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast)Ui.SoftAccentHover(button);
        Ui.PressFeedback(button);
        return button;
    }
    private static void NavigationState(Button button,bool selected)
    {
        Ui.SelectionState(button,selected);
    }
    private void Render(string page)
    {
        FlushPendingSettings();
        _weatherHealthInterrupted=false;
        var previousRequest=_weatherHealthRequest;
        _weatherHealthRequest=null;
        previousRequest?.Cancel();
        ++_pageRevision;++_pageSyncDepth;_syncSamplePreview=null;_syncLocationSetting=null;
        _diagnosticStatus=null;_diagnosticButton=null;
        try{
        _accentOptions.Clear();_accentName=null;_selected=page;_fontPickers.Clear();_pageScroll.ChangeView(null,0,null,true);_previewWeatherGlyph=null;_previewWeatherTemperature=null;_previewMusic?.SetActive(false);_previewMusic=null;_page.Children.Clear();foreach(var b in _navButtons)NavigationState(b,(string)b.Tag==page);var a=App.Instance;var p=a.Prefs;
        switch(page){
        case "外观":
            Heading("外观与光效","选择主题、颜色和字形。");
            Choice("主题",["跟随系统","浅色","深色"],Array.IndexOf(new[]{"System","Light","Dark"},p.Theme),i=>p.Theme=new[]{"System","Light","Dark"}[i]);
            AddAccentPicker();
            AddPreview();
            Section("玻璃与光效");
            Range("玻璃密度",p.GlassOpacity,.35,.95,.01,v=>p.GlassOpacity=v,true,a.PreviewGlass);
            Toggle("封面着色","让玻璃呈现当前专辑的颜色",p.CoverGlow,v=>p.CoverGlow=v);
            Toggle("动态光效","在播放时缓慢移动背景柔光",p.Animations,v=>p.Animations=v);
            Range("着色浓度",p.Glow,.08,.55,.01,v=>p.Glow=v,true);
            Range("封面饱和度",p.CoverSaturation,0,1,.01,v=>p.CoverSaturation=v,true);
            Section("字体");
            AddFontPicker("中文字体",p.ChineseFontFamily,v=>p.ChineseFontFamily=v);
            AddFontPicker("西文字体",p.WesternFontFamily,v=>p.WesternFontFamily=v);
            break;
        case "常规":
            Heading("常规","启动、托盘和诊断。");
            if(_startupChangeFailed)_page.Children.Add(Ui.Text("无法修改 Windows 启动项，请稍后重试。",12));
            try{p.AutoStart=StartupRegistration.IsEnabled();}
            catch(Exception ex){App.Log("startup read",ex);}
            Toggle("登录后启动","使用当前用户的 Windows 启动项",p.AutoStart,v=>
            {
                try
                {
                    StartupRegistration.Apply(v);p.AutoStart=v;
                    if(_startupChangeFailed)
                    {
                        _startupChangeFailed=false;
                        DispatcherQueue.TryEnqueue(()=>{if(IsOpen&&_selected=="常规")Render("常规");});
                    }
                }
                catch(Exception ex)
                {
                    _startupChangeFailed=true;
                    App.Log("startup change",ex);
                    DispatcherQueue.TryEnqueue(()=>{if(IsOpen&&_selected=="常规")Render("常规");});
                }
            });
            Toggle("关闭设置后留在托盘","用关闭按钮或 Alt+F4 关闭设置时，LumiBar 继续在托盘运行",p.CloseToTray,v=>p.CloseToTray=v);
            Action("打开数据目录",()=>{Directory.CreateDirectory(Preferences.DataPath);_=Windows.System.Launcher.LaunchFolderPathAsync(Preferences.DataPath);});
            AddDiagnosticExport();
            Action("退出 LumiBar",a.Quit);break;
        case "任务栏":
            Heading("任务栏","音乐在左，天气在右。");Toggle("天气胶囊","保留天气图标与温度",p.ShowWeather,v=>p.ShowWeather=v);Toggle("音乐胶囊","暂停保留，关闭会话后淡出",p.ShowMusic,v=>p.ShowMusic=v);
            Action("Windows 任务栏设置",()=>_=Windows.System.Launcher.LaunchUriAsync(new Uri("ms-settings:taskbar")));
            Toggle("全屏时隐藏","退出全屏后恢复胶囊",p.HideInFullscreen,v=>p.HideInFullscreen=v);
            Range("音乐胶囊宽度",p.MusicWidth,180,340,2,v=>p.MusicWidth=(int)Math.Round(v));Range("胶囊间距",p.Gap,4,24,1,v=>p.Gap=(int)Math.Round(v));
            _page.Children.Add(Ui.Text("任务栏拥挤时，自动切换精简样式，保留天气和音乐入口。",12,.75));
            _page.Children.Add(Ui.Text(a.Reservation?.Snapshot.Reserved==true?"任务栏布局已就绪":"正在适配任务栏布局…",12,.75));break;
        case "天气":
            Heading("天气","城市、数据来源和预报单位。");AddAutoLocationSetting();
            AddIndependentPreview(true);
            Choice("天气来源",["和风天气","备用来源"],p.WeatherProvider=="Public"?1:0,i=>{p.WeatherProvider=i==1?"Public":"Auto";a.ReloadWeatherProvider();});
            AddWeatherProxySettings();
            Choice("温度单位",["摄氏度 °C","华氏度 °F"],p.Fahrenheit?1:0,i=>{p.Fahrenheit=i==1;a.WeatherWindow.Render();});
            Choice("更新间隔",["10 分钟","20 分钟","30 分钟"],Math.Max(0,Array.IndexOf(new[]{10,20,30},p.WeatherRefreshMinutes)),i=>p.WeatherRefreshMinutes=new[]{10,20,30}[i]);
            Choice("风速单位",["km/h","m/s","蒲氏风级"],p.WindBeaufort?2:p.WindMetersPerSecond?1:0,
                i=>{p.WindMetersPerSecond=i==1;p.WindBeaufort=i==2;a.WeatherWindow.Render();});
            Action("立即更新天气",()=>_=a.RefreshWeather());Action("选择城市 / 自动定位",a.OpenWeather);
            foreach(var city in p.Favorites.ToArray())Action($"移除收藏 · {city.Name}",()=>{a.RemoveSavedCity(city);Render(page);});
            _page.Children.Add(Ui.Text("天气更新失败时，自动尝试备用来源。\n自动定位跟随 Windows 定位。",12,.75));break;
        case "音乐与歌词":
            Heading("音乐与歌词","胶囊歌词、匹配和频谱。");Toggle("背景频谱","随系统输出声音变化，不读取麦克风",p.Spectrum,v=>p.Spectrum=v);
            AddIndependentPreview(false);
            Action("歌词管理",()=>a.OpenLyricLibrary(false));
            Toggle("自动查找歌词","用歌名、歌手和时长匹配在线歌词",p.AutoLyrics,v=>{p.AutoLyrics=v;_=a.LoadLyrics();});
            Toggle("浏览器仅信网站地址","开启后，浏览器必须提供可识别的音乐网站地址。关闭时也接受播放器提供的已知音乐服务名称。",p.StrictBrowserLyrics,v=>{p.StrictBrowserLyrics=v;_=a.LoadLyrics();});
            Toggle("自动补逐字歌词","向 AMLL 查询当前歌曲，并和已匹配的逐行歌词核对时间",p.AutoWordLyrics,v=>{p.AutoWordLyrics=v;_=a.LoadLyrics();});
            Toggle("胶囊两行歌词","播放时在展开的音乐胶囊显示歌词，暂停时显示歌曲和歌手",p.CompactLyrics,v=>p.CompactLyrics=v);
            Range("频谱响应",p.Sensitivity,.5,2.5,.1,v=>p.Sensitivity=v);Range("歌词字号",p.LyricsFontSize,18,36,1,v=>{p.LyricsFontSize=(int)Math.Round(v);a.MusicWindow.InvalidateLyrics();});Action("打开音乐浮窗",a.OpenMusic);
            _page.Children.Add(Ui.Text("播放器需开启系统媒体控制；浏览器支持情况取决于播放网站。",12,.75));break;
        case "插件":
            Heading("插件","管理可替换的任务栏界面。");_page.Children.Add(Ui.Text("天气与音乐 · 内置组件",18));Separator();
            _page.Children.Add(Ui.Text("查看已安装的扩展，选择喜欢的任务栏界面。",13,.75));
            _page.Children.Add(Ui.Text(a.ExternalRendererActive?$"当前界面 · {a.RendererLeases.Current!.RendererId}":"当前界面 · LumiBar 内置",16));
            Action("恢复内置界面",()=>{a.RestoreBuiltinRenderer();Render("插件");});
            Action("刷新列表",()=>Render("插件"));
            var plugins=Ui.Stack(10);plugins.Children.Add(Ui.Text("正在读取插件…",13,.72));_page.Children.Add(plugins);
            _=ReadPlugins(plugins,_pageRevision);
            var folderStatus=Ui.Text("",12,.8);
            folderStatus.Visibility=Visibility.Collapsed;
            Action("打开前端扩展目录",()=>_=OpenPluginFolder(Path.Combine(Preferences.DataPath,"frontends"),"前端扩展",folderStatus));
            Action("打开旧版插件目录",()=>_=OpenPluginFolder(PluginCatalog.DirectoryPath,"旧版插件",folderStatus));
            _page.Children.Add(folderStatus);
            break;
        case "关于":
            Heading("LumiBar","天气、音乐与歌词，留在任务栏。");
            _page.Children.Add(Ui.Text($"版本 {typeof(App).Assembly.GetName().Version?.ToString(3)}",13,.75));
            Separator();
            AboutItem("制作人","Ma Guanqun with Codex");
            AboutItem("前端",a.ExternalRendererActive?$"外部前端 · {a.RendererLeases.Current!.RendererId}":"内置 WinUI 3 · Windows App SDK 1.8");
            AboutItem("后端","C# · .NET 8\nC++ 原生任务栏组件 · 本地命名管道");
            Action("在 GitHub 查看 LumiBar",()=>_=Windows.System.Launcher.LaunchUriAsync(new Uri("https://github.com/mgqlfc/LumiBar-public")));
            AboutItem("天气与空气","和风天气（云端代理）· Open-Meteo · MET Norway\n空气质量按数据源标注 CN AQI / US AQI · 定位：Windows 系统定位");
            AboutItem("音乐与歌词","Windows 系统媒体会话 · WASAPI 音频频谱\nLRCLIB 同步歌词 · 本地 LRC / TTML");
            AboutItem("默认字体",$"中文：{FontDefaults.ChineseDisplayName} · 西文：{FontDefaults.Western}\n字体随应用提供，也可选用电脑上的字体");break;
        default:if(page.StartsWith(PluginPagePrefix,StringComparison.Ordinal))RenderPluginMenuPage(page);break;
        }
        _renderedPreferences=JsonSerializer.Deserialize<Preferences>(JsonSerializer.Serialize(p));
        if(IsOpen)FocusSelectedNavigation();
        }finally{
            // WinUI can dispatch initialization ValueChanged/Toggled callbacks
            // after construction. Drain normal work before accepting edits.
            if(!DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low,()=>{if(_pageSyncDepth>0)--_pageSyncDepth;}))--_pageSyncDepth;
        }
    }
    private async Task ReadPlugins(StackPanel host,int revision)
    {
        bool Current()=>revision==_pageRevision&&!App.Instance.Exiting;
        try
        {
            var (frontends,plugins)=await Task.Run(()=>(ExternalFrontendCatalog.Scan(),PluginCatalog.Scan()));
            if(!Current())return;
            host.Children.Clear();
            foreach(var frontend in frontends)
            {
                host.Children.Add(Ui.Text(string.IsNullOrWhiteSpace(frontend.Version)?frontend.Name:$"{frontend.Name} · {frontend.Version}",15));
                if(frontend.Error!=null){host.Children.Add(Ui.Text(frontend.Error,12,.7));continue;}
                var action=SettingsButton("打开界面");
                var status=Ui.Text("",12,.8);
                action.Click+=async(_,_)=>
                {
                    if(!Current()||!IsOpen)return;
                    action.IsEnabled=false;
                    status.Text="";
                    try{await Task.Run(()=>ExternalFrontendCatalog.Launch(frontend.Id,Path.Combine(Preferences.DataPath,"frontend-endpoint.json")));}
                    catch(Exception ex){App.Log("plugin-launch",ex);if(Current())status.Text="暂时无法打开界面，请检查插件安装。";}
                    finally{if(Current())action.IsEnabled=true;}
                };
                host.Children.Add(action);host.Children.Add(status);
            }
            foreach(var (manifest,_,error) in plugins)host.Children.Add(Ui.Text(error??$"{manifest!.Name} · {manifest.Version}",14));
            if(plugins.Count==0&&frontends.Count==0)host.Children.Add(Ui.Text("尚未添加其他插件",16));
        }
        catch(Exception ex)
        {
            App.Log("plugin-list",ex);
            if(Current()){host.Children.Clear();host.Children.Add(Ui.Text("暂时无法读取插件，请刷新列表。",12,.8));}
        }
    }
    private static async Task OpenPluginFolder(string target,string label,TextBlock status)
    {
        status.Visibility=Visibility.Collapsed;
        try
        {
            await Task.Run(()=>Directory.CreateDirectory(target));
            if(await Windows.System.Launcher.LaunchFolderPathAsync(target))return;
        }
        catch(Exception ex){App.Log("plugin-folder",ex);}
        if(!status.IsLoaded)return;
        status.Text=$"暂时无法打开{label}目录，请检查权限后重试。";
        status.Visibility=Visibility.Visible;
    }
    private void AboutItem(string title,string value){var group=Ui.Stack(6);var label=Ui.Text(title,12,.7);group.Children.Add(label);var text=Ui.Text(value,14);group.Children.Add(text);_page.Children.Add(group);}
    private void AddAutoLocationSetting()
    {
        var app=App.Instance;
        var page=_pageRevision;
        var toggle=AddToggle("自动定位城市","使用 Windows 定位，手动切换城市后暂停自动定位",app.Prefs.AutoLocateCity);
        var status=Ui.Text("",12,.8);
        _page.Children.Add(status);
        void Sync()
        {
            if(page!=_pageRevision)return;
            ++_pageSyncDepth;
            try
            {
                toggle.IsOn=app.Prefs.AutoLocateCity;
                toggle.IsEnabled=!app.LocationBusy;
                status.Text=app.LocationStatus;
                status.Visibility=status.Text.Length>0?Visibility.Visible:Visibility.Collapsed;
            }
            finally{--_pageSyncDepth;}
        }
        toggle.Toggled+=async(_,_)=>
        {
            if(!CanCommitControl(toggle,page))return;
            if(toggle.IsOn)
            {
                var locate=app.UseSystemLocation();
                Sync();
                await locate;
            }
            else app.DisableAutoLocation();
            Sync();
        };
        _syncLocationSetting=Sync;
        Sync();
    }
    private void AddDiagnosticExport()
    {
        var group=Ui.Stack(7);var button=_diagnosticButton=SettingsButton("导出诊断");button.IsEnabled=!_diagnosticBusy;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button,"导出诊断");
        _diagnosticStatus=Ui.Text(_diagnosticMessage??"将运行状态和最近日志保存到你选择的位置。",12,.75);
        group.Children.Add(button);group.Children.Add(_diagnosticStatus);_page.Children.Add(group);
        void Report(string message){_diagnosticMessage=message;if(_diagnosticStatus!=null)_diagnosticStatus.Text=message;}
        button.Click+=async(_,_)=>{
            if(_diagnosticBusy)return;_diagnosticBusy=true;button.IsEnabled=false;
            var previousKeepOpen=KeepOpen;KeepOpen=true;
            try{
                FlushPendingSettings();var picker=new Windows.Storage.Pickers.FileSavePicker{SuggestedFileName=$"LumiBar-诊断-{DateTime.Now:yyyyMMdd-HHmmss}",SuggestedStartLocation=Windows.Storage.Pickers.PickerLocationId.Desktop};
                picker.FileTypeChoices.Add("诊断压缩包",new List<string>{".zip"});WinRT.Interop.InitializeWithWindow.Initialize(picker,WinRT.Interop.WindowNative.GetWindowHandle(this));
                var file=await picker.PickSaveFileAsync();if(file==null){Report("已取消导出。");return;}
                Report("正在整理诊断…");var snapshot=Diagnostics.Capture(App.Instance);await Diagnostics.Export(file.Path,snapshot);
                Report($"已保存：{file.Path}");
            }catch(Exception ex){App.Log("diagnostic-export",ex);Report("导出失败，请检查保存位置后重试。");}
            finally{KeepOpen=previousKeepOpen;_diagnosticBusy=false;if(_diagnosticButton!=null)_diagnosticButton.IsEnabled=true;}
        };
    }
    private void AddWeatherProxySettings()
    {
        var app=App.Instance;var group=Ui.Stack(7);group.Children.Add(Ui.Text("天气服务地址",14));
        var input=new TextBox{Text=_weatherProxyDraft??app.Prefs.WeatherProxyUrl,PlaceholderText="https://服务器/lumibar-weather/"};
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(input,"天气服务地址");group.Children.Add(input);
        AttachSettingsEscape(input);
        string ProxyHint()=>_weatherProxyDraft!=null?"未保存 · 连接成功后将替换当前地址。":"连接成功后保存服务地址。";
        var status=Ui.Text(ProxyHint(),11,.7);
        input.TextChanged+=(_,_)=>{_weatherProxyDraft=input.Text==app.Prefs.WeatherProxyUrl?null:input.Text;if(_weatherHealthRequest==null)status.Text=ProxyHint();};
        var apply=SettingsButton("保存并连接");var reset=SettingsButton("恢复默认");
        var page=_pageRevision;
        async Task Connect(string? url)
        {
            if(page!=_pageRevision||!IsOpen||_weatherHealthRequest!=null)return;
            if(url==null){status.Text="请检查服务地址。";return;}
            using var request=new CancellationTokenSource(TimeSpan.FromSeconds(8));
            _weatherHealthRequest=request;
            var visibility=VisibilityRevision;
            var previous=app.Prefs.WeatherProxyUrl;
            bool Current()=>ReferenceEquals(_weatherHealthRequest,request)&&page==_pageRevision&&visibility==VisibilityRevision&&IsOpen&&!app.Exiting;
            try
            {
                input.IsEnabled=apply.IsEnabled=reset.IsEnabled=false;
                status.Text="正在检查服务…";
                using var response=await WeatherService.Http.GetAsync(url+"healthz",System.Net.Http.HttpCompletionOption.ResponseHeadersRead,request.Token);
                var ready=await WeatherProxyHealth.IsConfigured(response,request.Token);
                if(!Current()||request.IsCancellationRequested)return;
                if(!ready){status.Text="服务暂未配置天气，仍使用原地址。";return;}
                if(app.Prefs.WeatherProxyUrl!=previous){status.Text="服务地址已改变，请重新连接。";return;}
                app.Prefs.WeatherProxyUrl=url;
                if(!app.PersistSettings())
                {
                    app.Prefs.WeatherProxyUrl=previous;
                    status.Text="地址保存失败，仍使用原地址。";
                    return;
                }
                input.Text=url;_weatherProxyDraft=null;
                if(previous!=url)app.ReloadWeatherProvider();
                status.Text="连接成功 · 和风天气";
            }
            catch(Exception ex)
            {
                if(Current()){status.Text="暂时无法连接，仍使用原地址。";App.Log("weather-health",ex);}
            }
            finally
            {
                if(page==_pageRevision)
                {
                    if(!Current())
                    {
                        _weatherHealthInterrupted=true;
                        status.Text=_weatherProxyDraft!=null?"未保存 · 请重新连接以保存地址。":"连接已中断 · 仍使用原地址。";
                    }
                    input.IsEnabled=apply.IsEnabled=reset.IsEnabled=true;
                }
                if(ReferenceEquals(_weatherHealthRequest,request))_weatherHealthRequest=null;
            }
        }
        apply.Click+=async(_,_)=>await Connect(WeatherProxyAddress.Normalize(input.Text));
        reset.Click+=async(_,_)=>{input.Text=WeatherProxyAddress.Default;await Connect(WeatherProxyAddress.Default);};
        var actions=Ui.Row(8);actions.Children.Add(apply);actions.Children.Add(reset);group.Children.Add(actions);group.Children.Add(status);_page.Children.Add(group);
    }
    private void AddPreview()
    {
        var group=Ui.Stack(12);var label=Ui.Text("效果预览",16);label.FontWeight=Microsoft.UI.Text.FontWeights.SemiBold;group.Children.Add(label);
        var surface=new Grid{Height=82,CornerRadius=new CornerRadius(20),Padding=new Thickness(10,10,10,10),ColumnSpacing=6,Background=Ui.Brush(ColorHelper.FromArgb(18,138,142,185))};Ui.ClipRounded(surface,20);surface.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});surface.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        RefreshPreviewGlass();
        _previewMusic=new MusicCapsuleContent(true);_previewMusic.SetActive(IsOpen);
        surface.Children.Add(new Border{Child=_previewMusic,Background=_previewGlass,CornerRadius=new CornerRadius(17),VerticalAlignment=VerticalAlignment.Center,MinHeight=40});
        var weather=Ui.Row(4);_previewWeatherGlyph=new WeatherGlyph(App.Instance.Forecast?.Code??0,App.Instance.Forecast?.IsDay,26);_previewWeatherTemperature=Ui.Text(App.Instance.Forecast is {} forecast?App.Instance.Temperature(forecast.Temperature):"—",15);weather.Children.Add(_previewWeatherGlyph);weather.Children.Add(_previewWeatherTemperature);var button=new Button{Content=weather,CornerRadius=new CornerRadius(20),BorderThickness=new Thickness(0),Padding=new Thickness(7,4,7,4),Background=_previewGlass,VerticalAlignment=VerticalAlignment.Center};
        Ui.PressFeedback(button);Ui.SoftAccentHover(button);
        button.Click+=(_,_)=>App.Instance.OpenWeather();Grid.SetColumn(button,1);surface.Children.Add(button);group.Children.Add(surface);_page.Children.Add(group);
    }
    internal void ApplyPreview(){_syncLocationSetting?.Invoke();_syncSamplePreview?.Invoke();_previewMusic?.Refresh();var f=App.Instance.Forecast;_previewWeatherGlyph?.Update(f?.Code??0,f?.IsDay);if(_previewWeatherTemperature!=null)_previewWeatherTemperature.Text=f==null?"—":App.Instance.Temperature(f.Temperature);}
    internal void UpdatePreview(){if(IsOpen)_previewMusic?.UpdateSpectrum();}
    private void AddFontPicker(string title,string? selected,Action<string?> update)
    {
        var page=_pageRevision;
        var attempt=0;
        var defaultName=title=="中文字体"?FontDefaults.ChineseDisplayName:FontDefaults.Western;
        var group=Ui.Stack(8);group.Children.Add(Ui.Text(title,16));
        var input=new AutoSuggestBox{PlaceholderText=$"默认：{defaultName}（内置），也可搜索电脑字体",Text=selected??"",
            DisplayMemberPath=nameof(InstalledFont.DisplayName),TextMemberPath=nameof(InstalledFont.DisplayName)};
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(input,title);InstalledFont[] fonts=[];
        var status=Ui.Text("",12,.78);status.Visibility=Visibility.Collapsed;
        var suggestionsRequested=false;
        string Display(string family)=>fonts.FirstOrDefault(f=>f.Family.Equals(family,StringComparison.OrdinalIgnoreCase))?.DisplayName??family;
        void Suggest(bool allowEmpty)
        {
            var query=input.Text.Trim();
            var matches=fonts.Where(f=>f.Matches(query)).Take(80).ToArray();
            input.ItemsSource=matches;
            input.IsSuggestionListOpen=matches.Length>0&&(allowEmpty||query.Length>0);
        }
        void Feedback(string message)
        {
            status.Text=message;
            status.Visibility=message.Length==0?Visibility.Collapsed:Visibility.Visible;
        }
        input.Loaded+=async(_,_)=>
        {
            try
            {
                var choices=await App.Instance.Fonts.Get();
                if(page!=_pageRevision||!input.IsLoaded)return;
                fonts=choices;
                if(attempt==0&&input.Text==selected&&selected!=null)input.Text=Display(selected);
                if(suggestionsRequested&&IsOpen&&FocusInside(input))Suggest(true);
            }
            catch(Exception ex){App.Log("settings-fonts",ex);}
        };
        _fontPickers.Add(input);
        input.TextChanged+=(_,e)=>
        {
            if(e.Reason!=AutoSuggestionBoxTextChangeReason.UserInput)return;
            ++attempt;suggestionsRequested=true;Feedback("");Suggest(true);
        };
        input.AddHandler(UIElement.PointerPressedEvent,new Microsoft.UI.Xaml.Input.PointerEventHandler((_,_)=>
        {
            suggestionsRequested=true;
            if(!input.IsSuggestionListOpen)Suggest(true);
        }),true);
        input.AddHandler(UIElement.KeyDownEvent,new Microsoft.UI.Xaml.Input.KeyEventHandler((_,e)=>
        {
            if(e.Key!=Windows.System.VirtualKey.Down||input.IsSuggestionListOpen)return;
            suggestionsRequested=true;Suggest(true);
            if(input.IsSuggestionListOpen)e.Handled=true;
        }),true);
        var currentValue=selected;
        AttachSettingsEscape(input,()=>suggestionsRequested=false);
        void Apply(string family){if(!CanCommitControl(input,page))return;var changed=!string.Equals(currentValue,family,StringComparison.OrdinalIgnoreCase);currentValue=family;input.Text=Display(family);input.IsSuggestionListOpen=false;Feedback("");if(!changed)return;update(family);App.Instance.Save();}
        input.SuggestionChosen+=(_,e)=>{if(e.SelectedItem is InstalledFont font){++attempt;Apply(font.Family);}};
        input.QuerySubmitted+=async(_,e)=>
        {
            if(!CanCommitControl(input,page))return;
            if(e.ChosenSuggestion is InstalledFont)return;
            var requested=e.QueryText.Trim();
            if(requested.Length==0)return;
            var query=++attempt;
            var visibility=VisibilityRevision;
            try
            {
                var family=await App.Instance.Fonts.Resolve(requested);
                if(query!=attempt||visibility!=VisibilityRevision||!CanCommitControl(input,page))return;
                if(family!=null)Apply(family);
                else Feedback("电脑上找不到这个字体，请从列表里选择。");
            }
            catch(Exception ex){App.Log("settings-fonts",ex);if(query==attempt&&CanCommitControl(input,page))Feedback("暂时无法读取字体，请稍后重试。");}
        };
        group.Children.Add(input);group.Children.Add(status);
        var reset=SettingsButton($"恢复默认：{defaultName}");
        reset.Click+=(_,_)=>{++attempt;currentValue=null;update(null);input.Text="";input.IsSuggestionListOpen=false;Feedback("");App.Instance.Save();};
        group.Children.Add(reset);_page.Children.Add(group);
    }
    private void ClearFontFocus(object sender,Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        for(var node=e.OriginalSource as DependencyObject;node!=null&&node!=Root;node=VisualTreeHelper.GetParent(node))
            if(node is AutoSuggestBox or TextBox or Microsoft.UI.Xaml.Controls.Primitives.ButtonBase or Slider or ToggleSwitch or ComboBox or Microsoft.UI.Xaml.Controls.Primitives.ScrollBar)return;
        FocusSelectedNavigation();
    }
    private void FocusSelectedNavigation()
    {
        foreach(var picker in _fontPickers)picker.IsSuggestionListOpen=false;
        var selected=_navButtons.FirstOrDefault(b=>(string)b.Tag==_selected);
        if(selected?.Focus(FocusState.Programmatic)==true)return;
        // The first presentation may reach here before its visual tree loads.
        var revision=VisibilityRevision;var page=_selected;
        DispatcherQueue.TryEnqueue(()=>{if(IsOpen&&VisibilityRevision==revision&&_selected==page)selected?.Focus(FocusState.Programmatic);});
    }
}
