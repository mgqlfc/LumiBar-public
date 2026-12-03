using System;
using System.IO;
using System.Text.Json;

namespace AntigravityFrontend.Sdk;

public sealed class PluginConfig
{
    public string EndpointPath { get; set; } = "";
    public bool UseMockMode { get; set; } = false;
    public bool EnableTaskbarTakeover { get; set; } = true;
    public string PopupTrigger { get; set; } = "Click"; // Click | Hover
    public string PopupDirection { get; set; } = "Up";  // Up | Down
    public int HoverDelayMs { get; set; } = 220;
    public int ConfigVersion { get; set; } = 0;
    public double LyricsFlyoutWidth { get; set; } = 533;
    public double LyricsFlyoutHeight { get; set; } = 420;
    public double WeatherFlyoutWidth { get; set; } = 436;
    public double WeatherFlyoutHeight { get; set; } = 900;
    public bool PinLyricsFlyout { get; set; } = false;
    public bool PinWeatherFlyout { get; set; } = false;
    public bool CloseOnDeactivate { get; set; } = true;
    public bool FloatingDesktopMode { get; set; } = false;
    public int SimulatedAvailableWidth { get; set; } = 520;

    public static string OfficialEndpointPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "LumiBar",
        "frontend-endpoint.json");

    public static string PreviewEndpointPath
    {
        get
        {
            var env = Environment.GetEnvironmentVariable("LUMIBAR_PREVIEW_ENDPOINT")?.Trim();
            if (!string.IsNullOrWhiteSpace(env))
                return env;

            var dir = AppContext.BaseDirectory;
            for (int i = 0; i < 9 && !string.IsNullOrEmpty(dir); i++)
            {
                var candidate = Path.Combine(dir, "work", "frontend-dev-data", "frontend-endpoint.json");
                if (File.Exists(candidate) || Directory.Exists(Path.GetDirectoryName(candidate)))
                    return candidate;
                var parent = Directory.GetParent(dir);
                if (parent == null) break;
                dir = parent.FullName;
            }
            return OfficialEndpointPath;
        }
    }

    public static string? EnvEndpointOverride =>
        Environment.GetEnvironmentVariable("LUMIBAR_ENDPOINT_FILE")?.Trim();

    public static bool IsTaskbarLaunchMode =>
        string.Equals(
            Environment.GetEnvironmentVariable("LUMIBAR_RENDERER_MODE")?.Trim(),
            "taskbar",
            StringComparison.OrdinalIgnoreCase);

    public string ResolveEffectiveEndpointPath()
    {
        var env = EnvEndpointOverride;
        if (!string.IsNullOrWhiteSpace(env))
            return env;
        return string.IsNullOrWhiteSpace(EndpointPath) ? OfficialEndpointPath : EndpointPath.Trim();
    }

    private static string ConfigFilePath =>
        Path.Combine(AppContext.BaseDirectory, "antigravity-plugin.config.json");

    private static string UserDataConfigFilePath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "LumiBar",
            "antigravity-plugin.config.json");

    public static PluginConfig Load()
    {
        try
        {
            bool hasLocal = File.Exists(ConfigFilePath);
            bool hasUserData = File.Exists(UserDataConfigFilePath);
            string? pathToRead = hasLocal && hasUserData
                ? (File.GetLastWriteTimeUtc(UserDataConfigFilePath) > File.GetLastWriteTimeUtc(ConfigFilePath)
                    ? UserDataConfigFilePath
                    : ConfigFilePath)
                : (hasLocal ? ConfigFilePath : (hasUserData ? UserDataConfigFilePath : null));
            if (pathToRead != null)
            {
                var json = File.ReadAllText(pathToRead);
                var parsed = JsonSerializer.Deserialize<PluginConfig>(json);
                if (parsed != null)
                {
                    if (string.IsNullOrWhiteSpace(parsed.EndpointPath))
                        parsed.EndpointPath = OfficialEndpointPath;
                    if (parsed.ConfigVersion < 8)
                    {
                        if (parsed.WeatherFlyoutHeight < 860)
                            parsed.WeatherFlyoutHeight = 900;
                        if (parsed.WeatherFlyoutWidth < 432)
                            parsed.WeatherFlyoutWidth = 436;
                        parsed.LyricsFlyoutWidth = 533;
                        parsed.LyricsFlyoutHeight = 420;
                        parsed.ConfigVersion = 8;
                        parsed.Save();
                    }
                    return ApplyLaunchOverrides(parsed);
                }
            }
        }
        catch { }
        return ApplyLaunchOverrides(new PluginConfig { ConfigVersion = 8, EndpointPath = OfficialEndpointPath });
    }

    private static PluginConfig ApplyLaunchOverrides(PluginConfig config)
    {
        if (string.IsNullOrWhiteSpace(config.EndpointPath))
            config.EndpointPath = OfficialEndpointPath;
        if (IsTaskbarLaunchMode || !string.IsNullOrWhiteSpace(EnvEndpointOverride))
        {
            config.UseMockMode = false;
            config.EnableTaskbarTakeover = true;
        }
        return config;
    }

    public void Save()
    {
        try
        {
            var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            try
            {
                File.WriteAllText(ConfigFilePath, json);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
            {
                var dir = Path.GetDirectoryName(UserDataConfigFilePath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);
                File.WriteAllText(UserDataConfigFilePath, json);
            }
        }
        catch { }
    }
}
