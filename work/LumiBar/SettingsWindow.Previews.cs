using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace LumiBar;

internal sealed partial class SettingsWindow
{
    private Action? _syncSamplePreview;
    private readonly SolidColorBrush _previewGlass=new();

    internal void RefreshPreviewGlass()
    {
        var light=Root.ActualTheme!=ElementTheme.Dark;
        var wash=GlassDensity.WashOpacity(App.Instance.Prefs.GlassOpacity,light);
        var baseline=light?.49:.46;
        var alpha=(byte)Math.Round(255*(baseline+wash*(1-baseline)));
        _previewGlass.Color=light?ColorHelper.FromArgb(alpha,255,255,255):ColorHelper.FromArgb(alpha,30,43,68);
    }

    private void AddIndependentPreview(bool weather)
    {
        var container=Ui.Stack(8);
        var viewport=new Grid{MinHeight=64,Padding=new Thickness(10,4,10,4),CornerRadius=new CornerRadius(14),
            Background=Ui.Brush(ColorHelper.FromArgb(22,132,141,173))};
        var options=Ui.Row(5);
        var buttons=new List<Button>();
        var selected=0;
        var prefs=App.Instance.Prefs;
        var last=Snapshot();
        (bool,string,ElementTheme) Snapshot()=>(prefs.Fahrenheit,AccentTheme.Current.Id,Root.ActualTheme);
        void Display(int mode)
        {
            selected=mode;
            last=Snapshot();
            viewport.Children.Clear();
            foreach(var button in buttons)Ui.SelectionState(button,Equals(button.Tag,mode));
            var sample=Ui.Row(7);
            sample.HorizontalAlignment=HorizontalAlignment.Left;
            sample.VerticalAlignment=VerticalAlignment.Center;
            var inside=new Border{Child=sample,Padding=new Thickness(9,3,9,3),CornerRadius=new CornerRadius(17),Background=_previewGlass,
                HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center};
            if(weather)
            {
                sample.Children.Add(new WeatherGlyph(73,true,24));
                sample.Children.Add(Ui.Text(App.Instance.Temperature(-20),15));
                if(mode==0){sample.Children.Add(new WeatherGlyph(61,true,13));sample.Children.Add(Ui.Text("100%",11,.86));}
            }
            else
            {
                var cover=new Border{Width=26,Height=26,CornerRadius=new CornerRadius(5),Background=Ui.AccentBrush(),
                    Child=Ui.Icon("\uE8D6",13)};
                sample.Children.Add(cover);
                if(mode!=1)
                {
                    var lyrics=mode==2;
                    var labels=Ui.Stack(0);
                    var first=Ui.Text(lyrics?"The city lights are calling":"City Lights",13);
                    first.FontWeight=Microsoft.UI.Text.FontWeights.SemiBold;
                    var second=Ui.Text(lyrics?"听见城市灯火的呼唤":"LumiBar",10,.85);
                    if(lyrics)
                    {
                        var dark=Root.ActualTheme==ElementTheme.Dark;
                        var palette=AccentTheme.Current;
                        first.Foreground=Ui.Brush(AccentTheme.Color(dark?palette.DarkInk:palette.LightInk));
                        second.Opacity=.8;
                    }
                    labels.Children.Add(first);labels.Children.Add(second);
                    sample.Children.Add(labels);
                }
            }
            viewport.Children.Add(inside);
        }
        var labels=weather?new[]{"标准","Lite"}:new[]{"标准","Lite","歌词"};
        foreach(var label in labels)
        {
            var index=buttons.Count;
            var button=new Button{Content=label,Tag=index,Padding=new Thickness(8,3,8,3),FontSize=12,MinHeight=26,BorderThickness=new Thickness(0)};
            Ui.PressFeedback(button);
            button.Click+=(_,_)=>Display(index);
            options.Children.Add(button);buttons.Add(button);
        }
        var preview=Ui.Text("样式预览",12,.8);preview.Margin=new Thickness(0,0,5,0);options.Children.Insert(0,preview);
        container.Children.Add(options);container.Children.Add(viewport);_page.Children.Add(container);
        _syncSamplePreview=()=>{if(last!=Snapshot())Display(selected);};
        RefreshPreviewGlass();
        Display(0);
    }
}
