using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using Windows.Devices.Geolocation;

namespace LumiBar;
internal sealed class LocationPermissionException() : InvalidOperationException("尚未获得定位权限，请在 Windows 设置中允许定位，或手动选择城市。") { }
internal sealed class WeatherService
{
    internal static readonly HttpClient Http=new(){Timeout=TimeSpan.FromSeconds(18)};
    static WeatherService()
    {
        var version=typeof(WeatherService).Assembly.GetName().Version;
        Http.DefaultRequestHeaders.UserAgent.ParseAdd($"LumiBar/{version?.ToString(3)??"0.0.0"} (Windows desktop weather and media)");
    }
    private static string Num(double n)=>n.ToString(CultureInfo.InvariantCulture);
    public async Task<List<City>> Search(string query,CancellationToken ct=default)
    {
        using var doc=JsonDocument.Parse(await Http.GetStringAsync($"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(query)}&count=12&language=zh&format=json",ct));
        var results=PublicWeatherPayload.Property(doc.RootElement,"results");
        if(results.ValueKind!=JsonValueKind.Array)return await SearchDistrict(query,ct);
        var cities=new List<City>();
        foreach(var result in results.EnumerateArray())
        {
            var name=PublicWeatherPayload.Text(result,"name");
            if(string.IsNullOrWhiteSpace(name)||PublicWeatherPayload.Number(result,"latitude") is not {} latitude||
                PublicWeatherPayload.Number(result,"longitude") is not {} longitude)continue;
            var region=string.Join(" · ",new[]{PublicWeatherPayload.Text(result,"admin1"),PublicWeatherPayload.Text(result,"country")}
                .Where(value=>!string.IsNullOrWhiteSpace(value)));
            cities.Add(new(name,latitude,longitude,region,PublicWeatherPayload.Text(result,"timezone")??""));
        }
        return cities.Count==0?await SearchDistrict(query,ct):cities;
    }
    private static readonly SemaphoreSlim GeoGate=new(1,1);
    private static DateTime LastGeo;
    private static async Task<List<City>> SearchDistrict(string query,CancellationToken ct)
    {
        await GeoGate.WaitAsync(ct);try{
            var delay=1000-(DateTime.UtcNow-LastGeo).TotalMilliseconds;if(delay>0)await Task.Delay((int)delay,ct);LastGeo=DateTime.UtcNow;
            using var doc=JsonDocument.Parse(await Http.GetStringAsync($"https://nominatim.openstreetmap.org/search?q={Uri.EscapeDataString(query)}&format=jsonv2&limit=6&accept-language=zh-CN",ct));
            return PublicWeatherPayload.NominatimCities(doc.RootElement,query);
        }finally{GeoGate.Release();}
    }
    public async Task<City> Locate(CancellationToken ct=default,City? stableCity=null)
    {
        Geoposition pos;
        try
        {
            var access=await Geolocator.RequestAccessAsync().AsTask(ct);
            if(access!=GeolocationAccessStatus.Allowed)throw new LocationPermissionException();
            var locator=new Geolocator{DesiredAccuracy=PositionAccuracy.High};
            pos=await locator.GetGeopositionAsync(TimeSpan.FromSeconds(30),TimeSpan.FromSeconds(30)).AsTask(ct);
        }
        catch(Exception ex) when(!ct.IsCancellationRequested&&(ex is UnauthorizedAccessException||ex.HResult==unchecked((int)0x80070005)))
        {
            throw new LocationPermissionException();
        }
        App.Trace("location-source",$"source={pos.Coordinate.PositionSource}; accuracyMeters={pos.Coordinate.Accuracy:0}");
        var latitude=pos.Coordinate.Point.Position.Latitude;var longitude=pos.Coordinate.Point.Position.Longitude;
        if(!double.IsFinite(latitude)||!double.IsFinite(longitude)||latitude is <-90 or >90||longitude is <-180 or >180)
            throw new InvalidDataException("系统返回的位置无效，请重试定位或手动选择城市。");
        if(stableCity!=null&&stableCity.Name!="当前位置"&&SavedCities.Same(stableCity,new City("",latitude,longitude)))return stableCity;
        await GeoGate.WaitAsync(ct);
        try
        {
            var delay=1000-(DateTime.UtcNow-LastGeo).TotalMilliseconds;if(delay>0)await Task.Delay((int)delay,ct);LastGeo=DateTime.UtcNow;
            using var doc=JsonDocument.Parse(await Http.GetStringAsync($"https://nominatim.openstreetmap.org/reverse?lat={Num(latitude)}&lon={Num(longitude)}&format=jsonv2&zoom=10&addressdetails=1&accept-language=zh-CN",ct));
            return GpsCityName.Resolve(doc.RootElement,latitude,longitude);
        }
        catch(Exception ex) when(!ct.IsCancellationRequested&&ex is (HttpRequestException or OperationCanceledException or JsonException)){return new City("当前位置",latitude,longitude);}
        finally{GeoGate.Release();}
    }
    public async Task<Forecast> Get(City city,WeatherRequestIdentity identity,CancellationToken ct)
    {
        if(identity.ProxyUrl is {} proxyUrl){
            try{return await WeatherProxyClient.Get(city,proxyUrl,ct);}
            catch(Exception ex) when(!ct.IsCancellationRequested&&ex is (HttpRequestException or OperationCanceledException or JsonException or KeyNotFoundException or InvalidDataException or FormatException or InvalidOperationException)){App.Trace("weather-proxy","unavailable; using public source");}
        }
        try{return await GetPrimary(city,ct);}
        catch(Exception ex) when(!ct.IsCancellationRequested&&ex is (HttpRequestException or OperationCanceledException or JsonException or KeyNotFoundException or FormatException or InvalidOperationException or InvalidDataException)){
            App.Log("weather primary; trying MET Norway",ex);
            return await GetFallback(city,ct);
        }
    }
    private async Task<Forecast> GetPrimary(City city,CancellationToken ct=default)
    {
        var ll=$"latitude={Num(city.Latitude)}&longitude={Num(city.Longitude)}";
        var url=$"https://api.open-meteo.com/v1/forecast?{ll}&current=is_day,temperature_2m,relative_humidity_2m,apparent_temperature,weather_code,wind_speed_10m,wind_direction_10m,wind_gusts_10m,pressure_msl,dew_point_2m,visibility,precipitation,cloud_cover&hourly=is_day,temperature_2m,weather_code,precipitation_probability,precipitation,apparent_temperature,relative_humidity_2m,pressure_msl,wind_speed_10m,wind_direction_10m,wind_gusts_10m,visibility,dew_point_2m,uv_index,cloud_cover&daily=sunrise,sunset,weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max,uv_index_max,wind_gusts_10m_max&timezone=auto&forecast_days=10&minutely_15=precipitation,rain,showers,snowfall&forecast_minutely_15=12";
        using var airRequest=CancellationTokenSource.CreateLinkedTokenSource(ct);
        airRequest.CancelAfter(TimeSpan.FromSeconds(8));
        var forecastTask=Http.GetStringAsync(url,ct);
        var airTask=ReadAir(city,airRequest.Token);
        using var doc=JsonDocument.Parse(await forecastTask);
        var root=doc.RootElement;var current=root.GetProperty("current");var hourly=root.GetProperty("hourly");var daily=root.GetProperty("daily");
        var timeZone=PublicWeatherPayload.Text(root,"timezone");
        var zone=WeatherClock.Zone(timeZone)??WeatherClock.FixedZone(PublicWeatherPayload.Number(root,"utc_offset_seconds"))??WeatherClock.Zone(city.TimeZone);
        var observation=WeatherClock.Timestamp(PublicWeatherPayload.Text(current,"time"),zone)??
            throw new InvalidDataException("Open-Meteo 未返回有效实况时间。");
        var cityNow=WeatherClock.Local(observation,zone);
        var temperatureNow=PublicWeatherPayload.RequiredNumber(current,"temperature_2m");
        var feelsNow=PublicWeatherPayload.Number(current,"apparent_temperature");
        var code=PublicWeatherPayload.Number(current,"weather_code") is {} conditionCode && conditionCode is >=0 and <=999?(int)conditionCode:3;
        var humidityNow=PublicWeatherPayload.RequiredNumber(current,"relative_humidity_2m");
        var windNow=PublicWeatherPayload.RequiredNumber(current,"wind_speed_10m");
        var windDirection=PublicWeatherPayload.RequiredNumber(current,"wind_direction_10m");
        if(humidityNow is <0 or >100||windNow<0)throw new InvalidDataException("Open-Meteo 返回超范围的天气指标。");
        var hours=new List<HourForecast>();double? nextHourRain=null;
        for(var i=0;i<hourly.GetProperty("time").GetArrayLength();i++) {
            if(WeatherClock.Timestamp(ReadSlotText(hourly,"time",i),zone) is not {} stamp)continue;
            var t=WeatherClock.Local(stamp,zone);
            if(t<cityNow.AddMinutes(-59))continue;
            nextHourRain??=ReadSlot(hourly,"precipitation_probability",i);
            if(stamp<=observation||hours.Count>=48||ReadSlot(hourly,"temperature_2m",i) is not {} temperature)continue;
            hours.Add(new(t,temperature,ConditionCode(ReadSlot(hourly,"weather_code",i)),ReadSlot(hourly,"precipitation_probability",i),
                ReadSlot(hourly,"is_day",i) is {} day?day==1:null,ReadSlot(hourly,"apparent_temperature",i),
                ReadSlot(hourly,"relative_humidity_2m",i),ReadSlot(hourly,"pressure_msl",i),ReadSlot(hourly,"wind_speed_10m",i),
                ReadSlot(hourly,"wind_gusts_10m",i),ReadSlot(hourly,"visibility",i)/1000,ReadSlot(hourly,"dew_point_2m",i),
                ReadSlot(hourly,"uv_index",i),PrecipitationMm:ReadSlot(hourly,"precipitation",i),ForecastTime:stamp,
                WindDirection:ReadSlot(hourly,"wind_direction_10m",i),CloudCover:ReadSlot(hourly,"cloud_cover",i)));
        }
        var days=new List<DayForecast>();
        var dayCount=daily.GetProperty("time").GetArrayLength();
        for(var i=0;i<dayCount;i++)
        {
            if(WeatherClock.ProviderDay(ReadSlotText(daily,"time",i)) is not {} date||
                ReadSlot(daily,"temperature_2m_min",i) is not {} low||ReadSlot(daily,"temperature_2m_max",i) is not {} high||low>high)continue;
            days.Add(new(date,low,high,
                ConditionCode(ReadSlot(daily,"weather_code",i)),ReadSlot(daily,"precipitation_probability_max",i),
                ReadSlot(daily,"uv_index_max",i),ReadSlot(daily,"wind_gusts_10m_max",i),
                Astro:new(ReadSlotText(daily,"sunrise",i),ReadSlotText(daily,"sunset",i),null,null,null)));
        }
        if(dayCount>0&&days.Count==0)throw new InvalidDataException("Open-Meteo 未返回有效日期预报。");
        var (aqi,pm25,pm10,uvIndex,airError)=await airTask;
        ct.ThrowIfCancellationRequested();
        var forecast=new Forecast(temperatureNow,feelsNow??temperatureNow,code,humidityNow,windNow,windDirection,
            nextHourRain,hours,days,DateTime.Now,aqi,pm25,pm10,airError,EstimatedFeelsLike:feelsNow==null,
            ShortTermPrecipitation:Precipitation.Parse(root,DateTimeOffset.UtcNow),Sunrise:WeatherClock.DailyTime(daily,"sunrise"),
            Sunset:WeatherClock.DailyTime(daily,"sunset"),IsDay:WeatherClock.IsDay(current),
            PressureHpa:ReadNullable(current,"pressure_msl"),UvIndex:uvIndex,HourlyTimeZone:zone?.Id,ObservedAt:observation,
            DewPointC:ReadNullable(current,"dew_point_2m"),VisibilityKm:ReadNullable(current,"visibility")/1000,
            WindGustKmh:ReadNullable(current,"wind_gusts_10m"),PrecipitationMm:ReadNullable(current,"precipitation"),
            CloudCover:ReadNullable(current,"cloud_cover"));
        return forecast with{Alerts=WeatherAlerts.Parse(root,"Open-Meteo")};
    }
    static double? ReadNullable(JsonElement e,string p)=>PublicWeatherPayload.Number(e,p);
    private static int ConditionCode(double? code)=>code is >=0 and <=999?(int)code.Value:3;

