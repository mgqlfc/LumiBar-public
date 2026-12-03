using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace LumiBar;

internal sealed partial class SettingsWindow
{
    private Panel? _highlightedSetting;
    private Brush? _settingBackground;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _settingHighlightTimer;

    protected override bool ShouldDismissOnEscape()=>
        Root.XamlRoot==null||FocusManager.GetFocusedElement(Root.XamlRoot) is not (TextBox or AutoSuggestBox);

    private sealed record SearchItem(string Page,string Name,string Aliases)
    {
        internal string Label=>$"{Name}  ·  {Page}";
    }
    private static readonly SearchItem[] SearchItems=
    [
        new("常规","登录后启动","自启动 开机 startup"),
        new("常规","关闭设置后留在托盘","后台 退出"),
        new("常规","导出诊断","日志 bug"),
        new("常规","打开数据目录","日志 文件夹 配置"),
        new("常规","退出 LumiBar","关闭程序"),
        new("外观","主题","浅色 深色 暗色 亮色 dark light"),
        new("外观","强调色","配色 糖果 accent"),
        new("外观","玻璃密度","透明度 亚克力"),
        new("外观","封面着色","专辑 光晕"),
        new("外观","动态光效","动画 动效"),
        new("外观","着色浓度","透明 强度"),
        new("外观","封面饱和度","颜色 饱和"),
        new("外观","中文字体","苹方 思源 font"),
        new("外观","西文字体","英文字体 Geist font"),
        new("任务栏","全屏时隐藏","Fullscreen"),
        new("任务栏","音乐胶囊宽度","尺寸 大小"),
        new("任务栏","胶囊间距","间隔"),
        new("任务栏","天气胶囊","Lite weather"),
        new("任务栏","音乐胶囊","Lite music"),
        new("任务栏","Windows 任务栏设置","系统 托盘"),
        new("天气","自动定位城市","GPS Wi-Fi 当前位置"),
        new("天气","天气来源","和风 数据源 Open-Meteo"),
        new("天气","天气服务地址","代理 URL"),
        new("天气","温度单位","摄氏 华氏"),
        new("天气","风速单位","公里 米 km/h"),
        new("天气","更新间隔","刷新频率 分钟"),
        new("天气","选择城市 / 自动定位","收藏 城市搜索"),
        new("天气","立即更新天气","手动 刷新"),
        new("音乐与歌词","歌词管理","TTML LRC 导入 导出 编辑 批量 匹配"),
        new("音乐与歌词","自动查找歌词","LRCLIB 歌词来源"),
        new("音乐与歌词","浏览器仅信网站地址","网页 视频 browser"),
        new("音乐与歌词","自动补逐字歌词","AMLL 卡拉OK TTML"),
        new("音乐与歌词","胶囊两行歌词","常驻 双行 卡拉 OK 译文 暂停"),
        new("音乐与歌词","背景频谱","可视化 FFT 音效"),
        new("音乐与歌词","频谱响应","灵敏度"),
        new("音乐与歌词","歌词字号","字大小 字体"),
        new("音乐与歌词","打开音乐浮窗","详情 播放器"),
        new("插件","恢复内置界面","Antigravity 前端"),
        new("插件","打开前端扩展目录","插件目录 打开文件夹"),
        new("插件","打开旧版插件目录","旧插件目录"),
        new("关于","制作人","作者 Ma Guanqun Codex"),
        new("关于","在 GitHub 查看 LumiBar","开源 仓库"),
    ];

