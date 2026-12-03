namespace LumiBar;

internal readonly record struct LyricLibraryCleanupResult(int Removed,int Skipped,int Failed,bool WasCancelled=false);

internal sealed class LyricLibraryCleanup(LyricLibraryStore library,string dataPath)
{
    internal LyricLibraryEntry[] GetSnapshot(IReadOnlySet<string> protectedKeys,string? activeKey)=>
        LyricLibraryDisplay.StalePlaceholders(library.List(),protectedKeys)
            .Where(entry=>!StringComparer.Ordinal.Equals(entry.Key,activeKey)&&!HasCacheOrUncertain(entry.Key)).ToArray();

    internal LyricLibraryCleanupResult Apply(IReadOnlyList<LyricLibraryEntry> snapshot,IReadOnlySet<string> protectedKeys,
        Func<string?> activeKey,CancellationToken cancellationToken=default,Action<Exception>? reportFailure=null)
    {
        var removed=0;
        var skipped=0;
        var failed=0;
        for(var index=0;index<snapshot.Count;index++)
        {
            if(cancellationToken.IsCancellationRequested)
                return new(removed,skipped+snapshot.Count-index,failed,WasCancelled:true);

            var expected=snapshot[index];
            try
            {
                if(library.TryArchiveStalePlaceholder(expected,protectedKeys,()=>
                    !cancellationToken.IsCancellationRequested&&!StringComparer.Ordinal.Equals(expected.Key,activeKey())&&
                    !HasCache(expected.Key)))removed++;
                else skipped++;
            }
            catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                failed++;
                reportFailure?.Invoke(ex);
            }
        }
        return new(removed,skipped,failed,cancellationToken.IsCancellationRequested);
    }

    private bool HasCacheOrUncertain(string key)
    {
        try{return HasCache(key);}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){return true;}
    }

    private bool HasCache(string key)=>
        Exists(LyricLibraryStore.CacheFile(dataPath,key))||
        Exists(LyricLibraryStore.CacheFile(dataPath,key,extension:".ttml"))||
        Exists(LyricLibraryStore.CacheFile(dataPath,key,imported:true))||
        Exists(LyricLibraryStore.CacheFile(dataPath,key,imported:true,extension:".ttml"));

    private static bool Exists(string path)
    {
        // File.Exists also returns false on access failures. An unreadable cache
        // must protect its entry just like a readable cache.
        try{_ = File.GetAttributes(path);return true;}
        catch(FileNotFoundException){return false;}
        catch(DirectoryNotFoundException){return false;}
    }
}
