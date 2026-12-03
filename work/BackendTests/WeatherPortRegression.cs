using System.Text.Json;
using System.Net;
using System.Net.Http;
using LumiBar;

internal static class WeatherPortRegression
{
    internal static void Run(Action<bool,string> check)
    {
        var origin=new City("Sample",39.9021234,116.4011258);
        var drift=origin with{Latitude=39.9021269,Longitude=116.4011211};
        var elsewhere=origin with{Latitude=39.915};
        var key=WeatherRequestIdentity.From(origin,"Auto","https://example.com");
        check(key==WeatherRequestIdentity.From(drift,"Auto","https://example.com")&&
            key!=WeatherRequestIdentity.From(elsewhere,"Auto","https://example.com"),
            "Weather cache groups sub-meter GPS drift and retains distinct locations");
        var west=WeatherRequestIdentity.From(origin with{Longitude=-.0001},"Public","");
        var east=WeatherRequestIdentity.From(origin with{Longitude=.0001},"Public","");
        check(west.Key==east.Key,"Weather cache treats both sides of coordinate zero consistently");
        check(WindUnits.Direction(-45)=="西北风"&&WindUnits.Direction(-405)=="西北风"&&
            WindUnits.Direction(360)=="北风"&&WindUnits.Direction(22.5)=="东北风"&&WindUnits.Direction(double.MaxValue)!=null&&
            WindUnits.Direction(double.NaN)==null&&WindUnits.Direction(double.PositiveInfinity)==null&&WindUnits.Direction(null)==null,
            "Wind direction wraps signed bearings and omits non-finite or unknown values");

        var acrossMidnight=new DateTimeOffset(2026,11,29,17,35,0,TimeSpan.Zero);
        var city=origin with{TimeZone="Asia/Shanghai"};
        var snapshot=new Forecast(7,6,3,50,12,90,null,
            [
                new(new DateTime(2026,11,30,0,30,0),0,3,null),
                new(new DateTime(2026,11,30,1,0,0),6,3,null),
                new(new DateTime(2026,11,30,2,0,0),double.NaN,3,null),
                new(new DateTime(2026,12,1,1,0,0),5,3,null)
            ],
            [new(new DateTime(2026,11,29),3,9,3,null),new(new DateTime(2026,11,30),4,10,3,null)],
            acrossMidnight.UtcDateTime,null,null,null,null,HourlyTimeZone:"",
            ObservedAt:acrossMidnight.AddHours(-3));
        var zone=WeatherClock.CityZone(snapshot,city);
        var today=WeatherClock.Today(acrossMidnight,zone);
        check(today==new DateTime(2026,11,30)&&WeatherClock.DayLabel(today,today)=="今天"&&
            WeatherClock.DayLabel(today.AddDays(1),today)=="明天"&&
            WeatherClock.UpcomingDays(snapshot,city,acrossMidnight,5).Single().Date==today,
            "Weather day labels skip yesterday after midnight in the forecast city, including an empty provider timezone");
        check(!WeatherClock.IsFreshObservation(snapshot,acrossMidnight)&&
            WeatherClock.IsFreshObservation(snapshot with{ObservedAt=acrossMidnight.AddMinutes(-20)},acrossMidnight)&&
            !WeatherClock.IsFreshObservation(snapshot with{Source="MET Norway",ObservedAt=acrossMidnight},acrossMidnight),
            "Weather observations use source timestamps and distinguish MET forecasts from live conditions");
        check(WeatherClock.FutureHours(snapshot,city.TimeZone,acrossMidnight).Select(h=>h.Temperature).SequenceEqual(new[]{5d}),
            "Hourly weather ignores expired, non-finite, and outside-24h points using the city's clock");
        var wall=WeatherClock.Timestamp("2026-11-30T08:10:00",zone);
        var explicitUtc=WeatherClock.Timestamp("2026-11-30T00:10:00Z",zone);
        check(wall.HasValue&&wall==explicitUtc&&WeatherClock.Local(explicitUtc!.Value,zone).Hour==8,
            "Astronomy and weather details preserve local wall times and convert explicit timestamps");
        var fixedZone=WeatherClock.FixedZone(-12600);
        check(fixedZone?.Id=="UTC-03:30"&&WeatherClock.Zone(fixedZone.Id)?.BaseUtcOffset==TimeSpan.FromMinutes(-210)&&
            WeatherClock.FixedZone(51000)==null&&WeatherClock.FixedZone(721)==null&&WeatherClock.FixedZone(double.NaN)==null,
            "Weather fallback offsets survive the cache and reject invalid timezone data");
        check(WeatherClock.ProviderDay(null)==null&&WeatherClock.ProviderDay("2026-11-31")==null&&
            WeatherClock.ProviderDay("2026-11-30")==new DateTime(2026,11,30),
            "Null and malformed daily dates do not break an otherwise usable forecast");
        foreach(var payload in new[]{"[]","null","{\"address\":null}","{\"address\":[]}"})
        {
            using var doc=JsonDocument.Parse(payload);
            check(GpsCityName.Resolve(doc.RootElement,39.38,117.04) is {Name:"当前位置",Latitude:39.38,Longitude:117.04},
                "Malformed reverse geocoding retains valid Windows coordinates: "+payload);
        }
        using(var health=new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("{\"configured\":true}")})
            check(WeatherProxyHealth.IsConfigured(health,default).GetAwaiter().GetResult(),"Weather proxy health reads the configured flag");
        using(var health=new HttpResponseMessage(HttpStatusCode.OK){Content=new StreamContent(new NonSeekableResponse(new byte[WeatherProxyHealth.MaxBytes+1]))})
        {
            try{WeatherProxyHealth.IsConfigured(health,default).GetAwaiter().GetResult();check(false,"Unknown-length weather health responses are bounded");}
            catch(InvalidDataException){check(true,"Unknown-length weather health responses are bounded");}
        }

