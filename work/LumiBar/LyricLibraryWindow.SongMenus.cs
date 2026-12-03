using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;
using Windows.ApplicationModel.DataTransfer;

namespace LumiBar;

internal sealed partial class LyricLibraryWindow
{
    private MenuFlyout SongInfoMenu(Func<string?> targetKey,bool includeLibraryActions)
    {
        var menu=new MenuFlyout();
        menu.Opening+=(_,_)=>
        {
            menu.Items.Clear();
            if(targetKey() is not {} key||Service.Library.Find(key) is not {} entry)return;

            // A virtualized song row may represent a different recording by the time a command runs.
            bool HasSameTarget()=>targetKey()==key&&!_closed&&!OperationInProgress&&!_selecting&&!_locating;
            void AddCopy(string label,string value)
            {
                var command=new MenuFlyoutItem{Text=label,FontFamily=Typography.Default,IsEnabled=!string.IsNullOrWhiteSpace(value)};
                command.Click+=async(_,_)=>await RunAction(label,()=>
                {
                    if(HasSameTarget())
                    {
                        var data=new DataPackage();
                        data.SetText(value);
                        Clipboard.SetContent(data);
                        ShowTransientFeedback("已复制到剪贴板");
                    }
                    return Task.CompletedTask;
                });
                menu.Items.Add(command);
            }
            AddCopy("复制歌名",entry.Title);
            AddCopy("复制歌手名",entry.Artist);
            AddCopy("复制专辑名",entry.Album);
            AddCopy("全部复制",string.Join(Environment.NewLine,
                new[]{entry.Title,entry.Artist,entry.Album}.Where(value=>!string.IsNullOrWhiteSpace(value))));
            if(!includeLibraryActions)return;

            bool CanChange()=>HasSameTarget()&&!_multiple&&_editor==null;
            menu.Items.Add(new MenuFlyoutSeparator());
            if(entry.Deleted)
            {
                var restore=new MenuFlyoutItem{Text="恢复歌词记录…",FontFamily=Typography.Default,IsEnabled=CanChange()};
                restore.Click+=async(_,_)=>await RunAction(restore.Text,async()=>
                {
                    if(CanChange()&&Service.Library.Find(key) is {Deleted:true} current)
                        await RestoreDeleted(current,chooseSource:false,keepSelection:true);
                });
                menu.Items.Add(restore);
                return;
            }
            var instrumental=new MenuFlyoutItem{Text=entry.Instrumental?"取消纯音乐标记":"标记为纯音乐",
                FontFamily=Typography.Default,IsEnabled=CanChange()};
            instrumental.Click+=async(_,_)=>await RunAction(instrumental.Text,async()=>
            {
                if(CanChange()&&Service.Library.Find(key) is {Deleted:false} current&&current.Instrumental==entry.Instrumental)
                    await ToggleInstrumental(current,keepSelection:true);
            });
            menu.Items.Add(instrumental);

            var remove=DestructiveSongCommand("删除此曲信息");
            remove.IsEnabled=CanChange();
            remove.Click+=async(_,_)=>await RunAction(remove.Text,async()=>
            {
                if(CanChange()&&Service.Library.Find(key) is {Deleted:false} current)await Delete([current],keepSelection:true);
            });
            menu.Items.Add(remove);
        };
        return menu;
    }

    private static MenuFlyoutItem DestructiveSongCommand(string label)
    {
        if(new Windows.UI.ViewManagement.AccessibilitySettings().HighContrast)
            return new MenuFlyoutItem{Text=label,FontFamily=Typography.Default};
        var command=(MenuFlyoutItem)XamlReader.Load("""
            <MenuFlyoutItem xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                Foreground="{ThemeResource SystemFillColorCriticalBrush}">
                <MenuFlyoutItem.Resources>
                    <SolidColorBrush x:Key="MenuFlyoutItemForegroundPointerOver" Color="{ThemeResource SystemFillColorCritical}"/>
                    <SolidColorBrush x:Key="MenuFlyoutItemForegroundPressed" Color="{ThemeResource SystemFillColorCritical}"/>
                </MenuFlyoutItem.Resources>
            </MenuFlyoutItem>
            """);
        command.Text=label;
        command.FontFamily=Typography.Default;
        return command;
    }
}
