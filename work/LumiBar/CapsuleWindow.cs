using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
namespace LumiBar;
// Shared by the actual preview capsule and Appearance > effect preview.
internal sealed class MusicCapsuleContent:Grid
{
    // Move both text rows left through layout so marquee measurement follows
    // the available width while the cover and control rail stay anchored.
    private const double NameColumnSpacing=4;
    private readonly Border _controlRail=new(){Width=84,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,4,0),CornerRadius=new CornerRadius(13),Opacity=0,IsHitTestVisible=false};
    private readonly Button _previous,_play,_next;
    private readonly Border _coverFrame;
    private bool _hoverControls;
    private readonly AlbumAtmosphere _album=new(true);private readonly SpectrumBackdrop _spectrum=new();private readonly Image _cover;private readonly TextBlock _title,_artist;private readonly MarqueeTitle _marquee,_artistMarquee;private readonly Grid _names=new();private readonly StackPanel _metadata=Ui.Stack(0);private readonly Button _open;private readonly Grid _row=new(){ColumnSpacing=NameColumnSpacing};private bool _lite;private string? _key;private byte[]? _coverBytes;private int _artworkRevision;private readonly bool _large;
    private readonly CapsuleLyricContent? _lyrics;
    private List<LyricLine>? _lyricSource;
    private (string Key,string Title,string Artist,string? Album)? _lyricTrack;
    private CapsuleLyricTimeline? _timeline;
    private bool _active=true,_showLyrics,_detailVisible,_titleCountdown;
    private long _modeRevision;
    internal MusicCapsuleContent(bool large=false)
    {
        _large=large;var size=large?40:28;_cover=new(){Width=size,Height=size,Stretch=Stretch.UniformToFill};
        _title=Ui.Text("",large?15:13);_artist=Ui.Text("",large?11:10,.85);
        _title.Tag="capsule-title";_artist.Tag="capsule-artist";
        _title.FontWeight=Microsoft.UI.Text.FontWeights.SemiBold;
        foreach(var t in new[]{_title,_artist})t.TextWrapping=TextWrapping.NoWrap;
        TextBlock? titleSweep=null;
        if(!large)
        {
            _lyrics=new(_title.FontSize,_artist.FontSize){Visibility=Visibility.Collapsed,IsHitTestVisible=false};
            titleSweep=Ui.Text("",_title.FontSize);
            titleSweep.Foreground=_lyrics.SungInk;
        }
        _marquee=new(_title,titleSweep);_artistMarquee=new(_artist);
        _metadata.Children.Add(_marquee);_metadata.Children.Add(_artistMarquee);
        _names.Children.Add(_metadata);
        if(_lyrics!=null)
        {
            _lyrics.SetActive(false);
            _names.Children.Add(_lyrics);
        }
        Children.Add(_album);
        _spectrum.Margin=new Thickness(size+20,large?8:4,6,2);
        _spectrum.Opacity=ActualTheme==ElementTheme.Dark?.28:.32;
        Children.Add(_spectrum);
        _row.ColumnDefinitions.Add(new(){Width=new GridLength(size)});_row.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});var art=_coverFrame=new Border{Child=_cover,CornerRadius=new CornerRadius(large?9:7),Width=size,Height=size};Ui.ClipRounded(art,large?9:7);art.RenderTransform=new TranslateTransform{X=2};_row.Children.Add(art);Grid.SetColumn(_names,1);_row.Children.Add(_names);
        _open=new(){Content=_row,Padding=new Thickness(large?5:9,0,8,0),Background=Ui.Brush(Colors.Transparent),BorderThickness=new Thickness(0),HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Center,CornerRadius=new CornerRadius(17)};PopupToggle.Bind(_open,()=>App.Instance.MusicWindow,()=>App.Instance.OpenMusic());Children.Add(_open);
        var buttons=Ui.Row(2);buttons.HorizontalAlignment=HorizontalAlignment.Right;
        _previous=Ui.IconButton("\uE892","上一首",async(_,_)=>await App.Instance.PreviousTrack());
        _play=Ui.IconButton("\uE768","播放 / 暂停",async(_,_)=>await App.Instance.TogglePlayback());
        _next=Ui.IconButton("\uE893","下一首",async(_,_)=>await App.Instance.NextTrack());
        foreach(var b in new[]{_previous,_play,_next}){b.Width=25;b.Height=26;b.MinWidth=b.MinHeight=0;b.CornerRadius=new CornerRadius(13);if(b.Content is FontIcon glyph)glyph.FontSize=12;ToolTipService.SetToolTip(b,null);buttons.Children.Add(b);}
        _controlRail.Child=buttons;Children.Add(_controlRail);
        PointerEntered+=(_,_)=>SetControls(true);PointerExited+=(_,_)=>SetControls(false);
        ActualThemeChanged+=(_,_)=>
        {
            StyleControls();
            _spectrum.Opacity=ActualTheme==ElementTheme.Dark?.28:.32;
            UpdateLyrics();
        };
        Loaded+=(_,_)=>{StyleControls();_controlRail.Opacity=1;Ui.Fade(_controlRail,_hoverControls?1:0,false);UpdateLyrics();};
        SizeChanged+=(_,_)=>UpdateRowWidth();Ui.ClipRounded(this,17);Refresh();
    }
    private void StyleControls(){_controlRail.Background=Ui.Brush(Colors.Transparent);foreach(var button in new[]{_previous,_play,_next})Ui.CoverButtonHover(button);_play.Background=Ui.CoverBrush(14,ActualTheme);}
    private void SetControls(bool hover)
    {
        var show=hover&&!_lite&&App.Instance.Track!=null;if(show==_hoverControls)return;_hoverControls=show;
        _controlRail.IsHitTestVisible=show;Ui.Fade(_controlRail,show?1:0,App.Instance.Prefs.Animations,.18);
        var reserved=show?84:0;
        var animate=App.Instance.Prefs.Animations;
        _marquee.SetReserved(reserved,animate);_artistMarquee.SetReserved(reserved,animate);
        _lyrics?.SetReserved(reserved,animate);
    }
    private void UpdateRowWidth(){if(ActualWidth>0)_row.Width=Math.Max(0,ActualWidth-_open.Padding.Left-_open.Padding.Right);}
    internal void SetLite(bool lite)
    {
        if(lite==_lite)return;
        if(lite)SetControls(false);
        _lite=lite;
        if(_coverFrame.RenderTransform is TranslateTransform shift)shift.X=lite?0:2;
        _row.ColumnSpacing=lite?0:NameColumnSpacing;
        _row.ColumnDefinitions[1].Width=lite?new GridLength(0):new GridLength(1,GridUnitType.Star);
        _names.Visibility=lite?Visibility.Collapsed:Visibility.Visible;
        _open.Padding=new Thickness(lite?10:_large?5:9,0,lite?10:8,0);
        UpdateRowWidth();
        if(lite)
        {
            ClearTitleCountdown();
            ShowLyrics(false,animate:false);
            _marquee.SetActive(false);_artistMarquee.SetActive(false);
        }
        else
        {
            _marquee.SetActive(_active);_artistMarquee.SetActive(_active);
            UpdateLyrics();
        }
    }
    internal async void Refresh(){var a=App.Instance;var t=a.Track;StyleControls();_previous.IsEnabled=t?.Controls?.Previous==true;_play.IsEnabled=t?.Controls?.Toggle==true;_next.IsEnabled=t?.Controls?.Next==true;if(_play.Content is FontIcon playIcon)playIcon.Glyph=t?.Playing==true?"\uE769":"\uE768";if(t==null)SetControls(false);_title.Text=t?.Title??"暂无音乐";_artist.Text=t?.Artist??"打开播放器开始播放";_marquee.SetEnabled(!_lite);_artistMarquee.SetEnabled(!_lite);_lyrics?.RefreshLayout();Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(_open,t==null?"暂无音乐":$"{t.Title} · {t.Artist}");_album.Refresh();_spectrum.Visibility=a.Prefs.Spectrum&&!_lite?Visibility.Visible:Visibility.Collapsed;UpdateLyrics();if(_key==t?.Key&&ReferenceEquals(_coverBytes,t?.Cover))return;_key=t?.Key;_coverBytes=t?.Cover;var revision=++_artworkRevision;_cover.Source=null;if(t?.Cover is {} bytes)
        {
            var bitmap=await AlbumArtwork.Load(bytes,_large?80:56);
            if(revision==_artworkRevision&&_key==t.Key)_cover.Source=bitmap;
        }}
    internal void SetActive(bool active)
    {
        _album.SetActive(active);
        if(_active==active)return;
        _active=active;
        _marquee.SetActive(active&&!_lite&&!_showLyrics);_artistMarquee.SetActive(active&&!_lite&&!_showLyrics);
        _lyrics?.SetActive(active&&!_lite&&_showLyrics);
        if(active)UpdateLyrics();
        else
        {
            ClearTitleCountdown();
            ShowLyrics(false,animate:false);
        }
    }
    internal void SetDetailVisible(bool visible)
    {
        if(visible==_detailVisible)return;
        _detailVisible=visible;
        UpdateLyrics();
    }

    internal void UpdateLyrics()
    {
        if(_lyrics==null||!IsLoaded)return;
        var app=App.Instance;
        var animate=_active&&!_lite&&app.Prefs.Animations&&Ui.SystemAnimationsEnabled;
        if(!_active||_lite||_detailVisible||!app.Prefs.CompactLyrics||app.Track is not {Playing:true} track||app.Lines.Count==0)
        {
            ClearTitleCountdown();
            ShowLyrics(false,animate);
            return;
        }

        var identity=(track.Key,track.Title,track.Artist,track.Album);
        if(!ReferenceEquals(_lyricSource,app.Lines)||_lyricTrack!=identity)
        {
            if(_lyricTrack!=identity)ClearTitleCountdown();
            _lyricSource=app.Lines;
            _lyricTrack=identity;
            _timeline=new(app.Lines,track.Title,track.Artist,track.Album);
        }
        if(_timeline?.Read(track.LivePosition,app.CurrentLyricsOffset,track.Duration) is not {} frame)
        {
            ClearTitleCountdown();
            ShowLyrics(false,animate);
            return;
        }
        if(frame.IsIntro)
        {
            ShowLyrics(false,animate);
            if(frame.Countdown is {} progress)
            {
                _lyrics.UpdatePalette(track);
                if(!_titleCountdown)
                {
                    _titleCountdown=true;
                    _title.Foreground=_lyrics.PendingInk;
                }
                _marquee.SetKaraoke(0,_title.Text.Length,progress);
            }
            else ClearTitleCountdown();
            return;
        }

        // Keep the completed sweep visible on the outgoing title for the
        // same crossfade that introduces the first sung line.
        if(_titleCountdown&&!_showLyrics)_marquee.SetKaraoke(0,_title.Text.Length,1);
        _lyrics.Render(frame,track,animate&&_showLyrics);
        ShowLyrics(true,animate);
    }

    private void ClearTitleCountdown()
    {
        if(!_titleCountdown)return;
        _titleCountdown=false;
        _marquee.ClearKaraoke();
        _title.ClearValue(TextBlock.ForegroundProperty);
    }
    private void ShowLyrics(bool show,bool animate)
    {
        if(_lyrics==null||show==_showLyrics)return;
        _showLyrics=show;
        var revision=++_modeRevision;
        FrameworkElement incoming=show?_lyrics:_metadata;
        FrameworkElement outgoing=show?_metadata:_lyrics;
        animate&=IsLoaded&&_active&&!_lite;
        if(incoming.Visibility==Visibility.Collapsed)
        {
            if(animate)Ui.Fade(incoming,0,false);
            incoming.Visibility=Visibility.Visible;
        }
        if(show)_lyrics.SetActive(true);
        else
        {
            _marquee.SetActive(_active&&!_lite);_artistMarquee.SetActive(_active&&!_lite);
        }
        if(animate)
        {
            Ui.Fade(outgoing,0,true,.14);
            Ui.Fade(incoming,1,true,.19);
            _=FinishModeAfterFade(revision,outgoing);
        }
        else
        {
            Ui.Fade(incoming,1,false);
            FinishMode(revision,outgoing);
        }
    }
    private async Task FinishModeAfterFade(long revision,FrameworkElement outgoing)
    {
        await Task.Delay(200);
        FinishMode(revision,outgoing);
    }
    private void FinishMode(long revision,FrameworkElement outgoing)
    {
        if(revision!=_modeRevision)return;
        outgoing.Visibility=Visibility.Collapsed;Ui.Fade(outgoing,0,false);
        if(_showLyrics)
        {
            _marquee.SetActive(false);
            _artistMarquee.SetActive(false);
            ClearTitleCountdown();
        }
        else _lyrics?.SetActive(false);
    }
    internal void UpdateSpectrum(){if(App.Instance.Prefs.Spectrum&&!_lite)_spectrum.Update(App.Instance.Spectrum.Levels(),App.Instance.Track?.Playing==true,App.Instance.Prefs.Sensitivity,ActualTheme==ElementTheme.Dark?ColorHelper.FromArgb(255,240,221,236):App.Instance.Track?.Accent??Ui.Teal);}
}
internal sealed class CapsuleWindow:SurfaceWindow
{
    private readonly WeatherAtmosphere? _weatherLight;private readonly bool _music;private readonly MusicCapsuleContent? _musicContent;private readonly WeatherGlyph _glyph=new(size:26);private readonly TextBlock _temperature=Ui.Text("",15),_rainValue=Ui.Text("",11,.85);private readonly StackPanel _weatherRow=Ui.Row(4),_rainGroup=Ui.Row(2);private readonly Viewbox _weatherArt=new(){Width=24,Height=24};private readonly Border _surface=new(){CornerRadius=new CornerRadius(CapsuleGeometry.Radius),IsHitTestVisible=false};private bool _present,_lite,_pointer;internal bool Fading;internal bool IsLite=>_lite;internal bool WantsHover=>_pointer&&!(_music?App.Instance.MusicWindow.IsOpen:App.Instance.WeatherWindow.IsOpen)&&(!_music||_lite&&App.Instance.Track!=null);private HoverPreviewWindow Preview=>_music?App.Instance.MusicHover:App.Instance.WeatherHover;
    internal CapsuleWindow(bool music):base(music?"LumiBar · 音乐胶囊":"LumiBar · 天气胶囊",true){_music=music;_surface.Margin=new Thickness(CapsuleGeometry.Gutter,0,CapsuleGeometry.Gutter,0);_surface.Height=CapsuleGeometry.Height;_surface.VerticalAlignment=VerticalAlignment.Center;_surface.UseLayoutRounding=false;Root.Children.Insert(0,_surface);Root.Children.Add(new CapsuleEdge());Root.ActualThemeChanged+=(_,_)=>Surface();Surface();Body.PointerEntered+=(_,_)=>{_pointer=true;if(_music)App.Instance.WeatherHover.Cancel();if(WantsHover)Preview.Request(this);};Body.PointerExited+=(_,_)=>{_pointer=false;Preview.LeaveOwner();};Body.AddHandler(UIElement.PointerPressedEvent,new Microsoft.UI.Xaml.Input.PointerEventHandler((_,_)=>{if(_music?App.Instance.MusicWindow.IsOpen:App.Instance.WeatherWindow.IsOpen)Preview.Cancel();}),true);if(music){_musicContent=new();SurfaceVisibilityChanged+=open=>_musicContent.SetActive(open);Body.Children.Add(_musicContent);}else{_weatherLight=new WeatherAtmosphere(LightHost,true);SurfaceVisibilityChanged+=open=>_weatherLight.SetActive(open);var row=_weatherRow;row.HorizontalAlignment=HorizontalAlignment.Center;row.VerticalAlignment=VerticalAlignment.Center;row.Height=28;_temperature.TextWrapping=_rainValue.TextWrapping=TextWrapping.NoWrap;_temperature.Height=20;_temperature.LineHeight=20;_temperature.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;_rainValue.Height=16;_rainValue.LineHeight=16;_rainValue.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;_weatherArt.Child=_glyph;row.Children.Add(_weatherArt);row.Children.Add(_temperature);_rainGroup.Margin=new Thickness(4,0,0,0);_rainGroup.Children.Add(new WeatherGlyph(61,true,14));_rainGroup.Children.Add(_rainValue);row.Children.Add(_rainGroup);_temperature.FontWeight=Microsoft.UI.Text.FontWeights.SemiBold;var button=new Button{Content=row,Padding=new Thickness(3,0,3,0),BorderThickness=new Thickness(0),Background=Ui.Brush(Colors.Transparent),CornerRadius=new CornerRadius(CapsuleGeometry.Radius),HorizontalContentAlignment=HorizontalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center,Height=34,MinHeight=0,HorizontalAlignment=HorizontalAlignment.Stretch};PopupToggle.Bind(button,()=>App.Instance.WeatherWindow,()=>App.Instance.OpenWeather());Body.Children.Add(button);}Refresh();}
    private void Surface()=>_surface.Background=Ui.Brush(Root.ActualTheme==ElementTheme.Light?ColorHelper.FromArgb(55,240,246,255):ColorHelper.FromArgb(30,188,199,224));
    internal void Refresh()
    {
        if(_music){if(!Fading)_musicContent!.Refresh();return;}
        var app=App.Instance;
        var forecast=app.Forecast;
        _weatherLight?.Update(forecast?.Code??0,forecast?.IsDay,app.Prefs.Animations);
        _weatherArt.Visibility=forecast==null?Visibility.Collapsed:Visibility.Visible;
        _rainGroup.Visibility=forecast==null||_lite?Visibility.Collapsed:Visibility.Visible;
        _glyph.Update(forecast?.Code??0,forecast?.IsDay);
        _temperature.Text=forecast==null?"—":app.Temperature(forecast.Temperature);
        _rainValue.Text=forecast?.Rain is {} probability?$"{probability:0}%":"—";
    }
    internal void SetLite(bool lite){var changed=_lite!=lite;_lite=lite;if(!_music){_rainGroup.Visibility=lite||App.Instance.Forecast==null?Visibility.Collapsed:Visibility.Visible;_weatherArt.Width=_weatherArt.Height=lite?22:24;_weatherRow.Spacing=lite?3:4;}_musicContent?.SetLite(lite);if(changed&&App.Instance.MusicHover!=null)Preview.OwnerModeChanged(this);}
    private (double Width,double Height,double Scale)? _extent;
    internal void SetExtent(double width,double? knownScale=null)
    {
        var scale=knownScale??Native.ReadTaskbar()?.Scale??1;
        SetPixelExtent((int)Math.Round((width+CapsuleGeometry.Gutter*2)*scale),
            (int)Math.Round(CapsuleGeometry.OuterHeight*scale),scale);
    }