        using(var doc=JsonDocument.Parse("""{"x":null,"properties":{"timeseries":[null,{"time":"bad"},{"time":"2026-11-30T10:00:00Z","data":{"instant":{"details":{"air_temperature":5,"relative_humidity":null}}}}]}}"""))
        {
            var parsed=PublicWeatherPayload.MetSeries(doc.RootElement);
            check(parsed.Count==1&&parsed[0].Temperature==5&&parsed[0].Humidity==null&&PublicWeatherPayload.Number(doc.RootElement,"x")==null,
                "Public forecast parsing retains valid MET hours and optional nulls");
            try{PublicWeatherPayload.RequiredNumber(doc.RootElement,"x");check(false,"Malformed primary weather must request fallback");}
            catch(InvalidDataException){check(true,"Malformed primary weather must request fallback");}
        }
        using(var doc=JsonDocument.Parse("""{"properties":{"timeseries":[]}}"""))
        {
            try{PublicWeatherPayload.MetSeries(doc.RootElement);check(false,"Empty MET response reports a clean provider failure");}
            catch(InvalidDataException){check(true,"Empty MET response reports a clean provider failure");}
        }
        using(var doc=JsonDocument.Parse("""
            [null,{"lat":"NaN","lon":"117"},{"name":"空值","lat":"90.1","lon":"117"},
             {"name":"  ","lat":"39.38","lon":"117.04","display_name":"天津市，中国"},
             {"name":"北京","lat":39.9,"lon":"116.4"}]
            """))
        {
            var cities=PublicWeatherPayload.NominatimCities(doc.RootElement," 武清区 ");
            check(cities.Count==2&&cities[0] is {Name:"武清区",Latitude:39.38,Longitude:117.04,TimeZone:"Asia/Shanghai"}&&
                cities[1].Name=="北京","District fallback keeps valid neighbors and fills blank city names without accepting invalid coordinates");
        }
        var top=HoverPlacement.Place(new(-1600,54,0,900),new(-1508,0,-1400,50),264,160,5);
        var bottom=HoverPlacement.Place(new(-1600,0,0,850),new(-140,850,-40,900),264,160,5);
        check(top.Top>=54&&top.Bottom<=900&&top.Left>=-1600&&bottom.Bottom<=850&&bottom.Right<=0,
            "Taskbar hover places below a top bar or above a bottom bar inside the owner's monitor, including negative origins");

