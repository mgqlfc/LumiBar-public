using AntigravityFrontend.Sdk;
using System.Text.Json;

var path=Path.Combine(AppContext.BaseDirectory,"antigravity-plugin.config.json");
var backup=File.Exists(path)?File.ReadAllBytes(path):null;
var results=new List<(string Name,bool Pass)>();
void Check(string name,bool pass){results.Add((name,pass));Console.WriteLine($"{(pass?"PASS":"FAIL")} {name}");}
try
{
    if(File.Exists(path))File.Delete(path);
    var defaults=PluginConfig.Load();
    Check("Fresh v8 defaults are 533x420",defaults.ConfigVersion==8&&defaults.LyricsFlyoutWidth==533&&defaults.LyricsFlyoutHeight==420);
    File.WriteAllText(path,"""{"ConfigVersion":5,"LyricsFlyoutWidth":420,"LyricsFlyoutHeight":548,"PopupTrigger":"Hover","HoverDelayMs":400} """);
    var migrated=PluginConfig.Load();
    Check("Legacy 548px config migrates to v8 533x420",migrated.ConfigVersion==8&&migrated.LyricsFlyoutWidth==533&&migrated.LyricsFlyoutHeight==420);
    Check("Migration retains unrelated user preferences",migrated.PopupTrigger=="Hover"&&migrated.HoverDelayMs==400);
    using(var saved=JsonDocument.Parse(File.ReadAllText(path)))Check("Migration persists version and dimensions",saved.RootElement.GetProperty("ConfigVersion").GetInt32()==8&&saved.RootElement.GetProperty("LyricsFlyoutWidth").GetDouble()==533&&saved.RootElement.GetProperty("LyricsFlyoutHeight").GetDouble()==420);
    File.WriteAllText(path,"""{"ConfigVersion":8,"LyricsFlyoutWidth":444,"LyricsFlyoutHeight":410,"PopupTrigger":"Hover"} """);
    var before=File.ReadAllText(path);var current=PluginConfig.Load();
    Check("V8 custom dimensions are preserved",current.LyricsFlyoutWidth==444&&current.LyricsFlyoutHeight==410);
    Check("V8 load does not rewrite user config",File.ReadAllText(path)==before);
    File.WriteAllText(path,"{broken");var recovered=PluginConfig.Load();
    Check("Invalid config falls back to current compact defaults",recovered.ConfigVersion==8&&recovered.LyricsFlyoutWidth==533&&recovered.LyricsFlyoutHeight==420);
    Check("Default PluginConfig has no hardcoded developer path",string.IsNullOrEmpty(new PluginConfig().EndpointPath)&&!recovered.EndpointPath.Contains(@"Documents\Codex",StringComparison.OrdinalIgnoreCase));
    var prevOverride=Environment.GetEnvironmentVariable("LUMIBAR_PREVIEW_ENDPOINT");
    try
    {
        var customPreview=@"Z:\custom\preview-endpoint.json";
        Environment.SetEnvironmentVariable("LUMIBAR_PREVIEW_ENDPOINT",customPreview);
        Check("PreviewEndpointPath respects LUMIBAR_PREVIEW_ENDPOINT override",PluginConfig.PreviewEndpointPath==customPreview);
    }
    finally{Environment.SetEnvironmentVariable("LUMIBAR_PREVIEW_ENDPOINT",prevOverride);}
}
finally{if(backup==null){if(File.Exists(path))File.Delete(path);}else File.WriteAllBytes(path,backup);}
Console.WriteLine($"{results.Count(r=>r.Pass)}/{results.Count} passed");
Environment.ExitCode=results.All(r=>r.Pass)?0:1;
