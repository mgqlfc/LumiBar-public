using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace LumiBar;

internal sealed partial class LyricLibraryWindow
{
    private static DataTemplate? _songTemplate,_lineTemplate,_candidateTemplate,_wordTimeTemplate;
    private static ItemsPanelTemplate? _horizontalWordsPanel;

    private static T LoadLibraryTemplate<T>(string name,string markup) where T:class
    {
        var inspection=Environment.GetCommandLineArgs().Contains("--inspect-library-qa");
        if(inspection)App.Trace("library-template",$"loading {name}");
        var template=(T)XamlReader.Load(markup);
        if(inspection)App.Trace("library-template",$"loaded {name}");
        return template;
    }

    private static void StyleLibraryList(ListView list,bool songRows=false)
    {
        var colors=list.Resources;
        if(songRows)
        {
            // The native presenter reads its own resource for hover and selection.
            // The container radius also defines the keyboard focus outline.
            list.Resources["ListViewItemCornerRadius"]=new CornerRadius(9);
            colors=new ResourceDictionary();
            list.Resources.ThemeDictionaries["Default"]=colors;
            list.Resources.ThemeDictionaries["HighContrast"]=new ResourceDictionary();
        }
        if(songRows||!new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast)
        {
            colors["ListViewItemSelectionIndicatorBrush"]=Ui.AccentBrush();
            colors["ListViewItemBackgroundSelected"]=Ui.AccentBrush(27);
            colors["ListViewItemBackgroundSelectedPointerOver"]=Ui.AccentBrush(40);
            colors["ListViewItemBackgroundSelectedPressed"]=Ui.AccentBrush(49);
        }
        list.FontFamily=Typography.Default;
        var style=new Style(typeof(ListViewItem));
        if(songRows)
        {
            style.BasedOn=(Style)Application.Current.Resources["DefaultListViewItemStyle"];
            style.Setters.Add(new Setter(Control.CornerRadiusProperty,new CornerRadius(9)));
        }
        style.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty,HorizontalAlignment.Stretch));
        list.ItemContainerStyle=style;
        list.ContainerContentChanging+=AlignLibraryNumerals;
    }

    private static void AlignLibraryNumerals(ListViewBase _,ContainerContentChangingEventArgs args)
    {
        if(args.InRecycleQueue)return;
        if(args.ItemContainer?.ContentTemplateRoot is DependencyObject root)
            Visit(root);
        else if(args.Phase==0)
            args.RegisterUpdateCallback(AlignLibraryNumerals);

        static void Visit(DependencyObject node)
        {
            if(node is TextBlock block&&Equals(block.Tag,"library-tabular"))
            {
                Ui.Tabular(block);
                return;
            }
            for(var i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
                Visit(VisualTreeHelper.GetChild(node,i));
        }
    }

    private static DataTemplate SongTemplate()=>_songTemplate??=LoadLibraryTemplate<DataTemplate>(nameof(SongTemplate),"""
        <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
            <Grid Padding="2,6" ColumnSpacing="9" MinHeight="50" AutomationProperties.Name="{Binding AccessibleName}"
                ToolTipService.ToolTip="{Binding AccessibleName}">
                <Grid.ColumnDefinitions>
                    <ColumnDefinition Width="28"/>
                    <ColumnDefinition Width="*"/>
                    <ColumnDefinition Width="Auto"/>
                </Grid.ColumnDefinitions>
                <Grid Width="28" Height="28" VerticalAlignment="Center" AutomationProperties.Name="{Binding StateName}">
                    <Border CornerRadius="8" Background="{ThemeResource ControlFillColorSecondaryBrush}"/>
                    <Border CornerRadius="8" Background="{Binding StateFill}"/>
                    <FontIcon FontFamily="Segoe Fluent Icons" Glyph="{Binding Glyph}" FontSize="12"/>
                </Grid>
                <StackPanel Grid.Column="1" Spacing="3" VerticalAlignment="Center">
                    <TextBlock Text="{Binding Title}" FontSize="13" FontWeight="SemiBold" TextTrimming="CharacterEllipsis"/>
                    <Grid HorizontalAlignment="Left">
                        <Grid.ColumnDefinitions>
                            <ColumnDefinition Width="*"/>
                            <ColumnDefinition Width="Auto"/>
                        </Grid.ColumnDefinitions>
                        <TextBlock Text="{Binding Artist}" FontSize="12"
                            Foreground="{ThemeResource TextFillColorSecondaryBrush}" TextTrimming="CharacterEllipsis"/>
                        <TextBlock Grid.Column="1" Text="{Binding TimeLabel}" Visibility="{Binding TimeVisibility}"
                            FontSize="12" Tag="library-tabular" Foreground="{ThemeResource TextFillColorSecondaryBrush}"/>
                    </Grid>
                </StackPanel>
                <Grid Grid.Column="2" VerticalAlignment="Center" HorizontalAlignment="Right" MaxWidth="108">
                    <Border CornerRadius="10" Background="{ThemeResource ControlFillColorSecondaryBrush}"/>
                    <Border CornerRadius="10" Background="{Binding BadgeFill}" Padding="7,3">
                        <TextBlock Text="{Binding Source}" FontSize="11" TextTrimming="CharacterEllipsis"/>
                    </Border>
                </Grid>
            </Grid>
        </DataTemplate>
        """);

    private static DataTemplate LineTemplate()=>_lineTemplate??=LoadLibraryTemplate<DataTemplate>(nameof(LineTemplate),"""
        <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
            <Grid Padding="5,3" MinHeight="40" AutomationProperties.Name="{Binding AccessibleName}">
                <Grid.ColumnDefinitions>
                    <ColumnDefinition Width="2"/>
                    <ColumnDefinition Width="Auto"/>
                    <ColumnDefinition Width="*"/>
                </Grid.ColumnDefinitions>
                <Border Grid.ColumnSpan="3" CornerRadius="8" Background="{Binding ActiveBackground}" IsHitTestVisible="False"/>
                <Border Width="2" Margin="0,7,0,7" CornerRadius="1"
                    Visibility="{Binding ActiveVisibility}" Background="{ThemeResource AccentTextFillColorPrimaryBrush}" IsHitTestVisible="False"/>
                <TextBlock Grid.Column="1" Text="{Binding Timestamp}" Visibility="{Binding TimestampVisibility}"
                    Tag="library-tabular" FontSize="12" MinWidth="48" Margin="10,8,12,0"
                    Foreground="{ThemeResource TextFillColorSecondaryBrush}"/>
                <StackPanel Grid.Column="2" Spacing="3" Padding="0,6,10,6">
                    <Grid>
                        <TextBlock Text="{Binding Text}" FontSize="14" TextWrapping="Wrap"
                            Visibility="{Binding PlainTextVisibility}"/>
                        <ContentPresenter Content="{Binding KaraokeContent}" HorizontalContentAlignment="Stretch"/>
                    </Grid>
                    <TextBlock Text="{Binding Translation}" Visibility="{Binding TranslationVisibility}"
                        FontSize="12" TextWrapping="Wrap" Foreground="{ThemeResource TextFillColorSecondaryBrush}"/>
                </StackPanel>
            </Grid>
        </DataTemplate>
        """);

    private static DataTemplate CandidateTemplate()=>_candidateTemplate??=LoadLibraryTemplate<DataTemplate>(nameof(CandidateTemplate),"""
        <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
            <Grid Padding="6,5" MinHeight="50" ColumnSpacing="12" AutomationProperties.Name="{Binding AccessibleName}"
                ToolTipService.ToolTip="{Binding AccessibleName}">
                <Grid.ColumnDefinitions>
                    <ColumnDefinition Width="*"/>
                    <ColumnDefinition Width="76"/>
                </Grid.ColumnDefinitions>
                <StackPanel Spacing="4" VerticalAlignment="Center">
                    <TextBlock Text="{Binding Title}" FontSize="14" FontWeight="SemiBold" TextTrimming="CharacterEllipsis"/>
                    <TextBlock Text="{Binding Subtitle}" FontSize="11" TextTrimming="CharacterEllipsis"
                        Foreground="{ThemeResource TextFillColorSecondaryBrush}"/>
                </StackPanel>
                <Border Grid.Column="1" CornerRadius="10" Padding="5,4" VerticalAlignment="Center"
                    Background="{ThemeResource ControlFillColorSecondaryBrush}">
                    <StackPanel HorizontalAlignment="Center">
                        <TextBlock Text="{Binding Score}" FontSize="16" FontWeight="SemiBold" HorizontalAlignment="Center"
                            Tag="library-tabular" Foreground="{ThemeResource AccentTextFillColorPrimaryBrush}"/>
                        <TextBlock Text="{Binding Grade}" FontSize="11" HorizontalAlignment="Center"
                            Foreground="{ThemeResource TextFillColorSecondaryBrush}"/>
                    </StackPanel>
                </Border>
            </Grid>
        </DataTemplate>
        """);

    private static ItemsPanelTemplate HorizontalWordTimePanel()=>_horizontalWordsPanel??=LoadLibraryTemplate<ItemsPanelTemplate>(nameof(HorizontalWordTimePanel),"""
        <ItemsPanelTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
            <ItemsStackPanel Orientation="Horizontal"/>
        </ItemsPanelTemplate>
        """);

    private static DataTemplate WordTimeTemplate()=>_wordTimeTemplate??=LoadLibraryTemplate<DataTemplate>(nameof(WordTimeTemplate),"""
        <DataTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
            <Border CornerRadius="10" Padding="8,5" Margin="2,0" VerticalAlignment="Center"
                Background="{ThemeResource ControlFillColorSecondaryBrush}"
                AutomationProperties.Name="{Binding AccessibleName}" ToolTipService.ToolTip="{Binding AccessibleName}">
                <StackPanel Orientation="Horizontal" Spacing="7" VerticalAlignment="Center">
                    <TextBlock Text="{Binding Word}" FontSize="12" MaxWidth="112" TextTrimming="CharacterEllipsis"/>
                    <TextBlock Text="{Binding Time}" FontSize="10" Tag="library-tabular"
                        VerticalAlignment="Center" Foreground="{ThemeResource TextFillColorSecondaryBrush}"/>
                </StackPanel>
            </Border>
        </DataTemplate>
        """);

    private static ScrollViewer? FindLibraryScroller(DependencyObject node)
    {
        if(node is ScrollViewer scroll)return scroll;
        for(var i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
        {
            var result=FindLibraryScroller(VisualTreeHelper.GetChild(node,i));
            if(result!=null)return result;
        }
        return null;
    }

    private static void AttachWordWheel(ListView list)
    {
        list.AddHandler(UIElement.PointerWheelChangedEvent,new PointerEventHandler((_,args)=>
        {
            var point=args.GetCurrentPoint(list);
            if(point.Properties.IsHorizontalMouseWheel||FindLibraryScroller(list) is not {ScrollableWidth:>0} scroll)
                return;
            var target=Math.Clamp(scroll.HorizontalOffset-point.Properties.MouseWheelDelta*.65,0,scroll.ScrollableWidth);
            if(target!=scroll.HorizontalOffset)
                args.Handled=scroll.ChangeView(target,null,null,true);
        }),true);
    }

    private static Border TrackTile(out Image image,Windows.UI.Color? accent=null)
    {
        var host=new Grid();
        var fill=accent is {} color
            ?new LinearGradientBrush
            {
                StartPoint=new(0,0),EndPoint=new(1,1),
                GradientStops=
                {
                    new GradientStop{Color=Microsoft.UI.ColorHelper.FromArgb(126,color.R,color.G,color.B)},
                    new GradientStop{Color=Microsoft.UI.ColorHelper.FromArgb(34,color.R,color.G,color.B),Offset=1}
                }
            }
            :Ui.AccentBrush(66);
        host.Children.Add(Ui.Icon("\uE8D6",22));
        image=new Image{Stretch=Stretch.UniformToFill};
        host.Children.Add(image);
        var tile=new Border{Width=64,Height=64,CornerRadius=new CornerRadius(12),
            VerticalAlignment=VerticalAlignment.Top,Background=fill,Child=host};
        Ui.ClipRounded(tile,12);
        return tile;
    }

    private async Task ReadArtwork(Border tile,Image image,byte[] artwork)
    {
        try
        {
            var source=await AlbumArtwork.Load(artwork,128);
            if(ReferenceEquals(_artworkSlot?.Content,tile))image.Source=source;
        }
        catch(Exception ex){App.Log("lyric library artwork",ex);}
    }

    private Button TimingButton(string glyph,string description,double delta,string key)
    {
        var button=new Button{Content=glyph,Width=32,Height=32,Padding=new Thickness(0),FontFamily=Typography.Default,
            CornerRadius=new CornerRadius(8)};
        ToolTipService.SetToolTip(button,description);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(button,description);
        if(!new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast)
        {
            button.Background=Ui.Brush(Microsoft.UI.Colors.Transparent);
            button.BorderThickness=new Thickness(0);
            Ui.SoftAccentHover(button);
        }
        Ui.PressFeedback(button);
        button.Click+=(_,_)=>Owner.SetLyricsOffset(Owner.CurrentLyricsOffset+delta,key);
        return button;
    }

    private sealed class LineRow(string timestamp,string text,string? translation=null,string? translationSource=null,
        LyricLine? timedLine=null):INotifyPropertyChanged
    {
        private bool? _wordTimingUsable;
        private double? _karaokePosition;

        public KaraokeLyricLine? KaraokeContent{get;private set;}
        public Visibility PlainTextVisibility=>KaraokeContent==null?Visibility.Visible:Visibility.Collapsed;
        public string Timestamp=>timestamp;
        public Visibility TimestampVisibility=>timestamp.Length==0?Visibility.Collapsed:Visibility.Visible;
        public string Text=>text;
        public string? Translation=>translation;
        public Visibility TranslationVisibility=>string.IsNullOrWhiteSpace(Translation)?Visibility.Collapsed:Visibility.Visible;
        public string AccessibleName=>string.Join(" ",new[]{Timestamp,Text,Translation,
            !string.IsNullOrWhiteSpace(Translation)&&!string.IsNullOrWhiteSpace(translationSource)?translationSource:null}
            .Where(part=>!string.IsNullOrWhiteSpace(part)));
        public Brush? ActiveBackground{get;private set;}
        public Visibility ActiveVisibility{get;private set;}=Visibility.Collapsed;
        public event PropertyChangedEventHandler? PropertyChanged;

        public void SetKaraoke(double? seconds,SolidColorBrush ink)
        {
            if(seconds is not {} position||!double.IsFinite(position))
            {
                if(KaraokeContent==null)return;
                KaraokeContent.SetPosition(null);
                KaraokeContent=null;
                _karaokePosition=null;
                NotifyKaraokeContent();
                return;
            }
            if(KaraokeContent==null)
            {
                _wordTimingUsable??=CanDisplayWordTiming();
                if(_wordTimingUsable!=true)return;
                KaraokeContent=new(timedLine!.Words!,14,ink){Tag="library-karaoke"};
                NotifyKaraokeContent();
            }
            if(_karaokePosition==position)return;
            _karaokePosition=position;
            KaraokeContent.SetPosition(position);
        }

        public void RefreshKaraokeAppearance()
        {
            if(KaraokeContent is not {} karaoke)return;
            karaoke.ApplyFonts();
            karaoke.SetPosition(_karaokePosition);
        }

        private bool CanDisplayWordTiming()
        {
            if(timedLine?.Words is not {Count:>0} words||!LyricMatchScore.HasWordTiming(timedLine)||
                !string.Equals(string.Concat(words.Select(word=>word.Text)),text,StringComparison.Ordinal))return false;
            double previous=double.NegativeInfinity;
            foreach(var word in words)
            {
                if(!double.IsFinite(word.Start)||!double.IsFinite(word.End)||word.End<=word.Start)continue;
                if(word.Start<previous)return false;
                previous=word.Start;
            }
            return true;
        }

        private void NotifyKaraokeContent()
        {
            PropertyChanged?.Invoke(this,new(nameof(KaraokeContent)));
            PropertyChanged?.Invoke(this,new(nameof(PlainTextVisibility)));
        }

        public void SetActive(Brush? brush)
        {
            ActiveBackground=brush;
            ActiveVisibility=brush!=null?Visibility.Visible:Visibility.Collapsed;
            PropertyChanged?.Invoke(this,new(nameof(ActiveBackground)));
            PropertyChanged?.Invoke(this,new(nameof(ActiveVisibility)));
        }
    }

    private sealed record WordTimeRow(string Word,string Time,double Seconds)
    {
        public string AccessibleName=>$"{Word} · {Time}";
    }

    private sealed record CandidateRow(string Score,string Grade,string Title,string Subtitle)
    {
        public string AccessibleName=>$"{Score} {Grade} {Title} {Subtitle}";
    }
}
