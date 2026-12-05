using LumiBar;

internal static class Qa078WeatherTests
{
    internal static void Run(Action<bool,string> check)
    {
        var today=new DateTime(2026,12,5);
        var at=new DateTimeOffset(2026,12,5,16,0,0,TimeSpan.FromHours(8));
        var hour=new HourForecast(at.DateTime,8,3,0,ForecastTime:at);
        var current=new Forecast(8,7,3,50,10,90,0,[hour],[],today.AddHours(10),70,null,null,null,
            Source:"和风天气",HourlyTimeZone:"Asia/Shanghai");
        var details=new WeatherDetails(current,
            [new(today.AddDays(-1),"1","运动","适宜",""),new(today.AddHours(14),"1","运动","适宜",""),
             new(today.AddDays(1),"1","运动","适宜",""),new(today.AddDays(3),"1","运动","适宜","")],
            [],[new(at.ToUniversalTime().AddDays(2),60,"CN AQI","良",null)]);
        var days=WeatherDetails.IndexDates(details,today,WeatherClock.Zone("Asia/Shanghai"));
        check(days.SequenceEqual(new[]{today,today.AddDays(1),today.AddDays(2)}),
            "Life-index dates normalize wall dates, omit expired dates, merge air dates and stay within three days");
        check(WeatherDetails.IndexDates(null,today,null).Length==0,
            "Life-index date selection accepts unavailable detail data");
        var supplement=current with{Updated=current.Updated.AddMinutes(1),Hours=[hour with{ForecastTime=at.ToUniversalTime(),FeelsLike=4.5}]};
        var merged=WeatherDetails.SupplementHours(current,supplement);
        check(merged[0].FeelsLike==4.5&&merged[0].Temperature==8&&merged[0].ForecastTime==at&&current.Hours[0].FeelsLike==null,
            "Old cached hours can borrow exact same-instant feels-like data without mutating the cached forecast");
        var already=current with{Hours=[hour with{FeelsLike=6}]};
        check(WeatherDetails.SupplementHours(already,supplement)[0].FeelsLike==6,
            "Existing hourly feels-like data keeps precedence over detail supplementation");
        check(WeatherDetails.SupplementHours(current,supplement with{Source="Open-Meteo"})[0].FeelsLike==null&&
            WeatherDetails.SupplementHours(current,supplement with{Updated=current.Updated.AddMinutes(-1)})[0].FeelsLike==null,
            "Hourly supplementation rejects unrelated sources and older snapshots");
        check(WeatherDetails.SupplementHours(current,supplement with{Hours=[hour with{ForecastTime=at.AddDays(1),FeelsLike=4}]})[0].FeelsLike==null&&
            WeatherDetails.SupplementHours(current,supplement with{Hours=[hour with{Temperature=15,FeelsLike=4}]})[0].FeelsLike==null,
            "Hourly supplementation rejects a different forecast day and incompatible temperature readings");
        check(WeatherDetails.SupplementHours(current,supplement with{Hours=[hour with{FeelsLike=double.NaN}]})[0].FeelsLike==null,
            "Hourly supplementation preserves a missing value when the detail feels-like is invalid");
        var localOnly=current with{Hours=[hour with{ForecastTime=null}]};
        check(WeatherDetails.SupplementHours(localOnly,supplement with{Hours=[hour with{ForecastTime=null,FeelsLike=4}]})[0].FeelsLike==4&&
            WeatherDetails.SupplementHours(localOnly,supplement with{HourlyTimeZone="UTC",Hours=[hour with{ForecastTime=null,FeelsLike=4}]})[0].FeelsLike==null,
            "Legacy wall-clock hourly supplementation requires matching local times and timezone identity");
    }
}
