using System.Globalization;
using System.Text.Json;

namespace LumiBar;

internal sealed record WeatherLifeIndex(DateTime Date,string Type,string Name,string Category,string Text);
internal sealed record WeatherPollutant(string Code,string Name,double Value,string Unit);
internal sealed record WeatherAirPoint(DateTimeOffset Time,double? Aqi,string? Standard,string? Category,List<WeatherPollutant>? Pollutants);

internal sealed record WeatherDetails(
    Forecast Forecast, IReadOnlyList<WeatherLifeIndex> Indices, IReadOnlyList<WeatherAirPoint> HourlyAir,
    IReadOnlyList<WeatherAirPoint> DailyAir)
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    internal static DateTime[] IndexDates(WeatherDetails? details,DateTime today,TimeZoneInfo? zone) =>
        (details?.Indices.Select(item=>item.Date.Date)??[])
            .Concat(details?.DailyAir.Select(item=>WeatherClock.Local(item.Time,zone).Date)??[])
            .Where(date=>date>=today.Date).Distinct().Order().Take(3).ToArray();

    internal static List<HourForecast> SupplementHours(Forecast primary,Forecast? details)
    {
        if(details==null||details.Source!=primary.Source||details.Updated<primary.Updated)
            return primary.Hours;
        var supplements=details.Hours;
        return primary.Hours.Select(hour=>
        {
            if(hour.FeelsLike is {} value&&double.IsFinite(value))return hour;
            var compatible=supplements.FirstOrDefault(candidate=>
                candidate.FeelsLike is {} feels&&double.IsFinite(feels)&&
                Math.Abs(candidate.Temperature-hour.Temperature)<=.5&&
                (hour.ForecastTime is {} at&&candidate.ForecastTime is {} other?at==other:
                    primary.HourlyTimeZone==details.HourlyTimeZone&&hour.Time==candidate.Time));
            return compatible==null?hour:hour with{FeelsLike=compatible.FeelsLike};
        }).ToList();
    }

    internal static WeatherDetails Read(JsonElement root,City? city=null)
    {
        var forecast=WeatherProxyPayload.Read(root);
        var data=root.GetProperty("forecast");
        var indices=Array(data,"indices",96,ParseIndex);
        data.TryGetProperty("airQualityForecast",out var air);
        var zone=WeatherClock.CityZone(forecast,city);
        return new(forecast,indices,Array(air,"hourly",48,item=>ParseAir(item,"time",zone)),
            Array(air,"daily",5,item=>ParseAir(item,"start",zone)));
    }

    private static WeatherLifeIndex? ParseIndex(JsonElement item)
    {
        if(!DateTime.TryParseExact(Text(item,"date"),"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date))
            return null;
        var type=Text(item,"type");var name=Text(item,"name");
        return string.IsNullOrWhiteSpace(type)||string.IsNullOrWhiteSpace(name)?null:
            new(date,type,name,Text(item,"category")??"",Text(item,"text")??"");
    }

    private static WeatherAirPoint? ParseAir(JsonElement item,string timeField,TimeZoneInfo? zone)
    {
        if(WeatherClock.Timestamp(Text(item,timeField),zone) is not {} time)
            return null;
        double? aqi=item.TryGetProperty("aqi",out var number)&&number.ValueKind==JsonValueKind.Number&&number.TryGetDouble(out var value)&&double.IsFinite(value)&&value>=0?value:null;
        var pollutants=Array(item,"pollutants",12,p=>p.Deserialize<WeatherPollutant>(Json))
            .Where(p=>!string.IsNullOrWhiteSpace(p.Name)&&double.IsFinite(p.Value)&&p.Value>=0).ToList();
        return new(time,aqi,Text(item,"standard"),Text(item,"category"),pollutants);
    }

    private static string? Text(JsonElement data,string name) =>
        data.TryGetProperty(name,out var value)&&value.ValueKind==JsonValueKind.String?value.GetString():null;

    private static List<T> Array<T>(JsonElement data,string name,int limit,Func<JsonElement,T?> parse) where T:class
    {
        var result=new List<T>();
        if(data.ValueKind!=JsonValueKind.Object||!data.TryGetProperty(name,out var array)||array.ValueKind!=JsonValueKind.Array)
            return result;
        foreach(var item in array.EnumerateArray().Take(limit))
        {
            if(item.ValueKind!=JsonValueKind.Object)continue;
            try{if(parse(item) is {} value)result.Add(value);}catch(JsonException){}
        }
        return result;
    }
}
