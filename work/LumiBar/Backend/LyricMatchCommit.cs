namespace LumiBar;

internal static class LyricMatchCommit
{
    // A metadata-only writer can race first-match persistence. Always keep a newer edit,
    // import, deletion, or completed match. Retry at most once against the newer empty row.
    internal static LyricLibraryEntry? Save(LyricLibraryStore library,LyricLibraryEntry expected,
        LyricLine[] lines,string source,bool matched,CancellationToken token)
    {
        var matchEpoch=expected.MatchEpoch;
        for(var attempt=0;attempt<2;attempt++)
        {
            token.ThrowIfCancellationRequested();
            if(expected.Deleted||expected.ExplicitlyManaged||expected.HasLyrics||expected.MatchEpoch!=matchEpoch)return expected;
            try
            {
                return library.Replace(expected,expected with{Lines=lines,Source=source,
                    AutomaticMatchRevision=matched?LyricMatchScore.AutomaticMatchRevision:expected.AutomaticMatchRevision});
            }
            catch(LyricLibraryConflictException)
            {
                if(library.Find(expected.Key) is not {} latest)return null;
                expected=latest;
            }
        }
        return expected;
    }
}