    internal void SetPixelExtent(int width,int height,double scale)
    {
        var w=width/scale;
        var h=height/scale;
        if(_extent==(w,h,scale))return;
        var dpiChanged=_extent?.Scale!=scale;
        _extent=(w,h,scale);
        Root.UseLayoutRounding=false;
        Root.Width=w;
        Root.Height=h;
        if(dpiChanged)
        {
            (SystemBackdrop as GlassBackdrop)?.RefreshScale();
            Native.RefreshChrome(this);
            Native.RoundCapsule(this,width,height);
        }
    }
    internal double PreferredWeatherWidth(bool? liteMode=null)
    {
        if(_music)return App.Instance.Prefs.MusicWidth;
        var lite=liteMode??_lite;
        _temperature.Measure(new Windows.Foundation.Size(double.PositiveInfinity,28));
        _rainValue.Measure(new Windows.Foundation.Size(double.PositiveInfinity,28));
        var width=(lite?22+3:24+4)+_temperature.DesiredSize.Width+12;
        if(!lite)width+=4+4+14+2+_rainValue.DesiredSize.Width;
        return Math.Max(lite?64:104,Math.Ceiling(width));
    }    internal void ApplyGlow(){if(_music)_musicContent?.Refresh();else Refresh();}
    internal void UpdateSpectrum(){if(IsOpen)_musicContent?.UpdateSpectrum();}
    internal void UpdateLyrics(){if(IsOpen&&!Fading)_musicContent?.UpdateLyrics();}
    internal void SetMusicDetailVisible(bool visible)=>_musicContent?.SetDetailVisible(visible);
    private long _presentRevision;
    internal async void SetPresent(bool visible)
    {
        try{if(visible)_musicContent?.SetActive(true);}
        catch(Exception ex){App.Log("capsule-motion",ex);}
        if(_present==visible)return;
        var wasFading=Fading;
        _present=visible;
        var revision=++_presentRevision;
        Fading=!visible;
        if(visible&&wasFading)_musicContent?.Refresh();
        try
        {
            Ui.Fade(Root,visible?1:0,App.Instance.Prefs.Animations);
            if(!visible&&App.Instance.Prefs.Animations&&Ui.SystemAnimationsEnabled)await Task.Delay(320);
        }
        catch(Exception ex){App.Log("capsule-fade",ex);}
        finally
        {
            if(!visible&&revision==_presentRevision)
            {
                Fading=false;
                _musicContent?.SetActive(false);
                HideSurface();
            }
        }
    }
}
