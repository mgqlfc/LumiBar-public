using System.Text.Json;
using LumiBar;

internal static class RainTests
{
    public static List<string> Run()
    {
        var results=new List<string>();void Check(bool value,string name)=>results.Add($"{(value?"PASS":"FAIL")} {name}");
        var now=DateTimeOffset.Parse("2026-11-14T17:07:00+08:00");
        const string fixture="""
        {"timezone":"Asia/Shanghai","utc_offset_seconds":28800,"minutely_15_units":{"precipitation":"mm"},"minutely_15":{"time":["2026-11-14T17:00","2026-11-14T17:15","2026-11-14T17:30","2026-11-14T17:45","2026-11-14T18:00","2026-11-14T18:15","2026-11-14T18:30","2026-11-14T18:45"],"precipitation":[0,0.2,0.4,0.5,0.3,0.1,0,0]}}
        """;
        using var doc=JsonDocument.Parse(fixture);
        var series=Precipitation.Parse(doc.RootElement,now);var trend=Precipitation.NextHour(series,now)!;
        Check(trend.Complete&&trend.Intervals.Count==5,"Next hour covers five partially overlapping quarter-hour intervals");
        Check(trend.Intervals[0].Start==now.AddMinutes(-7)&&trend.Intervals[^1].End==now.AddMinutes(68),"Keep original accumulation intervals instead of inventing minute precision");
        Check(trend.WindowStart==now&&trend.WindowEnd==now.AddHours(1)&&trend.Kind=="model-trend","Trend states exact viewing window and model provenance");
        Check(trend.Intervals[0].End.UtcDateTime.Hour==9,"City timezone converts to correct absolute time");
        var later=Precipitation.NextHour(series,now.AddMinutes(22))!;
        Check(later.Complete&&later.Intervals[0].End==DateTimeOffset.Parse("2026-11-14T17:30:00+08:00"),"Cached forecast window rolls forward with time");
        using var missing=JsonDocument.Parse(fixture.Replace("0.4","null"));
        var gap=Precipitation.NextHour(Precipitation.Parse(missing.RootElement,now),now)!;
        Check(!gap.Complete&&gap.Intervals.Any(x=>x.AmountMm==null),"Missing amount stays missing instead of zero rain");
        using var negative=JsonDocument.Parse(fixture.Replace("0.4","-1"));
        Check(!Precipitation.NextHour(Precipitation.Parse(negative.RootElement,now),now)!.Complete,"Negative rain amount cannot appear as valid forecast");
        Check(Precipitation.NextHour(series,now.AddHours(4))==null,"Expired forecast has no current trend");
        using var wrongUnits=JsonDocument.Parse(fixture.Replace("\"mm\"","\"inch\""));
        Check(Precipitation.Parse(wrongUnits.RootElement,now)==null,"Unexpected precipitation units rejected");
        using var absent=JsonDocument.Parse("{}");Check(Precipitation.Parse(absent.RootElement,now)==null,"Missing optional trend leaves main weather usable");
        using var badUnit=JsonDocument.Parse(fixture.Replace("\"mm\"","null"));Check(Precipitation.Parse(badUnit.RootElement,now)==null,"Malformed optional unit does not throw");
        var partial=series! with{Intervals=series!.Intervals.Take(4).ToList()};Check(!Precipitation.NextHour(partial,now)!.Complete,"Truncated horizon explicitly marked incomplete");

        RainInterval Slot(int start,double? amount,string? type=null,int step=5)=>
            new(now.AddMinutes(start),now.AddMinutes(start+step),amount){Type=type};
        PrecipitationTrend? Upcoming(params RainInterval[] slots)=>
            Precipitation.NextHour(new(now,"和风天气","5 分钟临近预报",slots.ToList()),now);
        const string noEstimate="未来 1 小时降水";
        var qWeather=new Forecast(8,8,61,80,1,0,null,[],[],now.LocalDateTime,null,null,null,null,Source:"和风天气");
        var cityZone=WeatherClock.Zone("Asia/Shanghai");
        string Headline(PrecipitationTrend? sample,Forecast? evidence=null)=>Precipitation.Headline(sample,evidence,cityZone);

        Check(Headline(Upcoming(Enumerable.Range(0,12).Select(i=>Slot(i*5,0)).ToArray()))=="未来 1 小时无降水"&&
            Headline(Upcoming(Slot(0,0),Slot(5,null)))==noEstimate&&Headline(null)==noEstimate,
            "The rain headline supports a dry next hour only when data covers the full hour");
        Check(Headline(Upcoming(Slot(0,0),Slot(5,0),Slot(10,.15,"rain")))=="约 10 分钟后有小雨"&&
            Headline(Upcoming(Slot(0,0),Slot(5,null),Slot(10,.15,"rain")))=="预计 15 分钟内有小雨",
            "A continuous dry lead supports an approximate onset; a missing bucket only supports an upper bound");
        Check(Headline(Upcoming(Slot(-5,1,"rain"),Slot(0,0),Slot(5,1,"snow")))=="约 5 分钟后有雪"&&
            Headline(Upcoming(Slot(0,1,"snow")),qWeather)=="预计 5 分钟内有雪",
            "An elapsed rainy interval cannot override the next snow interval or create a current observation");
        Check(Headline(Upcoming(Slot(-2,.1,"rain")),qWeather with{ObservedAt=now.AddMinutes(-2)})=="正在下小雨"&&
            Headline(Upcoming(Slot(-2,.1,"rain")),qWeather with{ObservedAt=now.AddMinutes(-6)})=="预计 5 分钟内有小雨"&&
            Headline(Upcoming(Slot(-2,.1,"snow")),qWeather with{ObservedAt=now})=="预计 5 分钟内有雪"&&
            Headline(Upcoming(Slot(-2,1,"rain")),qWeather with{ObservedAt=now})=="正在下雨",
            "Only agreeing recent observations can show an active rain or snow headline");
        Check(Headline(Upcoming(Slot(5,.9,"rain")))=="预计 10 分钟内有大雨"&&
            Headline(Upcoming(Slot(5,.4,"rain")))=="预计 10 分钟内有中雨"&&
            Headline(Upcoming(Slot(5,1)))=="预计 10 分钟内有降水",
            "Rain intensity comes from slot duration and amount only after liquid precipitation is known");
        var sameHour=new HourForecast(WeatherClock.Local(now,cityZone),8,61,85,ForecastTime:now.AddMinutes(8).ToUniversalTime());
        var hourly=qWeather with{Hours=[sameHour]};
        Check(Headline(Upcoming(Slot(5,.1)),hourly)=="预计 10 分钟内有小雨"&&
            Headline(Upcoming(Slot(5,.1)),hourly with{Source="Open-Meteo"})=="预计 10 分钟内有降水"&&
            Headline(Upcoming(Slot(5,.1)),hourly with{Hours=[sameHour with{ForecastTime=now.AddHours(2)}]})=="预计 10 分钟内有降水"&&
            Headline(Upcoming(Slot(5,.1)),hourly with{Hours=[sameHour with{Code=73}]})=="预计 10 分钟内有降水",
            "Hourly type requires nearby same-source evidence and cannot disambiguate mixed QWeather snow codes");
        Check(Headline(Upcoming(Slot(5,.1,"mixed")),hourly)=="预计 10 分钟内有降水"&&
            Headline(Upcoming(Slot(5,.1)),hourly with{Hours=[sameHour,sameHour with{Code=71}]})=="预计 10 分钟内有降水"&&
            Headline(Upcoming(Slot(59,.2,"rain")))=="预计 1 小时内有小雨",
            "Mixed or conflicting evidence stays generic and crossing the horizon never shows more than one hour");

        const string typed="""
        {"timezone":"Asia/Shanghai","utc_offset_seconds":28800,"minutely_15_units":{"precipitation":"mm","rain":"mm","showers":"mm","snowfall":"cm"},"minutely_15":{"time":["2026-11-14T17:15","2026-11-14T17:30","2026-11-14T17:45","2026-11-14T18:00"],"precipitation":[0.5,0.2,0.4,2.9],"rain":[0,0.2,0.1,null],"showers":[0,0,0,2.9],"snowfall":[0.5,0,0.3,0]}}
        """;
        using var typedDoc=JsonDocument.Parse(typed);
        var typedSeries=Precipitation.Parse(typedDoc.RootElement,now);
        Check(typedSeries?.Intervals.Select(i=>i.Type).SequenceEqual(new string?[]{"snow","rain","mixed",null})==true&&
            Headline(Precipitation.NextHour(typedSeries,now))=="预计 15 分钟内有雪"&&
            Headline(Precipitation.NextHour(typedSeries,now.AddMinutes(8)))=="预计 15 分钟内有小雨",
            "Open-Meteo classifies only supported 15-minute rain, shower and snowfall components and advances to the next slot at its end");
        return results;
    }
}