        var directory=Directory.CreateTempSubdirectory("lumibar-weather-regression-");
        try
        {
            var now=new DateTime(2026,11,30,3,0,0,DateTimeKind.Utc);
            var sample=new Forecast(7,6,3,50,12,90,null,[],[],now,null,null,null,null,Source:"和风天气");
            var old=key.LegacyCoordinates(origin);
            AtomicStore.Write(Path.Combine(directory.FullName,old.CacheName(sample.Source)),JsonSerializer.Serialize(sample));
            check(WeatherCache.Read(directory.FullName,key,origin)?.Source=="和风天气"&&
                WeatherCache.Read(directory.FullName,WeatherRequestIdentity.From(origin,"Auto","https://elsewhere.example"),origin)==null&&
                WeatherCache.Read(directory.FullName,WeatherRequestIdentity.From(origin,"Public",""),origin)==null,
                "Legacy forecast cache can recover offline without crossing source or proxy boundaries");

            var current=sample with{Updated=now.AddMinutes(1),Temperature=9};
            var latest=Path.Combine(directory.FullName,key.CacheName(current.Source));
            AtomicStore.Write(latest,JsonSerializer.Serialize(current));
            File.SetLastWriteTimeUtc(latest,now);
            check(WeatherCache.Read(directory.FullName,key,origin)?.Temperature==9,
                "Weather cache selects the newest forecast across compatible cache versions");

            var protectedPath=Path.Combine(directory.FullName,"weather-provider.json");
            var expired=Path.Combine(directory.FullName,"weather--10.25-20.5.json");
            File.WriteAllText(protectedPath,"preserve");
            File.WriteAllText(expired,"old");
            File.SetLastWriteTimeUtc(protectedPath,now.AddDays(-10));
            File.SetLastWriteTimeUtc(expired,now.AddDays(-10));
            for(var i=0;i<45;i++)
            {
                var route=WeatherRequestIdentity.From(origin with{Latitude=1+i*.01},"Public","");
                var path=Path.Combine(directory.FullName,route.CacheName("Open-Meteo"));
                File.WriteAllText(path,"cache");
                File.SetLastWriteTimeUtc(path,now.AddHours(-i-1));
            }
            WeatherCache.Prune(directory.FullName,now);
            check(directory.EnumerateFiles("weather-*.json").Count()==33&&
                File.Exists(protectedPath)&&File.Exists(latest)&&!File.Exists(expired),
                "Weather cache retains at most 32 recent forecast files, removes expired legacy files and keeps configuration");
        }
        finally{directory.Delete(recursive:true);}

        // WeatherCenterModel regressions: non-negative Y-axis, dew point estimation, life index colors, moon phases, numeric parsing, tick formatting
        var flatZeroRain=WeatherCenterModel.ComputeAxisRange([0,0,0],allowNegative:false,anchorZero:true,hardMax:100,defaultZeroMax:100);
        var nonzeroRain=WeatherCenterModel.ComputeAxisRange([20,45,60],allowNegative:false,anchorZero:true,hardMax:100,defaultZeroMax:100);
        var flatMaxHumidity=WeatherCenterModel.ComputeAxisRange([100,100],allowNegative:false,anchorZero:false,hardMax:100,defaultZeroMax:100);
        var negTemp=WeatherCenterModel.ComputeAxisRange([-5,-5],allowNegative:true);
        var negClamped=WeatherCenterModel.ComputeAxisRange([-10,-2],allowNegative:false,anchorZero:true,defaultZeroMax:10);
        var emptyAxis=WeatherCenterModel.ComputeAxisRange([double.NaN,double.PositiveInfinity],allowNegative:false,defaultZeroMax:20);
        var hugeAxis=WeatherCenterModel.ComputeAxisRange([double.MaxValue],allowNegative:false);
        check(flatZeroRain.Min==0&&flatZeroRain.Max==100&&nonzeroRain.Min==0&&nonzeroRain.Max==60&&
            flatMaxHumidity.Min>=0&&flatMaxHumidity.Max==100&&negTemp.Min<-5&&negTemp.Max>-5&&
            negClamped.Min==0&&negClamped.Max==10&&emptyAxis.Min==0&&emptyAxis.Max==20&&
            double.IsFinite(hugeAxis.Min)&&double.IsFinite(hugeAxis.Max),
            "Trend axis bounds anchor non-negative rain charts at 0, cap humidity at 100, handle NaN/negative/extreme values, and preserve negative temperatures");

