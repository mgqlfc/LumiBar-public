namespace LumiBar;
internal static class WeatherAir
{
    internal static string Caption(Forecast f)
    {
        if(f.Aqi is not {} aqi||!double.IsFinite(aqi)||aqi<0)return "暂无数据";
        var category=f.AqiCategory;
        if(string.IsNullOrWhiteSpace(category))category=f.AqiStandard=="CN AQI"?aqi<=50?"优":aqi<=100?"良":aqi<=150?"轻度污染":aqi<=200?"中度污染":aqi<=300?"重度污染":"严重污染":aqi<=50?"优":aqi<=100?"中等":aqi<=150?"敏感人群":aqi<=200?"不健康":aqi<=300?"很不健康":"危险";
        return category;
    }
}
