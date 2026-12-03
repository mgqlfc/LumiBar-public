using System.Text.Json;
using LumiBar;

internal static class FrontendPortTests
{
    internal static void Run(Action<bool,string> check)
    {
        static JsonDocument Json(string text)=>JsonDocument.Parse(text);
        static bool Reject(string code,Action action)
        {
            try{action();return false;}
            catch(FrontendApiException ex){return ex.Code==code;}
        }

        using(var patch=Json("""{"strictBrowserLyrics":true,"autoWordLyrics":true,"compactLyrics":true,"hideCompactWhenPaused":true,"windBeaufort":true}"""))
        {
            FrontendPortContract.ValidateSettings(patch.RootElement);
            check(patch.RootElement.EnumerateObject().Count()==5,"Frontend patch accepts all five Mac-port settings");
        }
        using(var wind=Json("""{"windMetersPerSecond":true}"""))
        {
            var preference=new Preferences{WindMetersPerSecond=true,WindBeaufort=true};
            FrontendPortContract.NormalizeWindPatch(wind.RootElement,preference);
            check(preference.WindMetersPerSecond&&!preference.WindBeaufort,"Legacy wind patches leave Beaufort mode");
        }
        using(var wind=Json("""{"windMetersPerSecond":true,"windBeaufort":true}"""))
        {
            var preference=new Preferences{WindMetersPerSecond=true,WindBeaufort=true};
            FrontendPortContract.NormalizeWindPatch(wind.RootElement,preference);
            check(!preference.WindMetersPerSecond&&preference.WindBeaufort,"Explicit Beaufort mode normalizes conflicting wind units");
        }
        using(var unsupported=Json("""{"autoStart":true}"""))
            check(Reject("invalid_params",()=>FrontendPortContract.ValidateSettings(unsupported.RootElement)),"Frontend patch still protects existing read-only settings");
        using(var malformed=Json("[]"))
            check(Reject("invalid_params",()=>FrontendPortContract.RequireOptionalParameterObject(malformed.RootElement,"字体查询参数")),
                "Optional IPC parameter guards reject array and scalar payloads");
        FrontendPortContract.RequireOptionalParameterObject(default,"字体查询参数");
        check(FrontendPortContract.PlayerFailure(new InvalidOperationException("播放器不支持上一首。")) is {Code:"player_failed",Message:"播放器不支持上一首。"}&&
            FrontendPortContract.PlayerFailure(new TimeoutException("播放器暂时没有响应。")) is {Code:"player_timeout",Message:"播放器暂时没有响应。"},
            "Player control failures keep separate structured codes and readable messages");

        var before=new Preferences{AutoLyrics=true};
        var after=new Preferences{AutoLyrics=true,CompactLyrics=true};
        check(!FrontendPortContract.LyricPolicyChanged(before,after),"Toggling capsule lyrics does not rematch the current recording");
        CheckCapsuleLyricPreference(check);
        after.AutoWordLyrics=!before.AutoWordLyrics;
        check(FrontendPortContract.LyricPolicyChanged(before,after),"Changing an online lyric policy rematches the current recording");

        using(var legacy=Json("""{"trackKey":"current","text":"[00:02.00]Hello"}"""))
        {
            check(!FrontendPortContract.Import(legacy.RootElement).Ttml,"Legacy lyric imports still default to LRC");
            FrontendPortContract.RequireMatchingTrack(legacy.RootElement,"current");
            check(Reject("stale_track",()=>FrontendPortContract.RequireMatchingTrack(legacy.RootElement,"new-track")),"A bound seek or import rejects a different track");
        }
        using(var legacySeek=Json("""{"seconds":42}"""))
        {
            FrontendPortContract.RequireMatchingTrack(legacySeek.RootElement,"current");
            check(legacySeek.RootElement.GetProperty("seconds").GetDouble()==42,"The original unbound seek request remains valid");
            check(Reject("confirmation_required",()=>FrontendPortContract.RequireVolumeUserAction(legacySeek.RootElement)),"Volume writes require explicit confirmation, separate from media transport");
        }
        using(var malformed=Json("""{"trackKey":"current","text":"sample","format":"srt"}"""))
            check(Reject("invalid_params",()=>FrontendPortContract.Import(malformed.RootElement)),"Frontend rejects unsupported lyric documents");
        using(var volume=Json("""{"deviceId":"fixture","level":0.3,"userConfirmed":true}"""))
        {
            FrontendPortContract.RequireVolumeUserAction(volume.RootElement);
            check(volume.RootElement.GetProperty("userConfirmed").GetBoolean(),"Explicit volume confirmation passes the wire precondition");
        }

        LyricLine line=new(double.PositiveInfinity,"Hello world",
            [new(1,2,"Hello"),new(double.NaN,double.NaN," "),new(2,3,"world")],3,"你好，世界","AMLL");
        using var snapshot=Json(JsonSerializer.Serialize(FrontendPortContract.Line(line),FrontendPipeServer.Json));
        var root=snapshot.RootElement;
        check(root.GetProperty("seconds").ValueKind==JsonValueKind.Null&&root.GetProperty("text").GetString()=="Hello world",
            "Old seconds/text fields survive richer lyric snapshots");
        check(root.GetProperty("vocalEnd").GetDouble()==3&&root.GetProperty("words")[1].GetProperty("start").ValueKind==JsonValueKind.Null,
            "IPC serializes timed words and whitespace without non-finite JSON numbers");
        check(root.GetProperty("translation").GetString()=="你好，世界"&&root.GetProperty("translationSource").GetString()=="AMLL",
            "IPC keeps the lyric translation and its provenance");
    }

    private static void CheckCapsuleLyricPreference(Action<bool,string> check)
    {
        const string variable="LUMIBAR_DATA_DIR";
        var previous=Environment.GetEnvironmentVariable(variable);
        var directory=Directory.CreateTempSubdirectory("lumibar-capsule-setting-");
        var file=Path.Combine(directory.FullName,"settings.json");
        try
        {
            Environment.SetEnvironmentVariable(variable,directory.FullName);
            check(!Preferences.Load().CompactLyrics,"Capsule lyrics remain off in a fresh profile");
            File.WriteAllText(file,"""{"CompactLyrics":true,"HideCompactWhenPaused":true,"CompactTranslationSize":16,"CompactTranslationAccent":true}""");
            var prefs=Preferences.Load();
            check(prefs.CompactLyrics&&prefs.HideCompactWhenPaused&&prefs.CompactTranslationSize==16&&prefs.CompactTranslationAccent,
                "The old two-line switch enables capsule lyrics without discarding legacy setting keys");
            prefs.CompactLyrics=false;
            prefs.Save();
            using var wire=JsonDocument.Parse(JsonSerializer.Serialize(Preferences.Load(),FrontendPipeServer.Json));
            check(!wire.RootElement.GetProperty("compactLyrics").GetBoolean()&&wire.RootElement.GetProperty("hideCompactWhenPaused").GetBoolean(),
                "Disabling capsule lyrics persists under the existing IPC key");
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable,previous);
            File.Delete(file);
            File.Delete(file+".bak");
            directory.Delete();
        }
    }
}