    private void AddSettingsSearch(Grid header)
    {
        var box=new AutoSuggestBox{PlaceholderText="搜索设置",QueryIcon=new SymbolIcon(Symbol.Find),
            Width=188,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,42,0)};
        AutomationProperties.SetName(box,"搜索设置");
        var status=Ui.Text("没有找到设置项",10,.85);status.Visibility=Visibility.Collapsed;
        status.HorizontalAlignment=HorizontalAlignment.Right;
        var search=Ui.Stack(1);search.HorizontalAlignment=HorizontalAlignment.Right;
        search.VerticalAlignment=VerticalAlignment.Center;search.Margin=new Thickness(0,0,42,0);
        box.Margin=new Thickness(0);search.Children.Add(box);search.Children.Add(status);
        header.SizeChanged+=(_,e)=>box.Width=Math.Clamp(e.NewSize.Width-190,104,198);
        void ShowSearchStatus(bool missing)
        {
            status.Visibility=missing?Visibility.Visible:Visibility.Collapsed;
            Body.RowDefinitions[0].Height=new GridLength(missing?67:54);
            AutomationProperties.SetHelpText(box,missing?status.Text:"");
        }
        SearchItem[] matches=[];
        box.TextChanged+=(_,args)=>
        {
            if(args.Reason!=AutoSuggestionBoxTextChangeReason.UserInput)return;
            var terms=box.Text.Trim().Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
            matches=terms.Length==0?[]:SearchItems.Where(item=>terms.All(term=>
                $"{item.Name} {item.Page} {item.Aliases}".Contains(term,StringComparison.OrdinalIgnoreCase)))
                .OrderByDescending(item=>item.Name.Equals(box.Text.Trim(),StringComparison.OrdinalIgnoreCase))
                .ThenByDescending(item=>item.Name.StartsWith(box.Text.Trim(),StringComparison.OrdinalIgnoreCase)).Take(8).ToArray();
            box.ItemsSource=matches.Select(item=>item.Label).ToArray();
            box.IsSuggestionListOpen=matches.Length>0;
            ShowSearchStatus(terms.Length>0&&matches.Length==0);
        };
        box.QuerySubmitted+=(_,args)=>
        {
            var chose=args.ChosenSuggestion as string;
            var match=chose==null?matches.FirstOrDefault():matches.FirstOrDefault(item=>item.Label==chose);
            if(match==null)return;
            box.Text="";matches=[];box.IsSuggestionListOpen=false;ShowSearchStatus(false);
            Render(match.Page);
            DispatcherQueue.TryEnqueue(()=>BringSettingIntoView(match));
        };
        var key=new KeyboardAccelerator{Key=VirtualKey.F,Modifiers=VirtualKeyModifiers.Control};
        key.Invoked+=(_,args)=>{box.Focus(FocusState.Programmatic);if(matches.Length>0)box.IsSuggestionListOpen=true;args.Handled=true;};
        Root.KeyboardAccelerators.Add(key);
        box.AddHandler(UIElement.PointerPressedEvent,new PointerEventHandler((_,_)=>
        {
            if(matches.Length>0&&!box.IsSuggestionListOpen)box.IsSuggestionListOpen=true;
        }),true);
        AttachSettingsEscape(box,()=>
        {
            box.Text="";matches=[];box.ItemsSource=null;ShowSearchStatus(false);
        });
        header.Children.Add(search);
    }

    private bool FocusInside(Control scope)
    {
        if(Root.XamlRoot is not {} root)return false;
        for(var focused=FocusManager.GetFocusedElement(root) as DependencyObject;focused!=null;focused=VisualTreeHelper.GetParent(focused))
            if(ReferenceEquals(focused,scope))return true;
        return false;
    }

    private void AttachSettingsEscape(Control scope,Action? beforeLeave=null)
    {
        bool composing=false,compositionEnded=false;
        TextBox? observedInput=null;
        static TextBox? FindTextBox(DependencyObject node)
        {
            for(var i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
            {
                var child=VisualTreeHelper.GetChild(node,i);
                if(child is TextBox input)return input;
                if(FindTextBox(child) is {} nested)return nested;
            }
            return null;
        }
        scope.Loaded+=(_,_)=>
        {
            var input=scope as TextBox??FindTextBox(scope);
            if(input==null||ReferenceEquals(input,observedInput))return;
            observedInput=input;
            input.TextCompositionStarted+=(_,_)=>{composing=true;compositionEnded=false;};
            input.TextCompositionEnded+=(_,_)=>
            {
                composing=false;compositionEnded=true;
                DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low,()=>compositionEnded=false);
            };
        };
        scope.AddHandler(UIElement.KeyDownEvent,new KeyEventHandler((_,args)=>
        {
            if(args.Key!=VirtualKey.Escape||args.Handled||composing||compositionEnded)return;
            if(scope is AutoSuggestBox {IsSuggestionListOpen:true} suggest)suggest.IsSuggestionListOpen=false;
            else{beforeLeave?.Invoke();FocusSelectedNavigation();}
            args.Handled=true;
        }),true);
    }

    private void BringSettingIntoView(SearchItem match)
    {
        static bool Contains(DependencyObject element,string name)
        {
            if(AutomationProperties.GetName(element)==name||element is TextBlock label&&label.Text==name)return true;
            if(element is Panel panel)return panel.Children.Any(child=>Contains(child,name));
            if(element is Border {Child:DependencyObject child})return Contains(child,name);
            return element switch
            {
                ContentControl {Content:string caption}=>caption==name,
                ContentControl {Content:DependencyObject content}=>Contains(content,name),
                _=>false
            };
        }
        if(_selected!=match.Page)return;
        var target=_page.Children.OfType<FrameworkElement>().FirstOrDefault(element=>Contains(element,match.Name));
        if(target==null)return;
        static Control? FindFocusable(DependencyObject element)
        {
            if(element is FrameworkElement {Visibility:Visibility.Collapsed})return null;
            if(element is Control {IsEnabled:true,IsTabStop:true} control)return control;
            for(var i=0;i<VisualTreeHelper.GetChildrenCount(element);i++)
                if(FindFocusable(VisualTreeHelper.GetChild(element,i)) is {} child)return child;
            return null;
        }
        FindFocusable(target)?.Focus(FocusState.Programmatic);
        target.StartBringIntoView(new BringIntoViewOptions{AnimationDesired=App.Instance.Prefs.Animations,VerticalAlignmentRatio=.3});
        if(target is Panel panel)
        {
            _settingHighlightTimer?.Stop();
            RestoreSettingHighlight();
            _highlightedSetting=panel;_settingBackground=panel.Background;
            panel.Background=Ui.AccentBrush(31);
            if(_settingHighlightTimer==null)
            {
                _settingHighlightTimer=DispatcherQueue.CreateTimer();
                _settingHighlightTimer.IsRepeating=false;
                _settingHighlightTimer.Interval=TimeSpan.FromMilliseconds(1500);
                _settingHighlightTimer.Tick+=(_,_)=>RestoreSettingHighlight();
            }
            _settingHighlightTimer.Start();
        }
    }
    private void RestoreSettingHighlight()
    {
        if(_highlightedSetting!=null)_highlightedSetting.Background=_settingBackground;
        _highlightedSetting=null;_settingBackground=null;
    }
}
