using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LumiBar;

internal record RainInterval(DateTimeOffset Start,DateTimeOffset End,double? AmountMm)
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? Type {get;init;}
}
internal record PrecipitationSeries(DateTimeOffset UpdatedAt,string Source,string PrecisionNote,List<RainInterval> Intervals);
internal record PrecipitationTrend(DateTimeOffset WindowStart,DateTimeOffset WindowEnd,string Source,string Kind,int IntervalMinutes,string PrecisionNote,bool Complete,List<RainInterval> Intervals);

internal static class Precipitation
{
    private const double TraceAmount=.01;
    private const string Rain="rain",Snow="snow",Mixed="mixed";

    internal static PrecipitationSeries? Parse(JsonElement root,DateTimeOffset now)
    {
        if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty("minutely_15",out var data)||data.ValueKind!=JsonValueKind.Object||
           !data.TryGetProperty("time",out var times)||times.ValueKind!=JsonValueKind.Array||
           !data.TryGetProperty("precipitation",out var amounts)||amounts.ValueKind!=JsonValueKind.Array||
           !root.TryGetProperty("minutely_15_units",out var units)||units.ValueKind!=JsonValueKind.Object||
           !units.TryGetProperty("precipitation",out var unit)||unit.ValueKind!=JsonValueKind.String||unit.GetString()!="mm")return null;
        TimeZoneInfo? zone=null;
        if(root.TryGetProperty("timezone",out var tz)&&tz.ValueKind==JsonValueKind.String)
            try{zone=TimeZoneInfo.FindSystemTimeZoneById(tz.GetString()!);}catch(TimeZoneNotFoundException){}catch(InvalidTimeZoneException){}
        var offset=TimeSpan.Zero;
        if(root.TryGetProperty("utc_offset_seconds",out var off)&&off.ValueKind==JsonValueKind.Number&&off.TryGetInt32(out var seconds)&&Math.Abs((long)seconds)<=14*3600&&seconds%60==0)offset=TimeSpan.FromSeconds(seconds);
        else if(zone==null)return null;
        JsonElement ReadSeries(string key,string expectedUnit)=>
            units.TryGetProperty(key,out var unit)&&unit.ValueKind==JsonValueKind.String&&unit.GetString()==expectedUnit&&
            data.TryGetProperty(key,out var values)&&values.ValueKind==JsonValueKind.Array?values:default;
        var rain=ReadSeries("rain","mm");
        var showers=ReadSeries("showers","mm");
        var snowfall=ReadSeries("snowfall","cm");
        var list=new List<RainInterval>();
        for(var i=0;i<Math.Min(times.GetArrayLength(),amounts.GetArrayLength());i++)
        {
            if(times[i].ValueKind!=JsonValueKind.String||!DateTime.TryParse(times[i].GetString(),CultureInfo.InvariantCulture,DateTimeStyles.None,out var parsed))continue;
            var local=DateTime.SpecifyKind(parsed,DateTimeKind.Unspecified);
            // Ambiguous / nonexistent wall-clock labels cannot safely identify a forecast interval.
            if(zone!=null&&(zone.IsInvalidTime(local)||zone.IsAmbiguousTime(local)))continue;
            var end=new DateTimeOffset(local,zone?.GetUtcOffset(local)??offset);
            if(end<=now.AddMinutes(-15)||end>now.AddHours(4))continue;
            var amount=AmountAt(amounts,i);
            string? type=null;
            if(AmountAt(rain,i) is {} liquid&&AmountAt(showers,i) is {} shower&&AmountAt(snowfall,i) is {} snow)
                type=snow>0?(liquid>0||shower>0?Mixed:Snow):liquid>0||shower>0?Rain:null;
            list.Add(new(end.AddMinutes(-15),end,amount){Type=type});
        }
        if(list.Count==0)return null;
        return new(now,"Open-Meteo","15 分钟模式趋势；部分地区的数据由小时预报插值",list.DistinctBy(x=>x.End).OrderBy(x=>x.End).ToList());
    }

    private static double? AmountAt(JsonElement series,int index)=>
        series.ValueKind==JsonValueKind.Array&&index<series.GetArrayLength()&&series[index].ValueKind==JsonValueKind.Number&&
        series[index].TryGetDouble(out var amount)&&double.IsFinite(amount)&&amount>=0?amount:null;

    internal static PrecipitationTrend? NextHour(PrecipitationSeries? series,DateTimeOffset now)
    {
        if(series?.Intervals==null||series.UpdatedAt>now.AddMinutes(5)||now-series.UpdatedAt>TimeSpan.FromHours(3))return null;
        var until=now.AddHours(1);
        var interval=series.Source=="和风天气"?5:15;
        var items=series.Intervals.Where(x=>x!=null&&x.End-x.Start==TimeSpan.FromMinutes(interval)&&x.End>now&&x.Start<until).Select(x=>x with{Start=x.Start.ToOffset(now.Offset),End=x.End.ToOffset(now.Offset),AmountMm=x.AmountMm is {} mm&&double.IsFinite(mm)&&mm>=0?mm:null}).OrderBy(x=>x.Start).ToList();
        if(items.Count==0)return null;
        var covered=now;var complete=true;
        foreach(var item in items)
        {
            if(item.Start>covered||item.AmountMm==null)complete=false;
            if(item.End>covered)covered=item.End;
        }
        return new(now,until,series.Source,interval==5?"nowcast":"model-trend",interval,series.PrecisionNote,complete&&covered>=until,items);
    }

    internal static string Headline(PrecipitationTrend? trend,Forecast? forecast,TimeZoneInfo? zone)
    {
        const string noEstimate="未来 1 小时降水";
        if(trend==null)return noEstimate;

        var now=trend.WindowStart;
        var step=trend.IntervalMinutes;
        if(step<=0)return noEstimate;
        var dryUntil=now;
        foreach(var item in trend.Intervals)
        {
            if(item.End<=now||item.Start>=trend.WindowEnd||item.AmountMm is not {} amount)continue;
            if(amount<=TraceAmount)
            {
                if(item.Start<=dryUntil&&item.End>dryUntil)dryUntil=item.End;
                continue;
            }

            var observation=ObservedType(forecast,trend,item);
            var type=item.Type?.Trim().ToLowerInvariant()??observation??HourlyType(forecast,trend,item,zone);
            var rate=amount*60/step;
            var weather=type switch
            {
                Snow=>"雪",
                Rain=>rate switch {<2.5=>"小雨",<10=>"中雨",_=>"大雨"},
                _=>"降水"
            };
            if(item.Start<=now&&observation!=null&&observation==type)
            {
                if(type==Snow)return "正在下雪";
                var observedRain=forecast!.Code switch
                {
                    51 or 53 or 55 or 61 or 80=>"小雨",
                    63 or 81=>"中雨",
                    65 or 82 when trend.Source=="Open-Meteo"=>"大雨",
                    _=>"雨"
                };
                return observedRain==weather?$"正在下{weather}":"正在下雨";
            }

            var startMinutes=(item.Start-now).TotalMinutes;
            if(startMinutes>=step&&dryUntil>=item.Start)
            {
                var approximate=(int)Math.Round(startMinutes/step)*step;
                return $"约 {approximate} 分钟后有{weather}";
            }

            // Each sample covers a time slot. Round upwards so its wet period still fits.
            var until=(int)Math.Ceiling((item.End-now).TotalMinutes/step)*step;
            return until>=60?$"预计 1 小时内有{weather}":$"预计 {until} 分钟内有{weather}";
        }
        return trend.Complete?"未来 1 小时无降水":noEstimate;
    }

    private static string? ObservedType(Forecast? forecast,PrecipitationTrend trend,RainInterval item)
    {
        if(forecast?.Source!=trend.Source||forecast.ObservedAt is not {} at||at>trend.WindowStart||at>=item.End||
            trend.WindowStart-at>TimeSpan.FromMinutes(trend.IntervalMinutes)||item.Start>trend.WindowStart)return null;
        return ConditionType(forecast.Code,trend.Source);
    }

    private static string? HourlyType(Forecast? forecast,PrecipitationTrend trend,RainInterval item,TimeZoneInfo? zone)
    {
        if(forecast?.Source!=trend.Source)return null;
        var middle=item.Start+(item.End-item.Start)/2;
        var types=forecast.Hours.Where(hour=>hour!=null&&!hour.IsObservation)
            .Where(hour=>HourStamp(hour,zone) is {} at&&(at-middle).Duration()<=TimeSpan.FromMinutes(30))
            .Select(hour=>ConditionType(hour.Code,trend.Source)).Distinct().ToArray();
        return types.Length==1?types[0]:null;
    }

    private static DateTimeOffset? HourStamp(HourForecast hour,TimeZoneInfo? zone)
    {
        if(hour.ForecastTime is {} at)return at;
        if(zone==null||hour.Time.Year<2000)return null;
        var wall=DateTime.SpecifyKind(hour.Time,DateTimeKind.Unspecified);
        return zone.IsInvalidTime(wall)||zone.IsAmbiguousTime(wall)?null:new DateTimeOffset(wall,zone.GetUtcOffset(wall));
    }

    private static string? ConditionType(int code,string source)=>code switch
    {
        // The QWeather proxy folds mixed rain/snow into some WMO snowfall codes.
        73 or 75 when source=="和风天气"=>null,
        71 or 73 or 75 or 77 or 85 or 86=>Snow,
        51 or 53 or 55 or 61 or 63 or 65 or 80 or 81 or 82=>Rain,
        _=>null
    };

    internal static IReadOnlyList<RainInterval[]> KnownSegments(PrecipitationTrend trend)
    {
        var groups=new List<RainInterval[]>();
        var run=new List<RainInterval>();
        foreach(var item in trend.Intervals.Where(i=>i!=null).OrderBy(i=>i.Start))
        {
            var known=item.AmountMm is {} mm&&double.IsFinite(mm)&&mm>=0;
            if(run.Count>0&&(!known||item.Start>run[^1].End))
            {
                groups.Add(run.ToArray());run.Clear();
            }
            if(known)run.Add(item);
        }
        if(run.Count>0)groups.Add(run.ToArray());
        return groups;
    }
}
