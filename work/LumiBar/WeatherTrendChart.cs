using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;
using Path=Microsoft.UI.Xaml.Shapes.Path;

namespace LumiBar;

internal readonly record struct TrendAxisOptions(
    bool AllowNegative=true,
    bool AnchorZero=false,
    double? HardMax=null,
    double DefaultZeroMax=10);

internal sealed class WeatherTrendChart : Canvas
{
    private readonly double?[] _values;
    private readonly string[] _times;
    private readonly string _unit;
    private readonly double?[]? _secondary;
    private readonly bool _independentSecondary;
    private readonly TrendAxisOptions _primaryAxis,_secondaryAxis;
    private readonly Color _primaryLight,_primaryDark,_secondaryLight,_secondaryDark;
    private readonly bool _hasSecondaryData;
    private int _selected;
    private readonly Ellipse _supportMarker=new(){Width=7,Height=7,IsHitTestVisible=false,StrokeThickness=1.5};
    private readonly Ellipse _marker=new(){Width=10,Height=10,IsHitTestVisible=false,StrokeThickness=2};
    private readonly Line _guide=new(){StrokeThickness=1,StrokeDashArray=[3,3],IsHitTestVisible=false};
    private Point?[] _points=[],_supportPoints=[];
    private const double Top=14,Bottom=22;
    private double _left=40,_right=10;
    internal event Action<int>? SelectionChanged;
    internal event Action<int>? PointClicked;
    internal event Action? PointerLeft;
    internal bool HasSecondaryData=>_hasSecondaryData;

    internal WeatherTrendChart(
        double?[] values,
        string[] times,
        string unit,
        double?[]? secondary=null,
        Color? primaryLight=null,
        Color? primaryDark=null,
        Color? secondaryLight=null,
        Color? secondaryDark=null,
        bool independentSecondary=false,
        TrendAxisOptions? primaryAxis=null,
        TrendAxisOptions? secondaryAxis=null)
    {
        _values=values;_times=times;_unit=unit;_secondary=secondary;Height=136;
        _independentSecondary=independentSecondary;
        _primaryAxis=primaryAxis??new TrendAxisOptions();
        _secondaryAxis=secondaryAxis??new TrendAxisOptions();
        _hasSecondaryData=_secondary!=null&&_secondary.Take(_values.Length).Any(v=>v is {} n&&double.IsFinite(n));
        _primaryLight=primaryLight??ColorHelper.FromArgb(255,217,119,6);
        _primaryDark=primaryDark??ColorHelper.FromArgb(255,251,191,36);
        _secondaryLight=secondaryLight??ColorHelper.FromArgb(255,37,93,172);
        _secondaryDark=secondaryDark??ColorHelper.FromArgb(255,147,197,253);
        Background=Ui.Brush(Colors.Transparent);
        SizeChanged+=(_,_)=>Draw();ActualThemeChanged+=(_,_)=>Draw();
        PointerMoved+=(_,args)=>SelectAt(args.GetCurrentPoint(this).Position.X,clicked:false);
        PointerPressed+=(_,args)=>SelectAt(args.GetCurrentPoint(this).Position.X,clicked:true);
        PointerExited+=(_,_)=>PointerLeft?.Invoke();
    }

    private void SelectAt(double x,bool clicked)
    {
        if(_values.Length==0||!double.IsFinite(x)||ActualWidth<=_left+_right)return;
        var width=ActualWidth-_left-_right;
        var fraction=Math.Clamp((x-_left)/width,0,1);
        var index=(int)Math.Round(fraction*(_values.Length-1));
        if(clicked)PointClicked?.Invoke(index);
        else if(index!=_selected)SelectionChanged?.Invoke(index);
    }

    internal void ShowPoint(int index)
    {
        _selected=index;
        MoveMarker();
    }

    private void MoveMarker()
    {
        if(_selected<0||_selected>=_points.Length||ActualWidth<=_left+_right)return;
        var x=_left+(ActualWidth-_left-_right)*_selected/Math.Max(1,_values.Length-1);
        _guide.X1=_guide.X2=x;
        _guide.Y1=Top;
        _guide.Y2=Height-Bottom;
        _guide.Visibility=_selected==0?Visibility.Collapsed:Visibility.Visible;
        MoveDot(_marker,_points[_selected]);
        MoveDot(_supportMarker,_supportPoints[_selected]);
    }

    private static void MoveDot(Ellipse dot,Point? position)
    {
        dot.Visibility=position.HasValue?Visibility.Visible:Visibility.Collapsed;
        if(position is not {} point)return;
        SetLeft(dot,point.X-dot.Width/2);
        SetTop(dot,point.Y-dot.Height/2);
    }

    private static double[] MonotonicSlopes(IReadOnlyList<Point> points)
    {
        var n=points.Count;
        var slopes=new double[n];
        if(n<2)return slopes;
        var secants=new double[n-1];
        for(var i=0;i<n-1;i++)
        {
            var dx=points[i+1].X-points[i].X;
            secants[i]=dx>1e-6?(points[i+1].Y-points[i].Y)/dx:0;
        }
        slopes[0]=secants[0];
        slopes[n-1]=secants[n-2];
        for(var i=1;i<n-1;i++)
        {
            if(secants[i-1]*secants[i]<=0)slopes[i]=0;
            else slopes[i]=2/(1/secants[i-1]+1/secants[i]);
        }
        return slopes;
    }