        check(WeatherCenterModel.FormatAxisTick(0.04,0.04)=="0.04"&&
            WeatherCenterModel.FormatAxisTick(0.02,0.04)=="0.02"&&
            WeatherCenterModel.FormatAxisTick(1013.4,0.3)=="1013.4"&&
            WeatherCenterModel.FormatAxisTick(1013.2,0.3)=="1013.2"&&
            WeatherCenterModel.FormatAxisTick(1020,12)=="1020",
            "Axis tick formatter adapts decimal precision for trace rain and narrow pressure spans");

        var estDew=WeatherCenterModel.EstimateDewPointC(5.05,70);
        var estSat=WeatherCenterModel.EstimateDewPointC(20,100);
        var estCold=WeatherCenterModel.EstimateDewPointC(-20,60);
        check(estDew is > -0.5 and < 0.5 && estSat is > 19.9 and < 20.1 && estCold is < -20 &&
            WeatherCenterModel.EstimateDewPointC(20,0)==null && WeatherCenterModel.EstimateDewPointC(20,120)==null &&
            WeatherCenterModel.EstimateDewPointC(-250,50)==null && WeatherCenterModel.EstimateDewPointC(double.NaN,50)==null,
            "Magnus-Tetens dew point estimate matches thermodynamic values and rejects out-of-range inputs");

        check(WeatherCenterModel.ClassifyLifeIndex("适宜") == LifeIndexLevel.Optimal &&
            WeatherCenterModel.ClassifyLifeIndex("极不易发") == LifeIndexLevel.Optimal &&
            WeatherCenterModel.ClassifyLifeIndex("最弱") == LifeIndexLevel.Optimal &&
            WeatherCenterModel.ClassifyLifeIndex("较适宜") == LifeIndexLevel.Positive &&
            WeatherCenterModel.ClassifyLifeIndex("较少开启") == LifeIndexLevel.Positive &&
            WeatherCenterModel.ClassifyLifeIndex("良") == LifeIndexLevel.Positive &&
            WeatherCenterModel.ClassifyLifeIndex("一般") == LifeIndexLevel.Moderate &&
            WeatherCenterModel.ClassifyLifeIndex("较易发") == LifeIndexLevel.Moderate &&
            WeatherCenterModel.ClassifyLifeIndex("去油") == LifeIndexLevel.Moderate &&
            WeatherCenterModel.ClassifyLifeIndex("较不宜") == LifeIndexLevel.Caution &&
            WeatherCenterModel.ClassifyLifeIndex("长时间开启") == LifeIndexLevel.Caution &&
            WeatherCenterModel.ClassifyLifeIndex("不宜") == LifeIndexLevel.Alert &&
            WeatherCenterModel.ClassifyLifeIndex("不舒适") == LifeIndexLevel.Alert &&
            WeatherCenterModel.ClassifyLifeIndex("极易发") == LifeIndexLevel.Alert &&
            WeatherCenterModel.ClassifyLifeIndex("冷") == LifeIndexLevel.Cool &&
            WeatherCenterModel.ClassifyLifeIndex("开启制暖空调") == LifeIndexLevel.Cool &&
            WeatherCenterModel.ClassifyLifeIndex("保湿") == LifeIndexLevel.Cool &&
            WeatherCenterModel.ClassifyLifeIndex(null,"3") == LifeIndexLevel.Moderate,
            "Life index tone classifier distinguishes optimal, positive, moderate, caution, alert, and cool categories");