    private static async Task<(double? Aqi,double? Pm25,double? Pm10,double? Uv,string? Error)> ReadAir(City city,CancellationToken ct)
    {
        try
        {
            var ll=$"latitude={Num(city.Latitude)}&longitude={Num(city.Longitude)}";
            using var air=JsonDocument.Parse(await Http.GetStringAsync($"https://air-quality-api.open-meteo.com/v1/air-quality?{ll}&current=us_aqi,pm2_5,pm10,uv_index&timezone=auto",ct));
            var current=air.RootElement.GetProperty("current");
            return(ReadNullable(current,"us_aqi"),ReadNullable(current,"pm2_5"),ReadNullable(current,"pm10"),ReadNullable(current,"uv_index"),null);
        }
        catch(Exception ex) when(ex is HttpRequestException or OperationCanceledException or JsonException or KeyNotFoundException or InvalidOperationException)
        {return(null,null,null,null,"空气质量暂时无法更新");}
    }
    static JsonElement Slot(JsonElement data,string name,int index) =>
        PublicWeatherPayload.Property(data,name) is {ValueKind:JsonValueKind.Array} values&&index<values.GetArrayLength()?values[index]:default;
    static double? ReadSlot(JsonElement data,string name,int index) =>
        Slot(data,name,index) is { ValueKind:JsonValueKind.Number } number&&number.TryGetDouble(out var value)&&double.IsFinite(value)?value:null;
    static string? ReadSlotText(JsonElement data,string name,int index) =>
        Slot(data,name,index) is { ValueKind:JsonValueKind.String } text?text.GetString():null;
    private async Task<Forecast> GetFallback(City city,CancellationToken ct)
    {
        var url=$"https://api.met.no/weatherapi/locationforecast/2.0/compact?lat={Num(Math.Round(city.Latitude,4))}&lon={Num(Math.Round(city.Longitude,4))}";
        using var airRequest=CancellationTokenSource.CreateLinkedTokenSource(ct);
        airRequest.CancelAfter(TimeSpan.FromSeconds(8));
        var forecastTask=Http.GetStringAsync(url,ct);
        var airTask=ReadAir(city,airRequest.Token);
        using var doc=JsonDocument.Parse(await forecastTask);
        var entries=PublicWeatherPayload.MetSeries(doc.RootElement);
        var cityZone=WeatherClock.CityZone(null,city);
        var zone=cityZone??TimeZoneInfo.Utc;
        var now=DateTimeOffset.UtcNow;
        var today=WeatherClock.Today(now,zone);
        static int Code(string? raw)
        {
            var symbol=raw??"";
            return symbol.Contains("thunder")?95:symbol.Contains("snow")?73:symbol.Contains("rain")?63:symbol.Contains("fog")?45:
                symbol.StartsWith("clearsky")?0:symbol.StartsWith("fair")?1:symbol.StartsWith("partlycloudy")?2:3;
        }
        var current=entries.Where(item=>item.Humidity is >=0 and <=100&&item.WindSpeed is >=0&&item.WindDirection.HasValue)
            .MinBy(item=>Math.Abs((item.At-now).TotalHours))??throw new InvalidDataException("MET Norway 未返回有效天气指标。");
        var temperature=current.Temperature;var humidity=current.Humidity!.Value;var wind=current.WindSpeed!.Value;
        var feels=temperature+.33*(humidity/100*6.105*Math.Exp(17.27*temperature/(237.7+temperature)))-.7*wind-4;
        if(!double.IsFinite(feels))feels=temperature;
        var list=entries.Select(item=>new HourForecast(WeatherClock.Local(item.At,zone),item.Temperature,Code(item.Condition),null,
            Humidity:item.Humidity,PressureHpa:item.Pressure,WindKmh:item.WindSpeed*3.6,WindGustKmh:item.Gust*3.6,
            DewPointC:item.DewPoint,ForecastTime:item.At,WindDirection:item.WindDirection)).OrderBy(item=>item.ForecastTime).ToList();
        var days=list.Where(hour=>hour.Time.Date>=today).GroupBy(hour=>hour.Time.Date).Select(rows=>new DayForecast(rows.Key,
            rows.Min(hour=>hour.Temperature),rows.Max(hour=>hour.Temperature),rows.GroupBy(hour=>hour.Code).MaxBy(group=>group.Count())!.Key,null)).Take(10).ToList();
        var (aqi,pm25,pm10,uvIndex,error)=await airTask;
        ct.ThrowIfCancellationRequested();
        var forecast=new Forecast(temperature,feels,Code(current.Condition),humidity,wind*3.6,current.WindDirection!.Value,null,
            list.Where(hour=>hour.ForecastTime>now).Take(48).ToList(),days,DateTime.Now,aqi,pm25,pm10,error,"MET Norway",true,zone.Id,
            PressureHpa:current.Pressure,UvIndex:uvIndex,HourlyTimeZone:zone.Id,ObservedAt:current.At,
            DewPointC:current.DewPoint,WindGustKmh:current.Gust*3.6,
            ProviderNote:cityZone==null?["城市时区暂缺，预报时间按 UTC 显示。"]:null);
        return forecast with{Alerts=WeatherAlerts.Parse(doc.RootElement,"MET Norway")};
    }
    internal void SaveCache(WeatherRequestIdentity identity,Forecast forecast)
    {
        if (!identity.Sources.Contains(forecast.Source)) return;
        try
        {
            AtomicStore.Write(Path.Combine(Preferences.DataPath,identity.CacheName(forecast.Source)),JsonSerializer.Serialize(forecast));
            WeatherCache.Prune(Preferences.DataPath,DateTime.UtcNow);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { App.Log("weather cache",ex); }
    }

    internal Forecast? Cached(WeatherRequestIdentity identity,City? city=null) =>
        WeatherCache.Read(Preferences.DataPath,identity,city);
}
