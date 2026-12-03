namespace LumiBar;

internal enum BrowserMediaSite { Unknown, MusicServiceLabel, Music, Video, Checking }

internal static class BrowserMediaSites
{
    internal static BrowserMediaSite FromAddress(string? address)
    {
        var text=address?.Trim();
        if(string.IsNullOrEmpty(text)||text.Length>2048||text.Any(char.IsWhiteSpace))return BrowserMediaSite.Unknown;
        if(!Uri.TryCreate(text.Contains("://",StringComparison.Ordinal)?text:"https://"+text,UriKind.Absolute,out var uri)||
            uri.Scheme is not ("http" or "https")||uri.UserInfo.Length!=0)return BrowserMediaSite.Unknown;
        var host=uri.IdnHost.TrimEnd('.');
        bool Domain(string domain)=>host.Equals(domain,StringComparison.OrdinalIgnoreCase)||host.EndsWith("."+domain,StringComparison.OrdinalIgnoreCase);
        if(Domain("music.youtube.com")||Domain("music.163.com")||Domain("y.qq.com")||
            Domain("music.apple.com")||Domain("open.spotify.com")||Domain("music.amazon.com")||
            Domain("music.kugou.com")||Domain("music.migu.cn")||Domain("kuwo.cn")||Domain("soundcloud.com"))
        {
            var route=uri.AbsolutePath.Split('/').Concat(uri.Fragment.TrimStart('#').Split('?',2)[0].Split('/'));
            return route.Any(segment=>segment.Equals("mv",StringComparison.OrdinalIgnoreCase)||
                segment.Equals("video",StringComparison.OrdinalIgnoreCase))?BrowserMediaSite.Video:BrowserMediaSite.Music;
        }
        return Domain("youtube.com")||Domain("youtu.be")||Domain("bilibili.com")||Domain("b23.tv")||
            Domain("iqiyi.com")||Domain("v.qq.com")||Domain("youku.com")||Domain("mgtv.com")||
            Domain("netflix.com")||Domain("twitch.tv")||Domain("douyin.com")||Domain("vimeo.com")?
            BrowserMediaSite.Video:BrowserMediaSite.Unknown;
    }

    internal static BrowserMediaSite FromMetadata(string? serviceLabel,params string?[] labels)
    {
        var site=BrowserMediaSite.Unknown;
        foreach(var value in labels.Prepend(serviceLabel))
        {
            var label=value?.Trim();
            var address=FromAddress(label);
            if(address==BrowserMediaSite.Video)return address;
            if(address==BrowserMediaSite.Music){site=address;continue;}
            var name=label?.ToLowerInvariant();
            if(name is "youtube" or "哔哩哔哩" or "bilibili" or "b站" or "腾讯视频" or "爱奇艺" or "优酷")return BrowserMediaSite.Video;
        }
        if(site!=BrowserMediaSite.Unknown)return site;
        return serviceLabel?.Trim().ToLowerInvariant() is ("网易云音乐" or "netease cloud music" or "qq音乐" or "qq 音乐" or
            "qq music" or "apple music" or "spotify" or "youtube music" or "酷狗音乐" or "酷我音乐")?
            BrowserMediaSite.MusicServiceLabel:BrowserMediaSite.Unknown;
    }

    internal static bool CaptionMatches(string mediaTitle,string caption)
    {
        var title=mediaTitle.Trim();
        var window=caption.Trim();
        if(title.Length==0||!window.StartsWith(title,StringComparison.OrdinalIgnoreCase))return false;
        if(window.Length==title.Length)return true;
        var suffix=window[title.Length..].TrimStart();
        return suffix.Length>0&&suffix[0] is '-' or '–' or '—' or '|' or '·' or '｜';
    }

    internal static bool CanUseWindow(bool titleMatches,bool foreground,bool previouslyVerified,bool singleWindow,
        int tabs,int audibleTabs,bool selectedAudible)=>
        titleMatches||singleWindow&&(foreground||previouslyVerified)&&(tabs==1||audibleTabs==1&&selectedAudible);
}
