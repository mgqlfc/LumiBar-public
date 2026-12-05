using Microsoft.Win32;
namespace LumiBar;
internal static class StartupRegistration
{
    private const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    internal static bool IsEnabled()
    {
        using var key=Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue("LumiBar") is string value&&
            string.Equals(value.Trim(),$"\"{Environment.ProcessPath}\"",StringComparison.OrdinalIgnoreCase);
    }

    internal static void Apply(bool enabled)
    {
        using var key=Registry.CurrentUser.CreateSubKey(RunKey);
        if(enabled){var command=$"\"{Environment.ProcessPath}\"";if(key.GetValue("LumiBar") as string!=command)key.SetValue("LumiBar",command);}
        else key.DeleteValue("LumiBar",false);
    }
}
