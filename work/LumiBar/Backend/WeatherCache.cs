using System.Text.RegularExpressions;

namespace LumiBar;

internal static class WeatherCache
{
    private static readonly Regex CacheName = new(
        @"^weather-(?:[A-Fa-f0-9]{64}-(?:qweather|open-meteo|met)|-?[0-9]+(?:\.[0-9]+)?(?:[Ee][+-]?[0-9]+)?--?[0-9]+(?:\.[0-9]+)?(?:[Ee][+-]?[0-9]+)?)\.json$",
        RegexOptions.CultureInvariant);

    internal static Forecast? Read(string directory, WeatherRequestIdentity current, City? city)
    {
        Forecast? newest = null;
        var legacy = city == null ? current : current.LegacyCoordinates(city);
        foreach (var source in current.Sources)
        {
            var file = current.CacheName(source);
            ReadFile(file, source);
            var previous = legacy.CacheName(source);
            if (previous != file) ReadFile(previous, source);
        }
        return newest;

        void ReadFile(string file, string source)
        {
            var forecast = AtomicStore.Read<Forecast>(Path.Combine(directory, file));
            if (forecast?.Source == source && (newest == null || forecast.Updated > newest.Updated))
                newest = forecast;
        }
    }

    internal static void Prune(string directory, DateTime utcNow)
    {
        var cutoff = utcNow.AddDays(-7);
        var files = new DirectoryInfo(directory).EnumerateFiles("weather-*.json")
            .Where(file => CacheName.IsMatch(file.Name))
            .OrderByDescending(file => file.LastWriteTimeUtc)
            .ThenBy(file => file.Name, StringComparer.Ordinal);
        var kept = 0;
        foreach (var file in files)
        {
            if (file.LastWriteTimeUtc >= cutoff && kept < 32)
            {
                kept++;
                continue;
            }
            try { file.Delete(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }
}