        var newMoon=WeatherCenterModel.ResolveMoonPhase("新月");
        var waxCres=WeatherCenterModel.ResolveMoonPhase("娥眉月");
        var firstQ=WeatherCenterModel.ResolveMoonPhase("上弦月");
        var waxGib=WeatherCenterModel.ResolveMoonPhase("盈凸月");
        var fullMoon=WeatherCenterModel.ResolveMoonPhase("满月");
        var wanGib=WeatherCenterModel.ResolveMoonPhase("亏凸月");
        var lastQ=WeatherCenterModel.ResolveMoonPhase("下弦月");
        var crescent=WeatherCenterModel.ResolveMoonPhase("残月");
        var unknownMoon=WeatherCenterModel.ResolveMoonPhase("");
        check(newMoon is {Illumination:0,IsKnown:true} &&
            waxCres is {Illumination:>0 and <0.5,Waxing:true,IsKnown:true} &&
            firstQ is {Illumination:0.5,Waxing:true,IsKnown:true} &&
            waxGib is {Illumination:>0.5 and <1,Waxing:true,IsKnown:true} &&
            fullMoon is {Illumination:1,IsKnown:true} &&
            wanGib is {Illumination:>0.5 and <1,Waxing:false,IsKnown:true} &&
            lastQ is {Illumination:0.5,Waxing:false,IsKnown:true} &&
            crescent is {Illumination:>0 and <0.5,Waxing:false,IsKnown:true} &&
            !unknownMoon.IsKnown,
            "Moon phase resolver maps all 8 lunar phase labels accurately and marks unknown labels");

        var parsedTemp=WeatherCenterModel.TryParseNumeric("-3.5°C");
        var parsedAqi=WeatherCenterModel.TryParseNumeric("82 CN AQI");
        var parsedPlus=WeatherCenterModel.TryParseNumeric("+12.");
        var parsedDash=WeatherCenterModel.TryParseNumeric("—");
        check(parsedTemp is {Value:-3.5,Decimals:1,Suffix:"°C"} &&
            parsedTemp.Value.Format(-0.01)=="0.0°C" &&
            parsedTemp.Value.Format(double.NaN)=="—°C" &&
            parsedAqi is {Value:82,Decimals:0,Suffix:" CN AQI"} &&
            parsedPlus is {Value:12,Decimals:0,Suffix:"."} &&
            parsedDash==null,
            "Numeric text parser extracts tabular values cleanly, avoids -0, handles non-finite formatting, and skips non-numeric readings");

        using(var proxyDoc=JsonDocument.Parse("""
            {"forecast":{"temperature":5.1,"feelsLike":2.4,"code":1,"humidity":70,"wind":7.4,"windDirection":338,"rain":0,
            "hours":[{"time":"2026-12-02T21:00","temperature":4.6,"code":1,"rain":0,"cloudCover":69,"dewPointC":0.4,"visibilityKm":13.5}],
            "days":[],"updated":"2026-12-02T12:00:00Z","source":"和风天气","dewPointC":0.1,"visibilityKm":12.3,"windGustKmh":16.2,"precipitationMm":0.0,"cloudCover":55}}
            """))
        {
            var parsedProxy=WeatherProxyPayload.Read(proxyDoc.RootElement);
            check(parsedProxy.DewPointC==0.1&&parsedProxy.VisibilityKm==12.3&&parsedProxy.WindGustKmh==16.2&&
                parsedProxy.PrecipitationMm==0.0&&parsedProxy.CloudCover==55&&parsedProxy.Hours[0].CloudCover==69,
                "Weather proxy payload deserializes new optional current and hourly fields cleanly");
        }
    }

    private sealed class NonSeekableResponse(byte[] bytes):MemoryStream(bytes)
    {
        public override bool CanSeek=>false;
    }
}
