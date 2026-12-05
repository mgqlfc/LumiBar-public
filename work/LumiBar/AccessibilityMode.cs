namespace LumiBar;

// Keep system accessibility read-only. An isolated preview may exercise the
// same branches without changing the user's Windows contrast theme.
internal static class AccessibilityMode
{
    private static readonly Windows.UI.ViewManagement.AccessibilitySettings Settings=new();
    private static int _inspection=-1;
    internal static bool HighContrast=>Volatile.Read(ref _inspection) is var value&&value>=0?value==1:Settings.HighContrast;
    internal static IDisposable Inspect(bool highContrast)
    {
        if(!App.FrontendBackend||string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("LUMIBAR_DATA_DIR")))
            throw new InvalidOperationException("Accessibility inspection requires an isolated preview.");
        return new Scope(Interlocked.Exchange(ref _inspection,highContrast?1:0));
    }
    private sealed class Scope(int previous):IDisposable
    {
        private int _disposed;
        public void Dispose(){if(Interlocked.Exchange(ref _disposed,1)==0)Interlocked.Exchange(ref _inspection,previous);}
    }
}
