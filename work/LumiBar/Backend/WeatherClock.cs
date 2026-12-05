using System.Globalization;
using System.Text.Json;

namespace LumiBar;
internal static class WeatherClock
{
    internal static TimeZoneInfo? Zone(string? identifier)
    {
        if(identifier is {Length:9}&&identifier.StartsWith("UTC",StringComparison.Ordinal)&&identifier[3] is '+' or '-'&&
            TimeSpan.TryParseExact(identifier[4..],@"hh\:mm",CultureInfo.InvariantCulture,out var offset))
            return FixedZone((identifier[3]=='-'?-offset:offset).TotalSeconds);
        try{return string.IsNullOrWhiteSpace(identifier)?null:TimeZoneInfo.FindSystemTimeZoneById(identifier);}
        catch(Exception ex) when(ex is TimeZoneNotFoundException or InvalidTimeZoneException){return null;}
    }

    internal static TimeZoneInfo? FixedZone(double? utcOffsetSeconds)
    {
        if(utcOffsetSeconds is not (>=-50400 and <=50400)||utcOffsetSeconds.Value%60!=0)return null;
        var offset=TimeSpan.FromSeconds(utcOffsetSeconds.Value);
        var name=FormattableString.Invariant($"UTC{(offset<TimeSpan.Zero?'-':'+')}{offset.Duration():hh\\:mm}");
        return TimeZoneInfo.CreateCustomTimeZone(name,offset,name,name);
    }

    internal static DateTime? ProviderDay(string? text)=>
        DateTime.TryParseExact(text,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var day)&&day.Year>=2000?day:null;

    internal static TimeZoneInfo? CityZone(Forecast? forecast,City? city) =>
        Zone(forecast?.HourlyTimeZone)??Zone(city?.TimeZone)??
        (city?.Region.Contains("中国",StringComparison.Ordinal)==true? Zone("Asia/Shanghai"):null);

    internal static DateTime Local(DateTimeOffset time,TimeZoneInfo? zone) =>
        zone==null?time.DateTime:TimeZoneInfo.ConvertTime(time,zone).DateTime;

    internal static string IntervalLabel(RainInterval interval,TimeZoneInfo? zone) =>
        $"{Local(interval.Start,zone):HH:mm}–{Local(zone==null?interval.End.ToOffset(interval.Start.Offset):interval.End,zone):HH:mm}";

    internal static DateTime Today(DateTimeOffset now,TimeZoneInfo? zone) =>
        Local(zone==null?now.ToLocalTime():now,zone).Date;

    internal static string DayLabel(DateTime date,DateTime today) =>
        date.Date==today.Date?"今天":date.Date==today.Date.AddDays(1)?"明天":date.ToString("ddd",CultureInfo.GetCultureInfo("zh-CN"));

    internal static IReadOnlyList<DayForecast> UpcomingDays(Forecast forecast,City? city,DateTimeOffset now,int limit)
    {
        var today=Today(now,CityZone(forecast,city));
        return forecast.Days.Where(day=>day!=null&&day.Date.Date>=today&&double.IsFinite(day.Min)&&
            double.IsFinite(day.Max)&&day.Min<=day.Max).OrderBy(day=>day.Date).Take(limit).ToArray();
    }

    internal static bool IsFreshObservation(Forecast forecast,DateTimeOffset now)
    {
        if(forecast.Source=="MET Norway"||forecast.Updated.Year<2020)return false;
        var timestamp=forecast.ObservedAt??new DateTimeOffset(forecast.Updated);
        var age=now-timestamp;
        return age>=TimeSpan.FromMinutes(-5)&&age<=TimeSpan.FromHours(2);
    }

    internal static DateTimeOffset? Timestamp(string? text,TimeZoneInfo? zone)
    {
        if(string.IsNullOrWhiteSpace(text))return null;
        text=text.Trim();
        var colon=text.IndexOf(':');
        if(text.EndsWith("Z",StringComparison.OrdinalIgnoreCase)||(colon>=0&&text.IndexOfAny(['+','-'],colon)>=0))
            return DateTimeOffset.TryParse(text,CultureInfo.InvariantCulture,DateTimeStyles.None,out var stamp)?stamp:null;
        if(!DateTime.TryParse(text,CultureInfo.InvariantCulture,DateTimeStyles.None,out var wall))return null;
        wall=DateTime.SpecifyKind(wall,DateTimeKind.Unspecified);
        if(zone?.IsInvalidTime(wall)==true)return null;
        return new DateTimeOffset(wall,zone?.GetUtcOffset(wall)??TimeSpan.Zero);
    }

    internal static HourForecast[] FutureHours(Forecast forecast,string? cityZone,DateTimeOffset now)
    {
        var zone=Zone(forecast.HourlyTimeZone)??Zone(cityZone);
        var localNow=zone==null?now.LocalDateTime:Local(now,zone);
        var last=now.AddHours(24);
        return forecast.Hours.Where(hour=>hour!=null&&double.IsFinite(hour.Temperature)&&
                (hour.ForecastTime is {} stamp?stamp>now&&stamp<=last:hour.Time>localNow&&hour.Time<=localNow.AddHours(24)))
            .Select(hour=>hour.ForecastTime is {} at?hour with{Time=Local(at,zone)}:hour)
            .OrderBy(hour=>hour.Time).ThenBy(hour=>hour.ForecastTime)
            .Take(24).ToArray();
    }
    internal static DateTime? DailyTime(JsonElement daily,string name)
    {
        if(daily.ValueKind!=JsonValueKind.Object||!daily.TryGetProperty(name,out var list)||list.ValueKind!=JsonValueKind.Array||list.GetArrayLength()==0||list[0].ValueKind!=JsonValueKind.String)return null;
        return DateTime.TryParse(list[0].GetString(),CultureInfo.InvariantCulture,DateTimeStyles.None,out var value)&&value.Year>=2000?DateTime.SpecifyKind(value,DateTimeKind.Unspecified):null;
    }
    internal static bool? IsDay(JsonElement current)=>current.ValueKind==JsonValueKind.Object&&current.TryGetProperty("is_day",out var value)?DayValue(value):null;
    internal static bool? DayValue(JsonElement value)=>value.ValueKind==JsonValueKind.Number&&value.TryGetInt32(out var n)&&n is 0 or 1?n==1:null;
}
