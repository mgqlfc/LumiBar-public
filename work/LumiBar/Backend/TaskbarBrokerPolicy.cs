namespace LumiBar;

internal static class TaskbarBrokerPolicy
{
    internal static bool IsResidentComponent(string path)
    {
        var name=path.Replace('\\','/').Split('/').Last();
        const string prefix="LumiBar.TaskbarBridge.";
        if(!name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)||!name.EndsWith(".dll",StringComparison.OrdinalIgnoreCase))return false;
        var identity=name[prefix.Length..^4];
        return identity.Equals("v6",StringComparison.OrdinalIgnoreCase)||identity.Length==20&&identity.All(Uri.IsHexDigit);
    }
}
