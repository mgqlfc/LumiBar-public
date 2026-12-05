using System.Reflection;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace LumiBar;
public partial class App
{
    private async Task InspectQa078Accessibility()
    {
        if(!FrontendBackend||string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("LUMIBAR_DATA_DIR")))
            throw new InvalidOperationException("Use an isolated accessibility preview.");
        var results=new List<object>();var passed=true;var initial=Prefs.Theme;
        void Check(bool pass,string name,object? detail=null){passed&=pass;results.Add(new{name,pass,detail});}
        try
        {
            using(AccessibilityMode.Inspect(true))
            {
                foreach(var theme in new[]{"Light","Dark"})
                {
                    Prefs.Theme=theme;ApplyTheme(true);OpenSettings();await Task.Delay(180);
                    var allOpaque=true;
                    foreach(var window in AllSurfaceWindows())
                    {
                        window.RefreshGlass();
                        var wash=window.DesktopGlass?.Wash ??
                            (Border)typeof(GlassBackdrop).GetField("_densityWash",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(window.SystemBackdrop)!;
                        allOpaque&=wash.Opacity==1&&wash.Background is SolidColorBrush {Color.A:255};
                    }
                    Check(allOpaque,$"{theme} accessibility branches use an opaque fallback on every surface");
                    Check(AllSurfaceWindows().All(window=>window.LightHost.Visibility==Visibility.Collapsed),$"{theme} accessibility branches hide decorative light layers");
                    SettingsWindow.InspectSettingsPage("音乐与歌词");await Task.Delay(100);
                    Check(AccessibilityMode.HighContrast,"Settings changes retain the isolated accessibility branch");
                }
            }
            Prefs.Theme=initial;ApplyTheme(true);await Task.Delay(120);
            Check(AllSurfaceWindows().All(window=>window.LightHost.Visibility==Visibility.Visible),"Leaving accessibility inspection restores the normal light layers");
            SettingsWindow.RefreshGlass();
            var normal=SettingsWindow.DesktopGlass!.Wash;
            var expected=Microsoft.UI.Composition.SystemBackdrops.DesktopAcrylicController.IsSupported()
                ? GlassDensity.WashOpacity(Prefs.GlassOpacity,SettingsWindow.Root.ActualTheme!=ElementTheme.Dark)*.72 : 1;
            Check(Math.Abs(normal.Opacity-expected)<.001,
                "Leaving accessibility inspection restores the saved glass density",new{normal.Opacity});
        }
        catch(Exception ex){Check(false,"Accessibility inspection completes",ex.ToString());}
        finally
        {
            Prefs.Theme=initial;
            File.WriteAllText(Path.Combine(Preferences.DataPath,"qa078-accessibility-result.json"),JsonSerializer.Serialize(new{pass=passed,scope="isolated-code-branches-only-no-system-theme-change",results},new JsonSerializerOptions{WriteIndented=true}));
            Exiting=true;SettingsWindow.HideImmediately();Exit();Environment.Exit(passed?0:1);
        }
    }
}
