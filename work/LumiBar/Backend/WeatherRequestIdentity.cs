using System.Security.Cryptography;
using System.Text;

namespace LumiBar;

internal readonly record struct WeatherRequestIdentity(double Latitude, double Longitude, string? ProxyUrl)
{
    internal static WeatherRequestIdentity From(City city, string provider, string proxyUrl) =>
        new(Math.Round(city.Latitude, 3) + 0d, Math.Round(city.Longitude, 3) + 0d,
            provider == "Auto" ? WeatherProxyAddress.Normalize(proxyUrl) : null);

    internal WeatherRequestIdentity LegacyCoordinates(City city) =>
        this with { Latitude = city.Latitude, Longitude = city.Longitude };

    internal string Key
    {
        get
        {
            var identity = FormattableString.Invariant($"{Latitude:R}/{Longitude:R}/{ProxyUrl ?? "public"}");
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)));
        }
    }

    internal IEnumerable<string> Sources
    {
        get
        {
            if (ProxyUrl != null) yield return "和风天气";
            yield return "Open-Meteo";
            yield return "MET Norway";
        }
    }

    internal string CacheName(string source)
    {
        var suffix = source switch
        {
            "和风天气" => "qweather",
            "Open-Meteo" => "open-meteo",
            "MET Norway" => "met",
            _ => throw new ArgumentOutOfRangeException(nameof(source))
        };
        return $"weather-{Key}-{suffix}.json";
    }
}
