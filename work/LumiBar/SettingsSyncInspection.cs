using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Windowing;
namespace LumiBar;

internal sealed partial class SettingsWindow
{
    internal void InspectSettingsPage(string page,int? tab=null)=>Render(page,tab);
    internal Dictionary<string,double> InspectSettingsRanges()=>InspectSettingsRangeControls().ToDictionary(s=>AutomationProperties.GetName(s),s=>s.Value);
    internal (int Colors,int ColorRows,double ViewportWidth) InspectAppearanceWidth()=>
        (_accentOptions.Count,_accentOptions.Select(Grid.GetRow).Distinct().Count(),_pageScroll.ViewportWidth);
    internal byte InspectPreviewGlassAlpha()=>_previewGlass.Color.A;
    internal List<FrameworkElement> InspectSettingsElements(DependencyObject? scope=null)
    {
        var elements=new List<FrameworkElement>();var seen=new HashSet<DependencyObject>();
        void Visit(DependencyObject node)
        {
            if(!seen.Add(node))return;
            if(node is FrameworkElement element)elements.Add(element);
            if(node is Panel panel)foreach(var child in panel.Children)Visit(child);
            if(node is Border {Child:{} borderChild})Visit(borderChild);
            if(node is ContentControl {Content:DependencyObject content})Visit(content);
            for(var i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)Visit(VisualTreeHelper.GetChild(node,i));
        }
        Visit(scope??Root);return elements;
    }
    internal (string Page,int Tab,bool Found) InspectSettingsSearch(string query,string name)
    {
        _settingsSearch!.Text=query;UpdateSettingsSuggestions(query);
        var target=_settingsSearchMatches.FirstOrDefault(item=>item.Name==name);
        if(target!=null)NavigateToSettingsSearchItem(target);
        return (_selected,_activeSettingsTab,target!=null);
    }
    internal (bool Focused,bool Highlighted,bool OtherHighlighted) InspectExactSetting(string name,string other)
    {
        var controls=InspectSettingsElements(_page).OfType<Control>().ToArray();
        var target=controls.FirstOrDefault(control=>AutomationProperties.GetName(control)==name);
        var marked=(DependencyObject?)_highlightedSetting??_highlightedControl;
        var highlighted=marked==null?[]:InspectSettingsElements(marked);
        return(target!=null&&FocusInside(target),
            highlighted.Any(element=>AutomationProperties.GetName(element)==name),
            highlighted.Any(element=>AutomationProperties.GetName(element)==other));
    }
    internal (bool Sidebar,bool Stretch,bool Focused,int Rows,double StatusHeight) InspectSettingsSearchLayout()
    {
        var sidebar=InspectSettingsElements(_nav).Contains(_settingsSearch!);
        return(sidebar,_settingsSearch!.HorizontalAlignment==HorizontalAlignment.Stretch,FocusInside(_settingsSearch),Body.RowDefinitions.Count,_settingsSearchStatus!.ActualHeight);
    }
    internal (string Status,int Rows) InspectSettingsSearchMiss()
    {
        _settingsSearch!.Text="zzzz-no-setting-0781";UpdateSettingsSuggestions(_settingsSearch.Text);
        return(_settingsSearchStatus!.Text,Body.RowDefinitions.Count);
    }
    internal (double Gap,bool NoBlankFeedback,string? Fill) InspectSettingsIdleSearch()
    {
        var search=_settingsSearch!;
        var heading=(FrameworkElement)_nav.Children[1];
        var bottom=search.TransformToVisual(_nav).TransformPoint(new Windows.Foundation.Point(0,search.ActualHeight)).Y;
        var top=heading.TransformToVisual(_nav).TransformPoint(new Windows.Foundation.Point()).Y;
        var textbox=InspectSettingsElements(search).OfType<TextBox>().FirstOrDefault();
        return(top-bottom,_settingsSearchStatus!.Visibility==Visibility.Collapsed,
            (textbox?.Background as SolidColorBrush)?.Color.ToString());
    }
    internal void InspectOpenLongSuggestion()
    {
        _settingsSearch!.Focus(FocusState.Programmatic);
        _settingsSearch.Text="关闭设置后留在托盘";
        UpdateSettingsSuggestions(_settingsSearch.Text);
    }
    internal (bool Wraps,bool HasDestination,double Height) InspectLongSuggestion()
    {
        var popup=VisualTreeHelper.GetOpenPopupsForXamlRoot(Root.XamlRoot);
        var suggestion=popup.Where(item=>item.Child!=null)
            .SelectMany(item=>InspectSettingsElements(item.Child)).OfType<TextBlock>()
            .FirstOrDefault(text=>text.Text.StartsWith("关闭设置后留在托盘\n",StringComparison.Ordinal));
        return(suggestion?.TextWrapping==TextWrapping.Wrap&&suggestion.TextTrimming==TextTrimming.None,
            suggestion?.Text.EndsWith("常规",StringComparison.Ordinal)==true,suggestion?.ActualHeight??0);
    }
    internal void InspectSettingsClearSearch(){_settingsSearch!.Text="";UpdateSettingsSuggestions("");}
    internal (bool Duplicate,bool DirectTabs,bool FixedPreview,double PreviewY,double BodyY,int Tabs) InspectSettingsHeader()
    {
        var title=_selected switch{"天气"=>"天气胶囊","音乐与歌词"=>"音乐胶囊",_=>_selected};
        var duplicate=InspectSettingsElements(_page).OfType<TextBlock>().Any(t=>t.Text==title&&t.FontSize>=22);
        var parent=VisualTreeHelper.GetParent(_settingsTabs) as Panel;
        var direct=parent!=null&&parent.Children.FirstOrDefault()==_settingsTabs;
        var previewY=_settingsPreviewHost.TransformToVisual(Root).TransformPoint(new Windows.Foundation.Point()).Y;
        var bodyY=_pageScroll.TransformToVisual(Root).TransformPoint(new Windows.Foundation.Point()).Y;
        return(duplicate,direct,!InspectSettingsElements(_page).Contains(_settingsPreviewHost),previewY,bodyY,_settingsTabs.Children.Count);
    }
    internal object? InspectSettingsPreviewIdentity()=>_settingsPreviewHost.Children.FirstOrDefault();
    internal (bool InlineVersion,bool SingleGitHub,bool ExternalIcon) InspectAboutHero()
    {
        var elements=InspectSettingsElements(_page);
        var version=$" ({typeof(App).Assembly.GetName().Version?.ToString(3)})";
        var heading=elements.OfType<TextBlock>().FirstOrDefault(text=>
            text.Inlines.OfType<Microsoft.UI.Xaml.Documents.Run>().FirstOrDefault()?.Text=="LumiBar");
        var links=elements.OfType<Button>().Where(button=>AutomationProperties.GetName(button)=="在 GitHub 查看 LumiBar").ToArray();
        var card=links.Length==1&&VisualTreeHelper.GetParent(links[0]) is Grid hero&&
            Grid.GetColumn(links[0])==1&&InspectSettingsElements(hero).Contains(heading!);
        return(heading?.Inlines.OfType<Microsoft.UI.Xaml.Documents.Run>().Any(run=>run.Text==version)==true,card,
            links.Length==1&&InspectSettingsElements(links[0]).OfType<FontIcon>().Any(icon=>icon.Glyph=="\uE8A7"));
    }
    internal (bool HeaderRemoved,bool HasContent,string[] LargeText) InspectTablessSettings()
    {
        var largeText=InspectSettingsElements(_page).OfType<TextBlock>()
            .Where(text=>text.FontSize>=20&&text.Visibility==Visibility.Visible)
            .Select(text=>text.Text).ToArray();
        var headerRemoved=_settingsHeader.Visibility==Visibility.Collapsed&&
            VisualTreeHelper.GetParent(_settingsHeader) is Grid grid&&grid.RowDefinitions[0].ActualHeight<.5;
        return(headerRemoved,_page.Children.OfType<FrameworkElement>().Any(item=>item.Visibility==Visibility.Visible),largeText);
    }
    internal void InspectSettingsRefreshPreview()=>RefreshIndependentPreview();
    internal void InspectSettingsScrollBottom()=>_pageScroll.ChangeView(null,_pageScroll.ScrollableHeight,null,true);
    internal (bool Reachable,double Height,double Viewport,double Offset,double Scrollable) InspectSettingsBodyEnd()
    {
        var last=_page.Children.OfType<FrameworkElement>().LastOrDefault(element=>element.Visibility==Visibility.Visible);
        var bottom=last==null?0:last.TransformToVisual(_pageScroll).TransformPoint(new Windows.Foundation.Point(0,last.ActualHeight)).Y;
        return(last!=null&&bottom<=_pageScroll.ActualHeight+1&&bottom>=0,_page.ActualHeight,_pageScroll.ViewportHeight,_pageScroll.VerticalOffset,_pageScroll.ScrollableHeight);
    }
    internal List<Slider> InspectSettingsRangeControls()
    {
        var values=new List<Slider>();var seen=new HashSet<DependencyObject>();
        void Visit(DependencyObject node){
            if(!seen.Add(node))return;
            if(node is Slider slider)values.Add(slider);
            if(node is Panel panel)foreach(var child in panel.Children)Visit(child);
            if(node is Border border&&border.Child!=null)Visit(border.Child);
            if(node is ContentControl content&&content.Content is DependencyObject childContent)Visit(childContent);
            for(var i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)Visit(VisualTreeHelper.GetChild(node,i));
        }
        Visit(Body);return values;
    }
}
public partial class App
{
    private async Task InspectSettingsSync()
    {
        var results=new List<object>();var passed=true;
        void Record(string name,bool ok,object detail){results.Add(new{name,pass=ok,detail});passed&=ok;}
        try{
            ApplyTheme(true);SettingsWindow.KeepOpen=true;
            // The constructor created a hidden settings page from the initial
            // profile. Simulate an external preference update before showing it.
            SettingsWindow.InspectSettingsPage("外观",1);
            Prefs.GlassOpacity=.82;Prefs.LyricsFontSize=31;Prefs.Sensitivity=1.7;Prefs.Save();Save(persist:false);
            OpenSettings();await Task.Delay(450);
            var searchLayout=SettingsWindow.InspectSettingsSearchLayout();
            Record("Sidebar search stretches without stealing startup focus",searchLayout.Sidebar&&searchLayout.Stretch&&!searchLayout.Focused&&searchLayout.Rows==2,new{searchLayout.Sidebar,searchLayout.Stretch,searchLayout.Focused,searchLayout.Rows});
            var idleSearch=SettingsWindow.InspectSettingsIdleSearch();
            Record("Idle search uses the grey fill and keeps its gap to navigation compact",
                idleSearch.NoBlankFeedback&&idleSearch.Gap is >=0 and <=13&&idleSearch.Fill is "#FFEBEAF0" or "#FF373842",
                new{idleSearch.Gap,idleSearch.NoBlankFeedback,idleSearch.Fill});
            var desktop=SettingsWindow.AppWindow.Presenter as OverlappedPresenter;
            var settingsHandle=WinRT.Interop.WindowNative.GetWindowHandle(SettingsWindow);
            var nativeTopmost=((long)Native.GetWindowLong(settingsHandle,-20)&8L)!=0;
            Record("Settings is a normal resizable desktop host with a task-switcher entry",SettingsWindow.IsDesktopHost&&SettingsWindow.AppWindow.IsShownInSwitchers&&desktop is {IsResizable:true,IsMinimizable:true,IsMaximizable:true,IsAlwaysOnTop:false}&&!nativeTopmost,
                new{SettingsWindow.IsDesktopHost,SettingsWindow.AppWindow.IsShownInSwitchers,nativeTopmost,presenterTopmost=desktop?.IsAlwaysOnTop,resizable=desktop?.IsResizable});
            var ranges=SettingsWindow.InspectSettingsRanges();
            Record("Hidden appearance page reads current external density",ranges.TryGetValue("玻璃密度",out var density)&&Math.Abs(density-.82)<1e-8,new{shown=density,actual=Prefs.GlassOpacity});
            Record("Showing appearance does not write stale density",Math.Abs(Prefs.GlassOpacity-.82)<1e-8,new{actual=Prefs.GlassOpacity});

            SettingsWindow.InspectSettingsPage("音乐与歌词",1);await Task.Delay(200);SettingsWindow.HideImmediately();
            Prefs.LyricsFontSize=29;Prefs.Sensitivity=2.1;Prefs.Save();Save(persist:false);
            OpenSettings();await Task.Delay(450);ranges=SettingsWindow.InspectSettingsRanges();
            Record("Reopened music page reads external lyric size",ranges.TryGetValue("歌词字号",out var size)&&size==29,new{shown=size,actual=Prefs.LyricsFontSize});
            var oldRanges=SettingsWindow.InspectSettingsRangeControls();
            SettingsWindow.InspectSettingsPage("音乐与歌词",0);await Task.Delay(200);ranges=SettingsWindow.InspectSettingsRanges();
            Record("Reopened music page reads external spectrum response",ranges.TryGetValue("频谱响应",out var response)&&Math.Abs(response-2.1)<1e-8,new{shown=response,actual=Prefs.Sensitivity});
            Record("Showing music does not write stale numeric preferences",Prefs.LyricsFontSize==29&&Math.Abs(Prefs.Sensitivity-2.1)<1e-8,new{Prefs.LyricsFontSize,Prefs.Sensitivity});

            // Keep old managed controls alive after leaving their page, as a
            // queued native ValueChanged callback can do during page removal.
            oldRanges.AddRange(SettingsWindow.InspectSettingsRangeControls());
            SettingsWindow.InspectSettingsPage("外观",1);await Task.Delay(120);
            foreach(var old in oldRanges)old.Value=old.Minimum;
            await Task.Delay(350);
            Record("Detached controls cannot overwrite current preferences",Prefs.LyricsFontSize==29&&Math.Abs(Prefs.Sensitivity-2.1)<1e-8,new{Prefs.LyricsFontSize,Prefs.Sensitivity});
            var saved=Preferences.Load();Record("Persisted values survive page lifecycle",Math.Abs(saved.GlassOpacity-.82)<1e-8&&saved.LyricsFontSize==29&&Math.Abs(saved.Sensitivity-2.1)<1e-8,new{saved.GlassOpacity,saved.LyricsFontSize,saved.Sensitivity});
            var currentDensity=SettingsWindow.InspectSettingsRangeControls().Single(s=>AutomationProperties.GetName(s)=="玻璃密度");
            currentDensity.Value=.69;await Task.Delay(350);saved=Preferences.Load();
            Record("A live current-page edit still previews and persists",Math.Abs(Prefs.GlassOpacity-.69)<1e-8&&Math.Abs(saved.GlassOpacity-.69)<1e-8,new{actual=Prefs.GlassOpacity,saved=saved.GlassOpacity});
            SettingsWindow.HideImmediately();currentDensity.Value=.35;await Task.Delay(350);saved=Preferences.Load();
            Record("A hidden current-page callback cannot overwrite settings",Math.Abs(Prefs.GlassOpacity-.69)<1e-8&&Math.Abs(saved.GlassOpacity-.69)<1e-8,new{actual=Prefs.GlassOpacity,saved=saved.GlassOpacity});

            OpenSettings();await Task.Delay(250);
            var shownRevision=SettingsWindow.VisibilityRevision;
            OpenSettings();
            Record("Opening already visible settings does not replay its reveal",
                shownRevision==SettingsWindow.VisibilityRevision,new{before=shownRevision,after=SettingsWindow.VisibilityRevision});

            var glassAlpha=SettingsWindow.InspectPreviewGlassAlpha();
            var glass=SettingsWindow.InspectSettingsRangeControls().Single(s=>AutomationProperties.GetName(s)=="玻璃密度");
            glass.Value=.85;
            await Task.Delay(350);
            var denser=SettingsWindow.InspectPreviewGlassAlpha();
            Record("Live glass preview changes density",denser>glassAlpha,new{before=glassAlpha,after=denser});
            var windowSize=SettingsWindow.AppWindow.Size;
            var scale=Math.Max(1,Native.GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(SettingsWindow))/96d);
            var work=DisplayArea.GetFromWindowId(SettingsWindow.AppWindow.Id,DisplayAreaFallback.Primary).WorkArea;
            var minimumWidth=Math.Min(work.Width,(int)Math.Round(LumiBar.SettingsWindow.DesktopMinimumWidth*scale));
            var minimumHeight=Math.Min(work.Height,(int)Math.Round(LumiBar.SettingsWindow.DesktopMinimumHeight*scale));
            SettingsWindow.AppWindow.Resize(new Windows.Graphics.SizeInt32(Math.Max(200,minimumWidth-80),Math.Max(180,minimumHeight-80)));await Task.Delay(150);
            var belowMinimum=SettingsWindow.AppWindow.Size;
            Record("Desktop presenter minimum dimensions use physical monitor pixels",desktop?.PreferredMinimumWidth==minimumWidth&&desktop?.PreferredMinimumHeight==minimumHeight,
                new{expectedWidth=minimumWidth,expectedHeight=minimumHeight,actualWidth=desktop?.PreferredMinimumWidth,actualHeight=desktop?.PreferredMinimumHeight,programmaticResizeClamped=belowMinimum.Width>=minimumWidth&&belowMinimum.Height>=minimumHeight});
            SettingsWindow.InspectSettingsPage("外观",0);await Task.Delay(150);
            var wide=SettingsWindow.InspectAppearanceWidth();
            SettingsWindow.AppWindow.Resize(new Windows.Graphics.SizeInt32(minimumWidth,minimumHeight));
            await Task.Delay(300);
            var narrow=SettingsWindow.InspectAppearanceWidth();
            var actualSize=SettingsWindow.AppWindow.Size;
            Record("Desktop minimum preserves all nine accents and a readable body",
                narrow.Colors==9&&narrow.ViewportWidth>=380&&actualSize.Width>=minimumWidth&&actualSize.Height>=minimumHeight,
                new{wide.Colors,wide.ColorRows,narrowColors=narrow.Colors,narrowRows=narrow.ColorRows,narrowViewport=narrow.ViewportWidth,width=actualSize.Width/scale,height=actualSize.Height/scale});
            var originalMusicWidth=Prefs.MusicWidth;Prefs.MusicWidth=340;
            SettingsWindow.InspectSettingsPage("音乐与歌词",0);SettingsWindow.InspectSettingsRefreshPreview();await Task.Delay(200);
            var previewElements=SettingsWindow.InspectSettingsElements();
            var previewRoot=previewElements.Single(element=>AutomationProperties.GetName(element)=="音乐胶囊独立预览");
            var previewCapsule=previewElements.Single(element=>AutomationProperties.GetName(element)=="音乐预览胶囊");
            var previewMusic=previewElements.OfType<MusicCapsuleContent>().Single();
            var previewModes=previewElements.OfType<Button>().Where(button=>AutomationProperties.GetName(button).StartsWith("音乐",StringComparison.Ordinal)&&AutomationProperties.GetName(button).EndsWith("预览",StringComparison.Ordinal)).ToArray();
            var previewModeBounds=previewModes.Select(button=>{var point=button.TransformToVisual(previewRoot).TransformPoint(new Windows.Foundation.Point());return new{point.X,point.Y,button.ActualWidth,button.ActualHeight};}).ToArray();
            var previewCapsuleRight=previewCapsule.TransformToVisual(previewRoot).TransformPoint(new Windows.Foundation.Point(previewCapsule.ActualWidth,0)).X;
            Record("Maximum 340 DIP music preview stays unscaled with both mode buttons reachable at minimum size",
                Math.Abs(previewMusic.ActualWidth-340)<.1&&previewModes.Length==2&&previewModeBounds.All(bound=>bound.X>=previewCapsuleRight+1&&bound.Y>=0&&bound.ActualWidth>=20&&bound.X+bound.ActualWidth<=previewRoot.ActualWidth+1&&bound.Y+bound.ActualHeight<=previewRoot.ActualHeight+1),
                new{bodyWidth=previewMusic.ActualWidth,previewWidth=previewRoot.ActualWidth,previewHeight=previewRoot.ActualHeight,previewCapsuleRight,modes=previewModeBounds});
            Prefs.MusicWidth=originalMusicWidth;SettingsWindow.InspectSettingsRefreshPreview();
            SettingsWindow.InspectSettingsPage("音乐与歌词",0);await Task.Delay(150);
            var controls=SettingsWindow.InspectSettingsRangeControls();
            controls.Single(s=>AutomationProperties.GetName(s)=="频谱响应").Value=.5+7*.1;
            await Task.Delay(350);
            SettingsWindow.InspectSettingsPage("音乐与歌词",1);await Task.Delay(150);
            SettingsWindow.InspectSettingsRangeControls().Single(s=>AutomationProperties.GetName(s)=="歌词字号").Value=Math.BitDecrement(26);
            await Task.Delay(400);
            saved=Preferences.Load();
            Record("Slider saves the displayed step without stray decimals",
                Prefs.Sensitivity==1.2&&saved.Sensitivity==1.2&&Prefs.LyricsFontSize==26&&saved.LyricsFontSize==26,
                new{Prefs.Sensitivity,Prefs.LyricsFontSize,savedSensitivity=saved.Sensitivity,savedLyricsFontSize=saved.LyricsFontSize});
            Prefs.Spectrum=false;SettingsWindow.InspectSettingsPage("音乐与歌词",0);await Task.Delay(150);
            var sensitivity=SettingsWindow.InspectSettingsRangeControls().Single(s=>AutomationProperties.GetName(s)=="频谱响应");
            Record("Disabled spectrum also disables its response slider without losing its value",!sensitivity.IsEnabled&&Math.Abs(sensitivity.Value-1.2)<.001,new{sensitivity.IsEnabled,sensitivity.Value});
            Prefs.CoverGlow=false;SettingsWindow.InspectSettingsPage("外观",1);await Task.Delay(150);
            var colors=SettingsWindow.InspectSettingsRangeControls().Where(s=>AutomationProperties.GetName(s) is "着色浓度" or "封面饱和度").ToArray();
            Record("Disabled cover glow disables both color sliders",colors.Length==2&&colors.All(s=>!s.IsEnabled),new{count=colors.Length});
            foreach(var item in new[]{
                (Query:"中文字体",Name:"中文字体",Page:"外观",Tab:2),
                (Query:"显示天气胶囊",Name:"显示天气胶囊",Page:"天气",Tab:0),
                (Query:"选择城市",Name:"选择城市 / 自动定位",Page:"天气",Tab:1),
                (Query:"天气服务地址",Name:"天气服务地址",Page:"天气",Tab:2),
                (Query:"显示音乐胶囊",Name:"显示音乐胶囊",Page:"音乐与歌词",Tab:0),
                (Query:"音乐胶囊宽度",Name:"音乐胶囊宽度",Page:"音乐与歌词",Tab:0),
                (Query:"自动补逐字歌词",Name:"自动补逐字歌词",Page:"音乐与歌词",Tab:1)})
            {
                var route=SettingsWindow.InspectSettingsSearch(item.Query,item.Name);await Task.Delay(180);
                Record($"Sidebar search routes {item.Name} to its exact tab",route.Found&&route.Page==item.Page&&route.Tab==item.Tab,new{route.Found,route.Page,route.Tab});
            }
            var rowsBefore=SettingsWindow.InspectSettingsSearchLayout().Rows;
            Prefs.CoverGlow=true;
            foreach(var (name,other) in new[]{("西文字体","中文字体"),("封面饱和度","玻璃密度")})
            {
                SettingsWindow.InspectSettingsSearch(name,name);await Task.Delay(160);
                var exact=SettingsWindow.InspectExactSetting(name,other);
                Record($"Search focuses and highlights only {name}",exact.Focused&&exact.Highlighted&&!exact.OtherHighlighted,exact);
            }
            SettingsWindow.InspectOpenLongSuggestion();await Task.Delay(160);
            var longSuggestion=SettingsWindow.InspectLongSuggestion();
            Record("Long search suggestion renders its name and destination on multiple lines",
                longSuggestion.Wraps&&longSuggestion.HasDestination&&longSuggestion.Height>=26,
                new{longSuggestion.Wraps,longSuggestion.HasDestination,longSuggestion.Height});
            var miss=SettingsWindow.InspectSettingsSearchMiss();await Task.Delay(100);
            var statusHeight=SettingsWindow.InspectSettingsSearchLayout().StatusHeight;
            Record("Unknown search stays inline without changing shell rows",miss.Status=="没有找到设置项"&&miss.Rows==rowsBefore&&statusHeight>=12.5,new{miss.Status,miss.Rows,statusHeight});
            SettingsWindow.InspectSettingsClearSearch();
            foreach(var page in new[]{"外观","天气","音乐与歌词"})
            {
                SettingsWindow.InspectSettingsPage(page,0);await Task.Delay(120);
                var header=SettingsWindow.InspectSettingsHeader();
                Record($"{page} starts directly with tabs and no duplicate page title",!header.Duplicate&&header.DirectTabs&&header.Tabs==(page=="音乐与歌词"?2:3),new{header.Duplicate,header.DirectTabs,header.Tabs});
                if(page=="外观")continue;
                var preview=SettingsWindow.InspectSettingsPreviewIdentity();
                for(var iteration=0;iteration<4;iteration++)SettingsWindow.InspectSettingsPage(page,iteration%2);
                await Task.Delay(160);
                var after=SettingsWindow.InspectSettingsHeader();
                Record($"{page} preview is pinned and reused across tab rebuilds",preview!=null&&ReferenceEquals(preview,SettingsWindow.InspectSettingsPreviewIdentity())&&after.FixedPreview&&Math.Abs(header.PreviewY-after.PreviewY)<1&&after.BodyY>after.PreviewY,new{after.FixedPreview,after.PreviewY,after.BodyY});
            }
            foreach(var page in new[]{"常规","任务栏","插件","关于","plugin-menu:inspection-offline"})
            {
                SettingsWindow.InspectSettingsPage(page);await Task.Delay(120);
                var layout=SettingsWindow.InspectTablessSettings();
                Record($"{page} starts at usable content without a large heading or reserved header",
                    layout.HeaderRemoved&&layout.HasContent&&layout.LargeText.Length==0,
                    new{layout.HeaderRemoved,layout.HasContent,layout.LargeText});
            }
            foreach(var page in new[]{("外观",1),("天气",2),("音乐与歌词",1),("关于",0)})
            {
                SettingsWindow.InspectSettingsPage(page.Item1,page.Item2);await Task.Delay(140);
                SettingsWindow.InspectSettingsScrollBottom();await Task.Delay(140);
                var end=SettingsWindow.InspectSettingsBodyEnd();
                Record($"{page.Item1} final content remains reachable at desktop minimum",end.Reachable&&end.Viewport>=120,new{end.Reachable,end.Height,end.Viewport,end.Offset,end.Scrollable});
            }
            var authors=SettingsWindow.InspectSettingsElements().OfType<TextBlock>().Select(t=>t.Text).ToArray();
            Record("About names all three contributors",new[]{"Ma Guanqun","Codex","Antigravity"}.All(authors.Contains),new{authors=authors.Where(t=>t is "Ma Guanqun" or "Codex" or "Antigravity").ToArray()});
            var assets=Path.Combine(AppContext.BaseDirectory,"Assets","Fonts");
            var font=new System.Windows.Media.GlyphTypeface(new Uri(Path.Combine(assets,"OPPOSans4.ttf")));
            Record("About credits OPPO Sans 4.0 and the bundled Windows font contains Chinese glyphs",
                authors.Contains("使用 OPPO Sans 4.0 字体")&&font.FamilyNames.Values.Contains("OPPO Sans 4.0")&&
                "中文雨雪".All(character=>font.CharacterToGlyphMap.ContainsKey(character))&&
                File.Exists(Path.Combine(assets,"OPPOSans4-LICENSE.txt")),
                new{families=font.FamilyNames.Values.ToArray(),font.CharacterToGlyphMap.Count});
            var about=SettingsWindow.InspectAboutHero();
            Record("About places the bracketed version beside the product and has one external GitHub button",
                about.InlineVersion&&about.SingleGitHub&&about.ExternalIcon,about);
            SettingsWindow.AppWindow.Resize(windowSize);
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            var hovered=typeof(WeatherWindow).GetField("_centerToggleHovered",flags)!;
            var update=typeof(WeatherWindow).GetMethod("UpdateCenterToggle",flags)!;
            var backText=(TextBlock)typeof(WeatherWindow).GetField("_backToggleText",flags)!.GetValue(WeatherWindow)!;
            var backIcon=(FontIcon)typeof(WeatherWindow).GetField("_backToggleIcon",flags)!.GetValue(WeatherWindow)!;
            hovered.SetValue(WeatherWindow,false);update.Invoke(WeatherWindow,[false,false]);
            Record("The resting return caption and glyph are translucent",Math.Abs(backText.Opacity-.64)<.001&&Math.Abs(backIcon.Opacity-.64)<.001,new{backText.Opacity});
            hovered.SetValue(WeatherWindow,true);update.Invoke(WeatherWindow,[false,false]);
            Record("The hovered return caption and glyph retain their full opacity",backText.Opacity==1&&backIcon.Opacity==1,new{backText.Opacity});
            hovered.SetValue(WeatherWindow,false);
            _lyricManager = new LyricLibraryWindow();
            await _lyricManager.Show(SettingsWindow, locate:false);
            var settingsMaterial = SettingsWindow.DesktopGlass!;
            var libraryMaterial = _lyricManager.DesktopGlass;
            var originalBackdrop = SettingsWindow.SystemBackdrop;
            foreach (var theme in new[] { "Light", "Dark" })
            {
                Prefs.Theme = theme;
                ApplyTheme(true);
                await Task.Delay(160);
                var matches = true;
                var samples = new List<double>();
                for (var step = 0; step <= 18; step++)
                {
                    Prefs.GlassOpacity = GlassDensity.Minimum + (GlassDensity.Maximum - GlassDensity.Minimum) * step / 18;
                    PreviewGlass();
                    samples.Add(settingsMaterial.Wash.Opacity);
                    matches &= Math.Abs(settingsMaterial.Wash.Opacity - libraryMaterial.Wash.Opacity) < .001;
                }
                var actual = (SettingsWindow.Root.ActualTheme).ToString();
                var washColor = ((SolidColorBrush)settingsMaterial.Wash.Background).Color;
                var libraryColor = ((SolidColorBrush)libraryMaterial.Wash.Background).Color;
                var accent = (LinearGradientBrush)settingsMaterial.Glow.Background;
                var libraryAccent = (LinearGradientBrush)libraryMaterial.Glow.Background;
                var settingsDither = settingsMaterial.Dither.Opacity;
                var libraryDither = libraryMaterial.Dither.Opacity;
                var expectedDither = theme == "Light" ? .18 : .65;
                var sameBackdrop = originalBackdrop is DesktopAcrylicBackdrop
                    && ReferenceEquals(originalBackdrop, SettingsWindow.SystemBackdrop)
                    && _lyricManager.SystemBackdrop is DesktopAcrylicBackdrop;
                Record($"{theme} native acrylic parity across changing density",
                    matches && actual == theme && washColor == libraryColor
                    && Math.Abs(settingsDither - expectedDither) < .001
                    && Math.Abs(libraryDither - expectedDither) < .001
                    && accent.GradientStops[0].Color.A == libraryAccent.GradientStops[0].Color.A
                    && sameBackdrop,
                    new { actual, wash = washColor.ToString(), libraryWash = libraryColor.ToString(), samples,
                        matches, settingsDither, libraryDither, sameBackdrop,
                        accentAlpha = accent.GradientStops[0].Color.A, libraryAccentAlpha = libraryAccent.GradientStops[0].Color.A });
            }
        }catch(Exception ex){Record("Inspection completes",false,new{error=ex.ToString()});}
        finally{
            File.WriteAllText(Path.Combine(Preferences.DataPath,"settings-sync-result.json"),JsonSerializer.Serialize(new{pass=passed,results},new JsonSerializerOptions{WriteIndented=true}));
            Exiting=true;SettingsWindow.HideImmediately();Exit();Environment.Exit(passed?0:1);
        }
    }
}