    private void Draw()
    {
        Children.Clear();
        _points=new Point?[_values.Length];
        _supportPoints=new Point?[_values.Length];
        if(ActualWidth<=50)return;
        var height=Height-Top-Bottom;
        var floor=Height-Bottom;

        var primaryFinite=_values.OfType<double>().Where(double.IsFinite).ToArray();
        var secondaryFinite=_hasSecondaryData?_secondary!.Take(_values.Length).OfType<double>().Where(double.IsFinite).ToArray():[];
        if(primaryFinite.Length==0&&secondaryFinite.Length==0)
        {
            var empty=Ui.Text("这一指标暂无逐时数据",12,.72);
            empty.Width=ActualWidth;
            empty.TextAlignment=TextAlignment.Center;
            Place(empty,0,Top+height/2-8);
            return;
        }

        var shared=!_independentSecondary&&secondaryFinite.Length>0;
        var primaryRange=WeatherCenterModel.ComputeAxisRange(
            shared?primaryFinite.Concat(secondaryFinite):primaryFinite,
            _primaryAxis.AllowNegative,_primaryAxis.AnchorZero,_primaryAxis.HardMax,_primaryAxis.DefaultZeroMax);
        var secondaryRange=_independentSecondary&&secondaryFinite.Length>0
            ?WeatherCenterModel.ComputeAxisRange(
                secondaryFinite,
                _secondaryAxis.AllowNegative,_secondaryAxis.AnchorZero,_secondaryAxis.HardMax,_secondaryAxis.DefaultZeroMax)
            :primaryRange;

        var dark=ActualTheme==ElementTheme.Dark;
        var primaryColor=dark?_primaryDark:_primaryLight;
        var secondaryColor=dark?_secondaryDark:_secondaryLight;
        var gridColor=dark?ColorHelper.FromArgb(24,255,255,255):ColorHelper.FromArgb(20,0,0,0);
        var secondaryTicks=_independentSecondary&&secondaryFinite.Length>0;
        var primaryLabels=Ticks(primaryRange,10,.65);
        var secondaryLabels=secondaryTicks?Ticks(secondaryRange,9.5,.86):[];
        var maxAxisWidth=Math.Max(40,ActualWidth*.24);
        _left=Math.Clamp(primaryLabels.Max(DesiredWidth)+6,40,maxAxisWidth);
        _right=secondaryTicks?Math.Clamp(secondaryLabels.Max(DesiredWidth)+9,44,Math.Max(44,maxAxisWidth)):10;
        var width=ActualWidth-_left-_right;
        if(width<=0)return;
        Point PointAt(int index,double value,AxisRange range)
        {
            var span=Math.Max(1e-6,range.Max-range.Min);
            var clamped=Math.Clamp(value,range.Min,range.Max);
            var y=Top+height*(range.Max-clamped)/span;
            return new(_left+width*index/Math.Max(1,_values.Length-1),Math.Clamp(y,Top,floor));
        }

        static TextBlock[] Ticks(AxisRange range,double size,double opacity)
        {
            var span=range.Max-range.Min;
            return Enumerable.Range(0,3).Select(i=>Ui.Tabular(Ui.Text(
                WeatherCenterModel.FormatAxisTick(range.Max-span*i/2,span),size,opacity))).ToArray();
        }
        static double DesiredWidth(TextBlock tick)
        {
            tick.TextWrapping=TextWrapping.NoWrap;
            tick.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
            return Math.Ceiling(tick.DesiredSize.Width);
        }

        for(var i=0;i<3;i++)
        {
            var y=Top+height*i/2;
            Children.Add(new Line{X1=_left,Y1=y,X2=_left+width,Y2=y,Stroke=Ui.Brush(gridColor),StrokeThickness=1});
            if(primaryFinite.Length>0||shared)
            {
                var tick=primaryLabels[i];
                tick.Width=_left-6;tick.TextAlignment=TextAlignment.Right;tick.TextWrapping=TextWrapping.NoWrap;
                Place(tick,0,y-7);
            }
            if(secondaryTicks)
            {
                var secTick=secondaryLabels[i];
                secTick.Foreground=Ui.Brush(secondaryColor);
                secTick.Width=Math.Max(20,_right-8);secTick.TextAlignment=TextAlignment.Left;secTick.TextWrapping=TextWrapping.NoWrap;
                Place(secTick,_left+width+8,y-7);
            }
        }

        var labels=Math.Min(_times.Length,ActualWidth>=310?5:3);
        var maxLabelX=_independentSecondary&&secondaryFinite.Length>0
            ?Math.Max(_left-10,_left+width-58)
            :Math.Max(_left-10,ActualWidth-58);
        // Keep the endpoints, then reduce intermediate labels until their actual boxes fit.
        while(labels>1)
        {
            var previousEnd=double.NegativeInfinity;
            var fits=true;
            for(var i=0;i<labels;i++)
            {
                var index=(int)Math.Round(i*(_times.Length-1d)/(labels-1));
                var center=_left+width*index/Math.Max(1,_values.Length-1);
                var x=Math.Clamp(center-29,_left-10,maxLabelX);
                if(x<previousEnd+6){fits=false;break;}
                previousEnd=x+58;
            }
            if(fits)break;
            labels--;
        }
        for(var i=0;i<labels;i++)
        {
            var index=labels==1?0:(int)Math.Round(i*(_times.Length-1d)/(labels-1));
            var center=_left+width*index/Math.Max(1,_values.Length-1);
            var label=Ui.Tabular(Ui.Text(_times[index],10,.68));
            label.Width=58;label.TextAlignment=TextAlignment.Center;label.TextWrapping=TextWrapping.NoWrap;
            Place(label,Math.Clamp(center-29,_left-10,maxLabelX),Height-16);
        }

        var brush=Ui.Brush(primaryColor);
        var fade=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(0,1)};
        fade.GradientStops.Add(new GradientStop{Color=ColorHelper.FromArgb(dark?(byte)62:(byte)52,primaryColor.R,primaryColor.G,primaryColor.B),Offset=0});
        fade.GradientStops.Add(new GradientStop{Color=ColorHelper.FromArgb(0,primaryColor.R,primaryColor.G,primaryColor.B),Offset=1});

