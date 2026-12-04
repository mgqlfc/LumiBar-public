using Microsoft.Win32;

namespace LumiBar;

internal static class BrowserApplicationIds
{
    // Firefox's standard Windows installation ID remains meaningful in old
    // lyric records even if Firefox is no longer installed on this machine.
    internal const string StandardFirefoxId="308046B0AF4A39CB";
    private const string PrivateSuffix=";PrivateBrowsingAUMID";
    private static readonly string[] MozillaKeys=
        [@"SOFTWARE\Mozilla\Firefox\TaskBarIDs",@"SOFTWARE\Mozilla\Zen\TaskBarIDs",@"SOFTWARE\Mozilla\Zen Browser\TaskBarIDs"];
    private static readonly string[] BrowserNames=["msedge","chrome","firefox","brave","vivaldi","opera","chromium"];
    private static readonly Lazy<Dictionary<string,HashSet<string>>> Registrations=new(ReadRegistrations);

    internal static bool IsRegisteredBrowser(string source)=>
        TaskbarId(source) is {} id&&(StandardFirefoxId.Equals(id,StringComparison.OrdinalIgnoreCase)||
            Registrations.Value.ContainsKey(id));

    internal static bool NameLooksLikeBrowser(string source)
    {
        foreach(var name in BrowserNames)
            if(source.Contains(name,StringComparison.OrdinalIgnoreCase))return true;
        return IsZen(source)||source.StartsWith("ZenBrowser.",StringComparison.OrdinalIgnoreCase)||
            source.Contains("MicrosoftEdge",StringComparison.OrdinalIgnoreCase);
    }

    internal static bool MatchesWindow(string source,string processName,Func<string?> executablePath)
    {
        if(TaskbarId(source) is not {} id)
        {
            if(IsZen(processName))return IsZen(source)||source.StartsWith("ZenBrowser.",StringComparison.OrdinalIgnoreCase);
            if(processName.Equals("msedge",StringComparison.OrdinalIgnoreCase))
                return source.Contains("msedge",StringComparison.OrdinalIgnoreCase)||
                    source.Contains("MicrosoftEdge",StringComparison.OrdinalIgnoreCase);
            return NameLooksLikeBrowser(processName)&&source.Contains(processName,StringComparison.OrdinalIgnoreCase);
        }
        if(!IsGeckoExecutable(processName)||!IsRegisteredBrowser(source)||executablePath() is not {} path)return false;
        return MatchesRegisteredExecutable(id,path,Registrations.Value)||
            StandardFirefoxId.Equals(id,StringComparison.OrdinalIgnoreCase)&&IsDefaultFirefoxPath(path);
    }

    internal static string? TaskbarId(string source)
    {
        var value=source.AsSpan();
        if(value.EndsWith(PrivateSuffix,StringComparison.OrdinalIgnoreCase))value=value[..^PrivateSuffix.Length];
        if(value.Length!=16)return null;
        foreach(var c in value)
            if(c is not (>= '0' and <= '9' or >= 'a' and <= 'f' or >= 'A' and <= 'F'))return null;
        return value.ToString();
    }

    internal static bool MatchesRegisteredExecutable(string source,string executablePath,
        IReadOnlyDictionary<string,HashSet<string>> registrations)=>
        TaskbarId(source) is {} id&&IsGeckoExecutable(Path.GetFileName(executablePath))&&
            DirectoryName(Path.GetDirectoryName(executablePath)) is {} directory&&
            registrations.TryGetValue(id,out var paths)&&paths.Contains(directory);

    private static bool IsGeckoExecutable(string name)=>
        name.Equals("firefox",StringComparison.OrdinalIgnoreCase)||name.Equals("firefox.exe",StringComparison.OrdinalIgnoreCase)||
        IsZen(name);

    private static bool IsZen(string name)=>
        name.Equals("zen",StringComparison.OrdinalIgnoreCase)||name.Equals("zen.exe",StringComparison.OrdinalIgnoreCase)||
        name.Equals("zen-browser",StringComparison.OrdinalIgnoreCase)||name.Equals("zen-browser.exe",StringComparison.OrdinalIgnoreCase);

    private static bool IsDefaultFirefoxPath(string path)
    {
        if(!Path.GetFileName(path).Equals("firefox.exe",StringComparison.OrdinalIgnoreCase)||
            DirectoryName(Path.GetDirectoryName(path)) is not {} directory)return false;
        foreach(var option in new[]{Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86})
        {
            var root=Environment.GetFolderPath(option);
            if(root.Length>0&&directory.Equals(Path.Combine(root,"Mozilla Firefox"),StringComparison.OrdinalIgnoreCase))return true;
        }
        return false;
    }

    private static string? DirectoryName(string? path)
    {
        if(string.IsNullOrWhiteSpace(path)||!Path.IsPathFullyQualified(path))return null;
        try{return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));}
        catch(Exception ex) when(ex is ArgumentException or IOException or NotSupportedException){return null;}
    }

    private static Dictionary<string,HashSet<string>> ReadRegistrations()
    {
        var known=new Dictionary<string,HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        if(!OperatingSystem.IsWindows())return known;
        foreach(var hive in new[]{RegistryHive.CurrentUser,RegistryHive.LocalMachine})
        foreach(var view in new[]{RegistryView.Registry64,RegistryView.Registry32})
        foreach(var registryPath in MozillaKeys)
        {
            try
            {
                using var baseKey=RegistryKey.OpenBaseKey(hive,view);
                using var key=baseKey.OpenSubKey(registryPath);
                if(key==null)continue;
                foreach(var name in key.GetValueNames())
                {
                    if(DirectoryName(name) is not {} directory||key.GetValue(name) is not string value||
                        TaskbarId(value) is not {} id)continue;
                    if(!known.TryGetValue(id,out var paths))known[id]=paths=new(StringComparer.OrdinalIgnoreCase);
                    paths.Add(directory);
                }
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException){}
        }
        return known;
    }
}
