namespace LumiBar;

internal static class LyricLibraryDisplay
{
    private const double BorrowedDurationTolerance=.03;

    internal static LyricLibraryEntry[] WithoutStalePlaceholders(LyricLibraryEntry[] entries,IReadOnlySet<string> protectedKeys)
    {
        var stale=StalePlaceholders(entries,protectedKeys).ToHashSet(ReferenceEqualityComparer.Instance);
        return stale.Count==0?entries:entries.Where(entry=>!stale.Contains(entry)).ToArray();
    }

    internal static LyricLibraryEntry[] StalePlaceholders(LyricLibraryEntry[] entries,IReadOnlySet<string> protectedKeys)
    {
        var populated=entries.Where(IsEvidence).ToArray();
        var variants=populated.ToLookup(Identity);
        var players=populated.ToLookup(entry=>entry.Player,StringComparer.Ordinal);
        return entries.Where(entry=>CanCheck(entry,protectedKeys)&&
            HasDuplicateEvidence(entry,variants[Identity(entry)],players[entry.Player])).ToArray();
    }

    internal static bool IsStalePlaceholder(LyricLibraryEntry entry,IEnumerable<LyricLibraryEntry> entries,
        IReadOnlySet<string> protectedKeys)
    {
        if(!CanCheck(entry,protectedKeys))return false;
        var identity=Identity(entry);
        var playerRows=entries.Where(other=>other.Player==entry.Player&&IsEvidence(other));
        return HasDuplicateEvidence(entry,playerRows.Where(other=>Identity(other)==identity),playerRows);
    }

    private static bool CanCheck(LyricLibraryEntry entry,IReadOnlySet<string> protectedKeys)=>
        entry.VisibleInLibrary&&!entry.HasLyrics&&!entry.ExplicitlyManaged&&!entry.TimelineVerified&&
        !entry.AutomaticMatchingRestored&&entry.MatchEpoch==0&&entry.AutomaticMatchRevision==0&&
        string.IsNullOrEmpty(entry.Source)&&!protectedKeys.Contains(entry.Key)&&HasMediaKey(entry);

    private static bool IsEvidence(LyricLibraryEntry entry)=>
        entry.VisibleInLibrary&&entry.HasLyrics&&!entry.Instrumental&&HasMediaKey(entry);

    private static bool HasDuplicateEvidence(LyricLibraryEntry entry,IEnumerable<LyricLibraryEntry> variants,
        IEnumerable<LyricLibraryEntry> playerRows)
    {
        var identity=Identity(entry);
        var recordings=variants.Take(2).ToArray();
        if(recordings.Length!=1)return false;
        if(MediaTimelineIdentity.SameDuration(entry.Duration,recordings[0].Duration))return true;

        // Older versions could pair a newly reported title with another song's duration.
        // A precise matching duration on a different populated recording corroborates
        // that mismatch. Whole seconds need nearby observations because they collide more often.
        return playerRows.Any(other=>Identity(other)!=identity&&
            Math.Abs(other.Duration-entry.Duration)<=BorrowedDurationTolerance&&
            (Math.Abs(entry.Duration-Math.Round(entry.Duration))>BorrowedDurationTolerance||
             (other.Updated-entry.Updated).Duration()<=TimeSpan.FromMinutes(3)));
    }

    private static (string Player,string Title,string Artist,string Album) Identity(LyricLibraryEntry entry)=>
        (entry.Player,entry.Title,entry.Artist,entry.Album);

    private static bool HasMediaKey(LyricLibraryEntry entry)=>double.IsFinite(entry.Duration)&&entry.Duration>0&&
        !string.IsNullOrWhiteSpace(entry.Title)&&!string.IsNullOrWhiteSpace(entry.Artist)&&
        !string.IsNullOrWhiteSpace(entry.Player)&&!MediaRules.IsBrowser(entry.Player)&&
        StringComparer.Ordinal.Equals(entry.Key,MediaRules.TrackKey(entry.Player,entry.Title,entry.Artist,entry.Album,entry.Duration));
}
