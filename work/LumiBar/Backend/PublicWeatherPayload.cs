using System.Globalization;
using System.Text.Json;

namespace LumiBar;

internal static class PublicWeatherPayload
{
    internal static JsonElement Property(JsonElement data,string name) =>
        data.ValueKind==JsonValueKind.Object&&data.TryGetProperty(name,out var value)?value:default;

    internal static string? Text(JsonElement data,string name) =>
        Property(data,name) is {ValueKind:JsonValueKind.String} value?value.GetString():null;

    internal static double? Number(JsonElement data,string name) =>
        Property(data,name) is {ValueKind:JsonValueKind.Number} value&&value.TryGetDouble(out var number)&&double.IsFinite(number)?number:null;

    internal static double RequiredNumber(JsonElement data,string name) =>
        Number(data,name)??throw new InvalidDataException($"天气来源返回无效字段 {name}。");

    internal static List<City> NominatimCities(JsonElement root,string fallbackName)
    {
        var cities=new List<City>();
        if(root.ValueKind!=JsonValueKind.Array)return cities;
        static double? Coordinate(JsonElement result,string property,double limit)
        {
            var value=Number(result,property);
            if(value==null&&double.TryParse(Text(result,property),NumberStyles.Float,CultureInfo.InvariantCulture,out var parsed))
                value=parsed;
            return value is {} coordinate&&double.IsFinite(coordinate)&&Math.Abs(coordinate)<=limit?coordinate:null;
        }
        foreach(var result in root.EnumerateArray())
        {
            if(Coordinate(result,"lat",90) is not {} latitude||Coordinate(result,"lon",180) is not {} longitude)continue;
            var name=Text(result,"name")?.Trim();
            if(string.IsNullOrEmpty(name))name=fallbackName.Trim();
            if(name.Length==0)continue;
            var region=Text(result,"display_name")??"";
            cities.Add(new(name,latitude,longitude,region,region.Contains("中国",StringComparison.Ordinal)?"Asia/Shanghai":""));
        }
        return cities;
    }

    internal sealed record MetEntry(DateTimeOffset At,double Temperature,double? Humidity,double? WindSpeed,double? WindDirection,
        double? Pressure,double? Gust,double? DewPoint,string? Condition);

    internal static IReadOnlyList<MetEntry> MetSeries(JsonElement root)
    {
        var series=Property(Property(root,"properties"),"timeseries");
        if(series.ValueKind!=JsonValueKind.Array)throw new InvalidDataException("MET Norway 未返回有效逐时预报。");
        var rows=new List<MetEntry>();
        foreach(var item in series.EnumerateArray().Take(240))
        {
            var data=Property(item,"data");
            var instant=Property(Property(data,"instant"),"details");
            if(WeatherClock.Timestamp(Text(item,"time"),TimeZoneInfo.Utc) is not {} at||
                Number(instant,"air_temperature") is not {} temperature)continue;
            string? symbol=null;
            foreach(var period in new[]{"next_1_hours","next_6_hours","next_12_hours"})
            {
                symbol=Text(Property(Property(data,period),"summary"),"symbol_code");
                if(!string.IsNullOrWhiteSpace(symbol))break;
            }
            rows.Add(new(at,temperature,Number(instant,"relative_humidity"),Number(instant,"wind_speed"),
                Number(instant,"wind_from_direction"),Number(instant,"air_pressure_at_sea_level"),
                Number(instant,"wind_speed_of_gust"),Number(instant,"dew_point_temperature"),symbol));
        }
        if(rows.Count==0)throw new InvalidDataException("MET Norway 未返回有效逐时预报。");
        return rows;
    }
}
