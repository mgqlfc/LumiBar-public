namespace LumiBar;

internal static class FontDefaults
{
    internal const string Chinese="OPPO Sans 4.0",Western="Geist";
    internal static bool IsChinese(string? family)=>string.Equals(family?.Trim(),Chinese,StringComparison.OrdinalIgnoreCase);
    internal static bool IsWestern(string? family)=>string.Equals(family?.Trim(),Western,StringComparison.OrdinalIgnoreCase);
}