        PathGeometry PathFor(double?[] readings,AxisRange range,bool isPrimary,bool area=false)
        {
            var path=new PathGeometry();
            var count=Math.Min(readings.Length,_values.Length);
            var i=0;
            while(i<count)
            {
                var points=new List<Point>();
                while(i<count&&readings[i] is {} value&&double.IsFinite(value))
                {
                    var normalized=isPrimary
                        ?(_primaryAxis.AllowNegative?value:Math.Max(0,value))
                        :(_secondaryAxis.AllowNegative?value:Math.Max(0,value));
                    var point=PointAt(i,normalized,range);
                    if(!area)
                    {
                        if(isPrimary)_points[i]=point;
                        else _supportPoints[i]=point;
                    }
                    points.Add(point);i++;
                }
                if(points.Count==1&&!area)
                {
                    var point=points[0];
                    var paint=isPrimary?brush:Ui.Brush(secondaryColor);
                    Place(new Ellipse{Width=6,Height=6,Fill=paint,IsHitTestVisible=false},point.X-3,point.Y-3);
                }
                if(points.Count>1)
                {
                    var slopes=MonotonicSlopes(points);
                    var figure=new PathFigure{StartPoint=area?new Point(points[0].X,floor):points[0],IsFilled=area,IsClosed=area};
                    if(area)figure.Segments.Add(new LineSegment{Point=points[0]});
                    for(var k=0;k<points.Count-1;k++)
                    {
                        var a=points[k];var b=points[k+1];
                        var dx=(b.X-a.X)/3;
                        var y1=Math.Clamp(a.Y+slopes[k]*dx,Top,floor);
                        var y2=Math.Clamp(b.Y-slopes[k+1]*dx,Top,floor);
                        figure.Segments.Add(new BezierSegment{Point1=new(a.X+dx,y1),Point2=new(b.X-dx,y2),Point3=b});
                    }
                    if(area)figure.Segments.Add(new LineSegment{Point=new Point(points[^1].X,floor)});
                    path.Figures.Add(figure);
                }
                if(i<count)i++;
            }
            return path;
        }

        if(primaryFinite.Length>0)
            Children.Add(new Path{Data=PathFor(_values,primaryRange,isPrimary:true,area:true),Fill=fade,IsHitTestVisible=false});
        if(_hasSecondaryData&&_secondary is {} supporting)
        {
            var feel=new Path{Data=PathFor(supporting,secondaryRange,isPrimary:false),Stroke=Ui.Brush(secondaryColor),StrokeThickness=1.6,
                StrokeLineJoin=PenLineJoin.Round,IsHitTestVisible=false,StrokeDashArray=[3,3]};
            Children.Add(feel);
        }
        if(primaryFinite.Length>0)
            Children.Add(new Path{Data=PathFor(_values,primaryRange,isPrimary:true),Stroke=brush,StrokeThickness=2.2,StrokeLineJoin=PenLineJoin.Round,IsHitTestVisible=false});

        _guide.Stroke=Ui.Brush(ColorHelper.FromArgb(dark?(byte)110:(byte)95,primaryColor.R,primaryColor.G,primaryColor.B));
        var halo=dark?ColorHelper.FromArgb(255,34,38,48):Colors.White;
        _marker.Fill=brush;
        _marker.Stroke=Ui.Brush(halo);
        _supportMarker.Fill=Ui.Brush(halo);
        _supportMarker.Stroke=Ui.Brush(secondaryColor);
        Children.Add(_guide);Children.Add(_supportMarker);Children.Add(_marker);
        MoveMarker();
    }

    private void Place(UIElement element,double x,double y)
    {
        SetLeft(element,x);SetTop(element,y);Children.Add(element);
    }
}
