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
using Microsoft.UI.Xaml.Media.Imaging;
using Ellipse=Microsoft.UI.Xaml.Shapes.Ellipse;
using Line=Microsoft.UI.Xaml.Shapes.Line;
using Windows.Graphics.Imaging;
using Windows.Security.Cryptography;
using Windows.Storage.Streams;

namespace LumiBar;

public partial class App
{
    internal static async Task CaptureInspectionImage(FrameworkElement visual,string path)
    {
        var image=new RenderTargetBitmap();
        await image.RenderAsync(visual);
        CryptographicBuffer.CopyToByteArray(await image.GetPixelsAsync(),out var pixels);
        using var stream=new InMemoryRandomAccessStream();
        var encoder=await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId,stream);
        encoder.SetPixelData(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Premultiplied,(uint)image.PixelWidth,
            (uint)image.PixelHeight,96,96,pixels);
        await encoder.FlushAsync();
        stream.Seek(0);
        using var file=File.Create(path);
        await stream.AsStreamForRead().CopyToAsync(file);
    }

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
        Task Capture(string name)=>CaptureInspectionImage(WeatherWindow.Root,Path.Combine(Preferences.DataPath,name));
        bool SolarMarker(WeatherCenterView view)
        {
            var corona=Descendants(view).OfType<Ellipse>().FirstOrDefault(shape=>shape.Width==20&&shape.Fill is RadialGradientBrush);
            if(corona?.Fill is not RadialGradientBrush glow||
               VisualTreeHelper.GetParent(corona) is not Canvas canvas)return false;
            var core=canvas.Children.OfType<Ellipse>().FirstOrDefault(shape=>shape.Width==8);
            return core?.Fill is SolidColorBrush ink&&ink.Color.R==255&&ink.Color.G>=245&&ink.Color.B>=220&&
                glow.GradientStops[^1].Color.A==0&&Math.Abs(Canvas.GetLeft(corona)+10-Canvas.GetLeft(core)-4)<.01;
        }
        bool EqualRangeMarker(FrameworkElement root)
        {
            var ratio=TemperaturePalette.Position(7,3,12);
            return Descendants(root).OfType<Border>().Any(marker=>
                VisualTreeHelper.GetParent(marker) is Canvas track&&Math.Abs(track.ActualHeight-5)<.5&&track.ActualWidth>20&&
                marker.Background is SolidColorBrush ink&&ink.Color==TemperaturePalette.At(ratio)&&
                Math.Abs(marker.ActualWidth-4)<.5&&Math.Abs(Canvas.GetLeft(marker)+marker.ActualWidth/2-track.ActualWidth*ratio)<.5);
        }
        try
        {
            Prefs.City=new("界面验收",39.9,116.4,"中国","Asia/Shanghai");
            Prefs.Theme="Dark";Prefs.Animations=false;Prefs.AutoLocateCity=false;
            Prefs.ShowMusic=false;Prefs.ShowWeather=false;Prefs.AutoLyrics=false;
            var now=DateTimeOffset.UtcNow;var zone=WeatherClock.Zone(Prefs.City.TimeZone);
            var today=WeatherClock.Today(now,zone);
            var astro=new WeatherAstro(now.AddHours(-2).ToString("O"),now.AddHours(4).ToString("O"),null,null,null);
            var showers=new PrecipitationSeries(now,"和风天气","5 分钟临近预报",
                Enumerable.Range(0,12).Select(i=>new RainInterval(now.AddMinutes(5*i),now.AddMinutes(5*(i+1)),
                    i is 3 or 4 ? .12 : 0){Type=i is 3 or 4 ? "rain" : null}).ToList());
            var forecast=new Forecast(8,5,3,66,14.1,45,20,
                Enumerable.Range(1,24).Select(i=>new HourForecast(WeatherClock.Local(now.AddHours(i),zone),8+i*.05,3,20,
                    FeelsLike:5+i*.05,ForecastTime:now.AddHours(i))).ToList(),
                Enumerable.Range(0,10).Select(i=>new DayForecast(today.AddDays(i),i==0?7:3,i==0?7:12,3,20,Astro:i==0?astro:null)).ToList(),
                now.LocalDateTime,83,24,51,null,"界面预览",ShortTermPrecipitation:showers,HourlyTimeZone:zone?.Id,ObservedAt:now,AqiStandard:"CN AQI");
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
            var palette=new[]{"4799FF","6B97FD","8596F9","9995F2","AA96EA","D58ED6","F48BB1","FF9585","FFA54F"};
            string Hex(Windows.UI.Color color)=>$"{color.R:X2}{color.G:X2}{color.B:X2}";
            var anchors=TemperaturePalette.Stops(0,1).Select(stop=>Hex(stop.Color)).ToArray();
            Record("The temperature ramp matches the nine agreed colors",anchors.SequenceEqual(palette),anchors);
            var narrow=TemperaturePalette.Stops(.71,.79).ToArray();
            var reversed=TemperaturePalette.Stops(.79,.71).ToArray();
            Record("Short and descending slices retain the original pink stop",
                narrow.Length==3&&reversed.Length==3&&Hex(narrow[1].Color)=="F48BB1"&&narrow.Select(s=>s.Color).SequenceEqual(reversed.Select(s=>s.Color).Reverse()),
                narrow.Select(stop=>new{stop.Offset,color=Hex(stop.Color)}));
            Record("Equal temperatures use a single middle color and small spans retain both ends",
                TemperaturePalette.Range(.5,.5) is SolidColorBrush flat&&Hex(flat.Color)=="AA96EA"&&
                TemperaturePalette.Position(7,7,7)==.5&&TemperaturePalette.Position(8,7,8)==1,
                new{flat=Hex(TemperaturePalette.At(.5))});
            await Capture("t42-temperature-dark.png");
            var precipitation=Descendants(WeatherWindow.Root).OfType<RainPreview>().FirstOrDefault();
            var rainTexts=precipitation==null?Array.Empty<TextBlock>():Descendants(precipitation).OfType<TextBlock>().ToArray();
            Record("The live rain card explains minutes and rain intensity with the bundled Chinese font",
                rainTexts.Any(t=>t.Text.Contains("分钟",StringComparison.Ordinal)&&t.Text.Contains("小雨",StringComparison.Ordinal)&&
                    t.Inlines.OfType<Microsoft.UI.Xaml.Documents.Run>().Any(run=>run.FontFamily.Source.Contains("OPPOSans4.ttf",StringComparison.Ordinal))),
                rainTexts.Where(t=>t.Text.Contains("小雨",StringComparison.Ordinal)).Select(t=>t.Text).ToArray());
            var rainChart=precipitation==null?null:Descendants(precipitation).OfType<Canvas>().FirstOrDefault();
            var ticks=rainChart?.Children.OfType<Grid>().ToArray()??[];
            var rules=rainChart?.Children.OfType<Line>().ToArray()??[];
            var offsets=ticks.Zip(rules,(tick,rule)=>Canvas.GetTop(tick)+tick.ActualHeight/2-rule.Y1).ToArray();
            Record("All millimetre labels align to their rules at the raised optical centre",
                offsets.Length==3&&offsets.All(offset=>Math.Abs(offset+.5)<.4),offsets);
            var chart=Descendants(WeatherWindow.Root).OfType<HourlyForecastView>().FirstOrDefault();
            var chartNodes=chart==null?Array.Empty<string>():Descendants(chart).OfType<Ellipse>()
                .Select(node=>node.Stroke).OfType<SolidColorBrush>().Select(node=>Hex(node.Color)).ToArray();
            Record("A native narrow-temperature forecast uses the cold and warm colors on its nodes",
                chartNodes.Contains(palette[0])&&chartNodes.Contains(palette[^1]),chartNodes);
            Record("Overview draws the equal-temperature marker at the true position",EqualRangeMarker(WeatherWindow.Root),new{low=7,high=7});
            Invoke(WeatherWindow,"SetCenter",true,1);
            var center=(WeatherCenterView)Field(WeatherWindow,"_center");
            center.Refresh(Prefs.City,forecast,details,null,false);center.Jump(2,true);await Task.Delay(220);
            Record("Ten-day detail renders a warm white sun and a transparent-edged corona in dark mode",
                SolarMarker(center),new{theme=center.ActualTheme.ToString()});
            Record("Ten-day detail draws the same equal-temperature marker",EqualRangeMarker(center),new{low=7,high=7});
            await Capture("t42-sun-dark.png");
            WeatherWindow.Root.RequestedTheme=ElementTheme.Light;await Task.Delay(150);
            center.Refresh(Prefs.City,forecast,details,null,false);center.Jump(2,true);await Task.Delay(160);
            Record("The warm white sun and soft corona render on the light theme",
                center.ActualTheme==ElementTheme.Light&&SolarMarker(center),new{theme=center.ActualTheme.ToString()});
            await Capture("t42-sun-light.png");
            Invoke(WeatherWindow,"SetCenter",false,0);await Task.Delay(160);
            await Capture("t42-temperature-light.png");
            WeatherWindow.Root.RequestedTheme=ElementTheme.Dark;await Task.Delay(120);
            Invoke(WeatherWindow,"SetCenter",true,1);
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
