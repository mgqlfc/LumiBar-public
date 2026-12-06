using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
namespace LumiBar;
internal sealed class RainPreview:Grid
{
    private readonly Canvas _chart=new(){Height=74};
    private readonly Forecast _forecast;
    private readonly DispatcherTimer _clock=new(){Interval=TimeSpan.FromMinutes(1)};
    private readonly TextBlock _title=Ui.Text("",13.5);
    private readonly TextBlock _probe=Ui.Text("",10,.8);
    private readonly TimeZoneInfo? _zone;
    private PrecipitationTrend? _trend;
    private DateTimeOffset _evaluatedAt;
    private int _selectedInterval=-1;
    internal RainPreview(Forecast forecast,TimeZoneInfo? zone,DateTimeOffset now)
    {
        _forecast=forecast;_zone=zone;
        _trend=Precipitation.NextHour(forecast.ShortTermPrecipitation,now);_evaluatedAt=now;
        CornerRadius=new CornerRadius(12);Padding=new Thickness(14,10,14,10);BorderThickness=new Thickness(1);
        void ApplySurface()
        {
            var dark=ActualTheme==ElementTheme.Dark;
            Background=Ui.Brush(dark?ColorHelper.FromArgb(18,255,255,255):ColorHelper.FromArgb(15,0,0,0));
            BorderBrush=Ui.Brush(dark?ColorHelper.FromArgb(26,255,255,255):ColorHelper.FromArgb(20,0,0,0));
        }
        ApplySurface();
        var grid=new Grid{ColumnSpacing=12};grid.ColumnDefinitions.Add(new(){Width=new GridLength(148)});grid.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});var words=Ui.Stack(5);words.VerticalAlignment=VerticalAlignment.Center;
        var chartHost=new ContentControl{Content=_chart,IsTabStop=true,UseSystemFocusVisuals=true,HorizontalContentAlignment=HorizontalAlignment.Stretch};
        _title.Text=Precipitation.Headline(_trend,forecast,zone);_title.FontWeight=Microsoft.UI.Text.FontWeights.SemiBold;
        words.Children.Add(_title);words.Children.Add(_probe);ResetProbe();grid.Children.Add(words);Grid.SetColumn(chartHost,1);grid.Children.Add(chartHost);Children.Add(grid);_chart.SizeChanged+=(_,_)=>Draw();ActualThemeChanged+=(_,_)=>{ApplySurface();Draw();};
        ToolTipService.SetToolTip(_probe,_trend?.PrecisionNote);
        grid.SizeChanged+=(_,e)=>
        {
            if(e.NewSize.Width<=0)return;
            var compact=e.NewSize.Width<290;
            if(compact==(grid.RowDefinitions.Count>0))return;
            if(compact)
            {
                grid.RowDefinitions.Add(new(){Height=GridLength.Auto});
                grid.RowDefinitions.Add(new(){Height=GridLength.Auto});
            }
            else grid.RowDefinitions.Clear();
            grid.RowSpacing=compact?5:0;
            grid.ColumnDefinitions[0].Width=new GridLength(compact?0:148);
            SetRow(chartHost,compact?1:0);
            SetColumn(chartHost,1);
            SetColumn(words,compact?1:0);
        };
        _chart.Background=Ui.Brush(Colors.Transparent);
        _chart.PointerMoved+=(_,args)=>ReadInterval(args.GetCurrentPoint(_chart).Position.X);
        _chart.PointerPressed+=(_,args)=>{chartHost.Focus(FocusState.Pointer);ReadInterval(args.GetCurrentPoint(_chart).Position.X);};
        _chart.PointerExited+=(_,_)=>ResetProbe();
        var keyboardTarget=chartHost;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(keyboardTarget,"逐段查看未来一小时降水，使用左右方向键");
        keyboardTarget.KeyDown+=(_,args)=>
        {
            if(_trend==null||_trend.Intervals.Count==0)return;
            if(args.Key is not (Windows.System.VirtualKey.Left or Windows.System.VirtualKey.Right or Windows.System.VirtualKey.Home or Windows.System.VirtualKey.End))return;
            _selectedInterval=args.Key switch{Windows.System.VirtualKey.Home=>0,Windows.System.VirtualKey.End=>_trend.Intervals.Count-1,Windows.System.VirtualKey.Left=>Math.Max(0,_selectedInterval-1),_=>Math.Min(_trend.Intervals.Count-1,_selectedInterval+1)};
            ShowInterval(_trend.Intervals[_selectedInterval]);args.Handled=true;
        };
        _clock.Tick+=(_,_)=>UpdateTrend();
        Unloaded+=(_,_)=>_clock.Stop();
    }

    internal void SetActive(bool active)
    {
        if(!active){_clock.Stop();return;}
        if(_clock.IsEnabled||_forecast.ShortTermPrecipitation==null)return;
        UpdateTrend();
        _clock.Start();
    }

    private void UpdateTrend()
    {
        var now=DateTimeOffset.UtcNow;
        if((now-_evaluatedAt).Duration()<TimeSpan.FromSeconds(1))return;
        _evaluatedAt=now;
        var trend=Precipitation.NextHour(_forecast.ShortTermPrecipitation,now);
        if(_trend==null&&trend==null)return;
        var previous=_trend!=null&&_selectedInterval>=0?_trend.Intervals[_selectedInterval].Start:(DateTimeOffset?)null;
        _trend=trend;
        _title.Text=Precipitation.Headline(trend,_forecast,_zone);
        ToolTipService.SetToolTip(_probe,trend?.PrecisionNote);
        _selectedInterval=previous is {} at?trend?.Intervals.FindIndex(item=>item.Start==at)??-1:-1;
        if(_selectedInterval<0)ResetProbe();else ShowInterval(trend!.Intervals[_selectedInterval]);
        Draw();
    }

    private const double MinPlotLeft=28,PlotRight=3;
    private double _plotLeft=MinPlotLeft;
    private void ResetProbe()=>_probe.Text=_trend switch
    {
        null=>"暂无分钟预报",
        {Complete:false}=>_trend.IntervalMinutes==5?"5 分钟临近预报 · 部分时段缺测":"15 分钟模式趋势 · 部分时段缺测",
        {IntervalMinutes:5}=>"5 分钟临近预报",
        _=>"15 分钟模式趋势"
    };
    private void ReadInterval(double x)
    {
        if(_trend==null)return;
        if(x<_plotLeft||x>_chart.ActualWidth-PlotRight){ResetProbe();return;}
        var at=_trend.WindowStart.AddMinutes(60*Math.Clamp((x-_plotLeft)/Math.Max(1,_chart.ActualWidth-_plotLeft-PlotRight),0,.99999));
        var interval=_trend.Intervals.FirstOrDefault(item=>item.Start<=at&&item.End>at);
        ShowInterval(interval);
    }
    private void ShowInterval(RainInterval? interval)=>_probe.Text=interval?.AmountMm is {} amount?
        $"{WeatherClock.IntervalLabel(interval,_zone)} · {amount:0.##} mm":"该时段暂无数据";
    private void Draw()
    {
        _chart.Children.Clear();var w=_chart.ActualWidth;if(w<=MinPlotLeft+PlotRight)return;const double y0=19,y1=55;
        void Text(string text,double x,double y,double width=30,TextAlignment align=TextAlignment.Left)
        {
            var label=Ui.Text(text,10,.85);label.Width=width;label.TextWrapping=TextWrapping.NoWrap;label.TextAlignment=align;
            Canvas.SetLeft(label,x);Canvas.SetTop(label,y);_chart.Children.Add(label);
        }
        var max=Math.Max(2,_trend?.Intervals.Where(x=>x!=null).Select(x=>x.AmountMm is {} mm&&double.IsFinite(mm)&&mm>=0?mm:0).DefaultIfEmpty(0).Max()??0);
        var tickNumbers=Enumerable.Range(0,3).Select(i=>Ui.Text((max*(1-i/2d)).ToString("0.#"),10,.85)).ToArray();
        foreach(var number in tickNumbers){number.TextWrapping=TextWrapping.NoWrap;number.TextAlignment=TextAlignment.Center;number.VerticalAlignment=VerticalAlignment.Top;number.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));}
        var numberWidth=Math.Ceiling(tickNumbers.Max(n=>n.DesiredSize.Width));
        var unitProbe=Ui.Text("mm",9,.85);unitProbe.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));var unitWidth=Math.Ceiling(unitProbe.DesiredSize.Width);
        var x0=_plotLeft=Math.Max(MinPlotLeft,numberWidth+unitWidth+4);
        var width=w-x0-PlotRight;
        if(width<=0)return;
        for(int i=0;i<3;i++){
            var y=y0+i*(y1-y0)/2;var tick=new Grid{Width=numberWidth+unitWidth};
            tick.ColumnDefinitions.Add(new(){Width=new GridLength(numberWidth)});tick.ColumnDefinitions.Add(new(){Width=new GridLength(unitWidth)});
            tick.Children.Add(tickNumbers[i]);var unit=Ui.Text("mm",9,.85);unit.TextWrapping=TextWrapping.NoWrap;unit.VerticalAlignment=VerticalAlignment.Top;unit.Margin=new Thickness(0,tickNumbers[i].BaselineOffset-unitProbe.BaselineOffset,0,0);Grid.SetColumn(unit,1);tick.Children.Add(unit);
            tick.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
            Canvas.SetLeft(tick,x0-4-tick.Width);Canvas.SetTop(tick,y-tick.DesiredSize.Height/2-.5);_chart.Children.Add(tick);
            var line=new Line{X1=x0,X2=w,Y1=y,Y2=y,Stroke=Ui.Brush(ColorHelper.FromArgb(20,128,128,128)),StrokeThickness=1};_chart.Children.Add(line);
        }
        Text("现在",x0,59);Text("30 分钟",x0+width/2-22,59,44,TextAlignment.Center);Text("60 分钟",Math.Max(0,w-46),59,46,TextAlignment.Right);
        var segments=_trend==null?Array.Empty<RainInterval[]>():Precipitation.KnownSegments(_trend);
        if(segments.Count==0){Text("暂无数据",x0+20,25,100);return;}
        double X(DateTimeOffset at)=>x0+width*Math.Clamp((at-_trend!.WindowStart).TotalMinutes/60,0,1);
        double Y(double amount)=>y1-amount/max*(y1-y0);
        foreach(var segment in segments)
        {
            var points=segment.Select(interval=>new Point(X(interval.End),Y(interval.AmountMm!.Value)))
                .Prepend(new Point(X(segment[0].Start),Y(segment[0].AmountMm!.Value))).ToArray();
            PathFigure Curve()
            {
                var figure=new PathFigure{StartPoint=points[0]};
                for(var i=1;i<points.Length;i++){var a=points[i-1];var b=points[i];var dx=(b.X-a.X)/3;figure.Segments.Add(new BezierSegment{Point1=new(a.X+dx,a.Y),Point2=new(b.X-dx,b.Y),Point3=b});}
                return figure;
            }
            var area=Curve();area.IsClosed=true;
            area.Segments.Add(new LineSegment{Point=new(points[^1].X,y1)});area.Segments.Add(new LineSegment{Point=new(points[0].X,y1)});
            _chart.Children.Add(new Microsoft.UI.Xaml.Shapes.Path{Data=new PathGeometry{Figures={area}},Fill=AccentTheme.Area(70)});
            _chart.Children.Add(new Microsoft.UI.Xaml.Shapes.Path{Data=new PathGeometry{Figures={Curve()}},
                Stroke=AccentTheme.ReadableInk(ActualTheme==ElementTheme.Dark),StrokeThickness=1.6});
        }
    }
}
