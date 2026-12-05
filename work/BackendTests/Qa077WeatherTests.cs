using LumiBar;

internal static class Qa077WeatherTests
{
    internal static void Run(Action<bool,string> check)
    {
        var start=new DateTimeOffset(2026,12,5,10,20,0,TimeSpan.FromHours(8));
        var mixed=new RainInterval(start,start.ToUniversalTime().AddMinutes(5),.2);
        check(WeatherClock.IntervalLabel(mixed,null)=="10:20–10:25",
            "Minute rain labels normalize mixed provider offsets when the city zone is unavailable");
        check(WeatherClock.IntervalLabel(mixed,TimeZoneInfo.Utc)=="02:20–02:25",
            "Minute rain labels convert both boundaries into the requested city zone");
        var trend=Precipitation.NextHour(new(start,"和风天气","5-minute",[mixed]),start);
        check(trend?.Intervals.Count==1&&trend.Intervals[0].Start.Offset==trend.WindowStart.Offset&&
            trend.Intervals[0].End.Offset==trend.WindowStart.Offset&&trend.Intervals[0].End-trend.Intervals[0].Start==TimeSpan.FromMinutes(5),
            "Next-hour rain preserves instants and duration while normalizing interval offsets");
        var forecast=new Forecast(1,1,3,50,1,0,0,[],[],DateTime.Now,null,null,null,null);
        check(WeatherAir.Caption(forecast with{Aqi=double.NaN})=="暂无数据"&&
            WeatherAir.Caption(forecast with{Aqi=-1})=="暂无数据"&&
            WeatherAir.Caption(forecast with{Aqi=double.PositiveInfinity})=="暂无数据",
            "Air quality omits non-finite and negative AQI readings");
        check(WeatherAir.Caption(forecast with{Aqi=350,AqiStandard="US AQI"})=="危险"&&
            WeatherAir.Caption(forecast with{Aqi=350,AqiStandard="CN AQI"})=="严重污染"&&
            WeatherAir.Caption(forecast with{Aqi=70,AqiStandard="CN AQI"})=="良",
            "Air quality keeps CN categories and includes the US hazardous range");
        var directory=Directory.CreateTempSubdirectory("lumibar-weather077-");
        try
        {
            var old=Path.Combine(directory.FullName,"weather-39.9-116.4.json");
            var setting=Path.Combine(directory.FullName,"weather-provider.json");
            var current=Path.Combine(directory.FullName,WeatherRequestIdentity.From(new City("sample",39.9,116.4),"Public","").CacheName("Open-Meteo"));
            File.WriteAllText(old,"legacy");File.WriteAllText(setting,"preserve");File.WriteAllText(current,"cache");
            WeatherCache.Prune(directory.FullName,DateTime.UtcNow);
            check(!File.Exists(old)&&File.Exists(setting)&&File.Exists(current),
                "Weather pruning removes obsolete coordinate-name caches without deleting provider settings or current hashed caches");
            WeatherCache.Prune(Path.Combine(directory.FullName,"missing"),DateTime.UtcNow);
            check(true,"Weather pruning accepts a missing cache directory");
        }
        finally{directory.Delete(recursive:true);}
        using(var small=new MemoryStream([1,2,3]))
            check(BoundedWeatherResponse.Read(small,CancellationToken.None).GetAwaiter().GetResult().SequenceEqual(new byte[]{1,2,3}),
                "Streaming weather reader returns complete responses within the size limit");
        using(var oversized=new MemoryStream(new byte[BoundedWeatherResponse.MaximumBytes+100]))
        {
            var rejected=false;
            try{BoundedWeatherResponse.Read(oversized,CancellationToken.None).GetAwaiter().GetResult();}
            catch(InvalidDataException){rejected=true;}
            check(rejected&&oversized.Position==BoundedWeatherResponse.MaximumBytes+1,
                "Streaming weather reader stops immediately after the limit for an unknown-length response");
        }
        using(var cancelled=new CancellationTokenSource())
        using(var stream=new MemoryStream(new byte[2]))
        {
            cancelled.Cancel();var rejected=false;
            try{BoundedWeatherResponse.Read(stream,cancelled.Token).GetAwaiter().GetResult();}
            catch(OperationCanceledException){rejected=true;}
            check(rejected,"Streaming weather reader honors cancellation before consuming a response");
        }
    }
}
