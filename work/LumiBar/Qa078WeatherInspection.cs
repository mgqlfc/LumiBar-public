using System.Collections;
using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace LumiBar;

public partial class App
{
    private async Task InspectQa078Weather()
    {
        var isolated=Environment.GetEnvironmentVariable("LUMIBAR_DATA_DIR");
        var normal=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LumiBar");
        if(!FrontendBackend||string.IsNullOrWhiteSpace(isolated)||
            string.Equals(Path.GetFullPath(isolated),Path.GetFullPath(normal),StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Weather QA requires a separate isolated frontend-backend data directory.");
        var results=new List<object>();var passed=true;var elapsed=Stopwatch.StartNew();
        void Record(string name,bool pass,object detail){passed&=pass;results.Add(new{name,pass,detail});}
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
        object Field(object owner,string name)=>owner.GetType().GetField(name,flags)?.GetValue(owner)
            ??throw new InvalidOperationException($"QA field missing: {name}");
        void Invoke(object owner,string method,params object?[] arguments)=>
            (owner.GetType().GetMethod(method,flags)??throw new InvalidOperationException($"QA method missing: {method}")).Invoke(owner,arguments);
        void Click(Button button)
        {
            if(FrameworkElementAutomationPeer.CreatePeerForElement(button)?.GetPattern(PatternInterface.Invoke) is not IInvokeProvider action)
                throw new InvalidOperationException($"QA action unavailable: {AutomationProperties.GetName(button)}");
            action.Invoke();
        }
        object View(WeatherCenterView center,DateTime day)=>((IDictionary)Field(center,"_indexDayViews"))[day]
            ??throw new InvalidOperationException("The selected day has no rendered view.");
        StackPanel BodyOf(object view)=>(StackPanel)view.GetType().GetProperty("Body")!.GetValue(view)!;
        Button[] ButtonsOf(object view)=>((IDictionary)view.GetType().GetProperty("Buttons")!.GetValue(view)!).Values.Cast<Button>().ToArray();
        static IEnumerable<FrameworkElement> Descendants(DependencyObject node)
        {
            for(var i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
            {
                var child=VisualTreeHelper.GetChild(node,i);
                if(child is FrameworkElement element)yield return element;
                foreach(var nested in Descendants(child))yield return nested;
            }
        }
        try
        {
            Prefs.City=new("界面验收",39.9,116.4,"中国","Asia/Shanghai");
            Prefs.Theme="Dark";Prefs.Animations=false;Prefs.AutoLocateCity=false;
            Prefs.ShowMusic=false;Prefs.ShowWeather=false;Prefs.AutoLyrics=false;
            var now=DateTimeOffset.UtcNow;var zone=WeatherClock.Zone(Prefs.City.TimeZone);
            var today=WeatherClock.Today(now,zone);
            var forecast=new Forecast(8,5,3,66,14.1,45,20,
                Enumerable.Range(1,24).Select(i=>new HourForecast(WeatherClock.Local(now.AddHours(i),zone),8+i*.05,3,20,
                    FeelsLike:5+i*.05,ForecastTime:now.AddHours(i))).ToList(),
                Enumerable.Range(0,10).Select(i=>new DayForecast(today.AddDays(i),3,12,3,20)).ToList(),
                now.LocalDateTime,83,24,51,null,"界面预览",HourlyTimeZone:zone?.Id,ObservedAt:now,AqiStandard:"CN AQI");
            var names=new[]{"运动","洗车","穿衣","钓鱼","紫外线","旅游","花粉","舒适度","感冒","空气","扩散","太阳镜","防晒","晾晒","交通","护肤"};
            var indices=Enumerable.Range(0,3).SelectMany(day=>names.Select((name,i)=>
                new WeatherLifeIndex(today.AddDays(day),(i+1).ToString(),name,i==4?"弱":"适宜",$"{name} · 第{day+1}天的静态验收说明。"))).ToArray();
            var details=new WeatherDetails(forecast,indices,[],Enumerable.Range(0,3).Select(day=>
                new WeatherAirPoint(new DateTimeOffset(today.AddDays(day).AddHours(12),TimeSpan.FromHours(8)),83+day,"CN AQI","良",null)).ToArray());
            Forecast=forecast;WeatherStatus="上次更新 "+WeatherClock.Local(now,zone).ToString("HH:mm");
            ApplyTheme(true);WeatherWindow.KeepOpen=true;WeatherWindow.Render();
            var dpi=Native.GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(WeatherWindow))/96d;
            Native.Place(WeatherWindow,100,80,(int)Math.Round(520*dpi),(int)Math.Round(720*dpi));
            WeatherWindow.ShowSurface(false,false);await Task.Delay(180);
            Invoke(WeatherWindow,"SetCenter",true,1);
            var center=(WeatherCenterView)Field(WeatherWindow,"_center");
            center.Refresh(Prefs.City,forecast,details,null,false);center.Jump(1,true);await Task.Delay(220);
            var first=View(center,today);var firstBody=BodyOf(first);var firstButtons=ButtonsOf(first);
            var stage=(WeatherBodyStage)Field(center,"_indexBodyStage");
            var header=((Border)Field(center,"_indexAirHeaderHost")).Child;
            Record("Static three-day fixtures render sixteen real life-index buttons in the visible stage",
                firstButtons.Length==16&&firstBody.IsLoaded&&firstBody.ActualWidth>0&&stage.IsCurrent(firstBody),
                new{count=firstButtons.Length,firstBody.IsLoaded,firstBody.ActualWidth,firstBody.ActualHeight});

            var selected=firstButtons[0];var grid=(Grid)VisualTreeHelper.GetParent(selected);
            var originalRows=grid.RowDefinitions.Count;
            Click(selected);await Task.Delay(90);
            Record("Expanding a life index retains every button and adds just its detail row",
                ReferenceEquals(View(center,today),first)&&ButtonsOf(first).SequenceEqual(firstButtons)&&
                grid.Children.Count==17&&grid.RowDefinitions.Count==originalRows+1&&
                Descendants(grid).OfType<TextBlock>().Any(text=>text.Text.Contains("第1天的静态验收说明",StringComparison.Ordinal)),
                new{gridRows=grid.RowDefinitions.Count,children=grid.Children.Count});
            Click(selected);await Task.Delay(70);
            Record("Collapsing the same index removes its drawer without extra row spacing or button replacement",
                grid.RowDefinitions.Count==originalRows&&grid.Children.Count==16&&ButtonsOf(first).SequenceEqual(firstButtons),
                new{gridRows=grid.RowDefinitions.Count,children=grid.Children.Count});
            Click(firstButtons[1]);await Task.Delay(60);Click(firstButtons[4]);await Task.Delay(70);
            Record("Moving the expanded index replaces only the drawer and keeps a single detail row",
                grid.Children.Count==17&&grid.RowDefinitions.Count==originalRows+1&&ButtonsOf(first).SequenceEqual(firstButtons),
                new{gridRows=grid.RowDefinitions.Count,children=grid.Children.Count});

            var pickers=(Button[])Field(center,"_indexButtons");
            Click(pickers[1]);await Task.Delay(90);var second=View(center,today.AddDays(1));
            Click(pickers[2]);await Task.Delay(90);Click(pickers[0]);await Task.Delay(100);
            Record("Returning to a date reuses its body, buttons and current-air header",
                ReferenceEquals(View(center,today),first)&&ButtonsOf(View(center,today)).SequenceEqual(firstButtons)&&
                ReferenceEquals(((Border)Field(center,"_indexAirHeaderHost")).Child,header)&&grid.Children.Count==16,
                new{cached=((IDictionary)Field(center,"_indexDayViews")).Count,stageChildren=stage.Children.Count});
            Record("Each of the three dates owns a bounded independent body",
                ((IDictionary)Field(center,"_indexDayViews")).Count==3&&!ReferenceEquals(first,second),
                new{cached=((IDictionary)Field(center,"_indexDayViews")).Count});

            Prefs.Animations=true;
            for(var i=0;i<9;i++){Click(pickers[(i+1)%3]);await Task.Delay(18);}
            await Task.Delay(600);
            var activeBody=BodyOf(View(center,today));
            Record("Rapid animated date reversals settle to one loaded body with no duplicate parents",
                stage.Children.Count==1&&stage.IsCurrent(activeBody)&&activeBody.IsLoaded&&activeBody.ActualWidth>0&&
                ((IDictionary)Field(center,"_indexDayViews")).Count<=3,
                new{stageChildren=stage.Children.Count,activeBody.IsLoaded,activeBody.ActualWidth});
            Prefs.Animations=false;

            var beforeTheme=View(center,today);
            WeatherWindow.Root.RequestedTheme=ElementTheme.Light;await Task.Delay(160);
            center.Refresh(Prefs.City,forecast,details,null,false);await Task.Delay(90);
            Record("Theme changes rebuild the cached day using the new actual theme",
                !ReferenceEquals(View(center,today),beforeTheme)&&center.ActualTheme==ElementTheme.Light,
                new{theme=center.ActualTheme.ToString(),cached=((IDictionary)Field(center,"_indexDayViews")).Count});
            var beforeFont=View(center,today);
            Prefs.WesternFontFamily=Prefs.WesternFontFamily=="Segoe UI"?"Arial":"Segoe UI";WeatherWindow.ApplyFont();
            center.Refresh(Prefs.City,forecast,details,null,false);await Task.Delay(90);
            Record("Font preference changes invalidate cached text and icons instead of retaining stale typography",
                !ReferenceEquals(View(center,today),beforeFont)&&BodyOf(View(center,today)).IsLoaded,
                new{font=Prefs.WesternFontFamily});
            var beforeSize=View(center,today);Prefs.LyricsFontSize=Prefs.LyricsFontSize==30?28:30;
            center.Refresh(Prefs.City,forecast,details,null,false);await Task.Delay(70);
            Record("Text-size preference changes invalidate the cached style snapshot",
                !ReferenceEquals(View(center,today),beforeSize),new{size=Prefs.LyricsFontSize});

            var beforeData=View(center,today);
            var refreshed=details with{Indices=indices.Select(item=>item.Date.Date==today&&item.Type=="1"?
                item with{Text="更新后的指数说明，确认真实正文换新。"}:item).ToArray()};
            center.Refresh(Prefs.City,forecast,refreshed,null,false);await Task.Delay(80);
            var updated=View(center,today);Click(ButtonsOf(updated)[0]);await Task.Delay(80);
            Record("New detail data replaces stale bodies and displays the updated explanation",
                !ReferenceEquals(updated,beforeData)&&Descendants(BodyOf(updated)).OfType<TextBlock>().Any(text=>text.Text=="更新后的指数说明，确认真实正文换新。"),
                new{changed=!ReferenceEquals(updated,beforeData)});
            var beforeCity=updated;
            center.Refresh(Prefs.City with{Name="另一验收城市",Latitude=40},forecast,refreshed,null,false);await Task.Delay(80);
            Record("Changing cities invalidates cached cards even when the supplied data objects are shared",
                !ReferenceEquals(View(center,today),beforeCity),new{changed=!ReferenceEquals(View(center,today),beforeCity)});

            for(var i=0;i<3;i++)
            {
                WeatherWindow.HideImmediately();await Task.Delay(25);WeatherWindow.ShowSurface(false,false);
                Invoke(WeatherWindow,"SetCenter",true,1);center.Refresh(Prefs.City,forecast,refreshed,null,false);
                center.Jump(1,true);await Task.Delay(100);
            }
            Record("Repeated hide and reopen keeps exactly one correctly parented life-index body",
                stage.Children.Count==1&&stage.IsCurrent(BodyOf(View(center,today)))&&ButtonsOf(View(center,today)).Length==16,
                new{stageChildren=stage.Children.Count,cached=((IDictionary)Field(center,"_indexDayViews")).Count});
            var backIcon=(FontIcon)Field(WeatherWindow,"_backToggleIcon");var backText=(TextBlock)Field(WeatherWindow,"_backToggleText");
            var backButton=(Button)Field(WeatherWindow,"_centerToggle");
            var scroller=(ScrollViewer)Field(center,"_scroll");
            scroller.ChangeView(null,0,null,true);
            await Task.Delay(60);
            var canScroll=scroller.ScrollableHeight>30;
            if(canScroll)scroller.ChangeView(null,30,null,true);
            await Task.Delay(100);
            Record("Weather detail hides its vertical scrollbar while still scrolling",
                scroller.VerticalScrollBarVisibility==ScrollBarVisibility.Hidden&&
                scroller.VerticalScrollMode==ScrollMode.Enabled&&canScroll&&scroller.VerticalOffset>=29,
                new{scroller.ScrollableHeight,scroller.VerticalOffset});
            typeof(WeatherWindow).GetField("_centerToggleHovered",flags)!.SetValue(WeatherWindow,false);
            Invoke(WeatherWindow,"UpdateCenterToggle",false,false);
            var resting=Math.Abs(backIcon.Opacity-.64)<.001&&Math.Abs(backText.Opacity-.64)<.001;
            typeof(WeatherWindow).GetField("_centerToggleHovered",flags)!.SetValue(WeatherWindow,true);
            Invoke(WeatherWindow,"UpdateCenterToggle",false,false);
            Record("The confirmed return geometry and resting/hover caption opacity are preserved",
                resting&&backIcon.Opacity==1&&backText.Opacity==1&&backButton.Width==48&&backButton.Height==46,
                new{resting,backButton.Width,backButton.Height});
        }
        catch(Exception ex){Record("Weather inspection completes without an exception",false,new{error=ex.ToString()});}
        finally
        {
            File.WriteAllText(Path.Combine(Preferences.DataPath,"qa078-weather-result.json"),
                JsonSerializer.Serialize(new{pass=passed,elapsedMs=elapsed.ElapsedMilliseconds,results},new JsonSerializerOptions{WriteIndented=true}));
            Exiting=true;WeatherWindow.HideImmediately();Exit();Environment.Exit(passed?0:1);
        }
    }
}
