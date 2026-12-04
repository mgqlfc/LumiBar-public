using Windows.Media.Control;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using Windows.UI;

namespace LumiBar;
internal record PlaybackCapabilities(bool Toggle,bool Previous,bool Next,bool Seek,bool Shuffle=false,bool Repeat=false);
internal readonly record struct MediaCommandTarget(GlobalSystemMediaTransportControlsSession Session,string TrackKey);
internal record Track(string Title,string Artist,string Album,string Source,bool Playing,double Position,double Duration,byte[]? Cover,Color Accent,string Key,PlaybackCapabilities? Controls=null,bool? ShuffleEnabled=null,string? RepeatMode=null,Color? SecondaryAccent=null,long PositionStamp=0,double PlaybackRate=1,PlaybackKind Kind=PlaybackKind.Unknown,BrowserMediaSite BrowserSite=BrowserMediaSite.Unknown,bool TimelineVerified=true)
{
    internal double LivePosition=>Playing&&PositionStamp!=0&&Duration>0
        ?Math.Clamp(Position+System.Diagnostics.Stopwatch.GetElapsedTime(PositionStamp).TotalSeconds*PlaybackRate,0,Duration):Position;
}
internal sealed class MediaService : IDisposable
{
    private readonly Dictionary<string,string> _playerNames=[];
    internal string PlayerName(string? source)
    {
        if(string.IsNullOrWhiteSpace(source))return "播放器";
        if(_playerNames.TryGetValue(source,out var cached))return cached;
        var started=System.Diagnostics.Stopwatch.GetTimestamp();
        string? display=null;
        try{display=Windows.ApplicationModel.AppInfo.GetFromAppUserModelId(source)?.DisplayInfo.DisplayName;}
        catch(Exception ex) when(ex is ArgumentException or System.Runtime.InteropServices.COMException or FileNotFoundException or InvalidOperationException or UnauthorizedAccessException){}
        var elapsed=System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        if(elapsed>=150)App.Trace("media-latency",$"Windows player name lookup {elapsed:F1}ms");
        return _playerNames[source]=MediaLabels.Player(source,display);
    }
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private long _managerRetryAt;
    internal event Action? Changed;
    internal GlobalSystemMediaTransportControlsSession? Session;
    private readonly Dictionary<string,(byte[] Bytes,Color Primary,Color Secondary)> _artworkCache=[];
    private CancellationTokenSource? _artworkCts;private long _changeAt;
    private int _artworkAttempts;
    private long _retryArtworkAt,_artworkNotification,_coverEventVersion;private byte[]? _previousAlbumCover;
    private readonly SemaphoreSlim _transport=new(1,1);
    private readonly object _transportState=new();
    private CancellationTokenSource? _seekCts;
    private volatile bool _transportClosed;
    private int _transportUsers;
    private Track? _lastReported;
    private readonly MediaTimelineIdentity _timelineIdentity=new();
    private MediaTimelineStatus? _lastTimelineStatus;
    internal bool IsTimelineSettling=>_timelineIdentity.ShouldRetrySoon(Environment.TickCount64);
    private readonly BrowserOriginProbe _browserOrigin=new();
    private long _browserOriginRevision;
    private string _coverKey=""; private byte[]? _cover; private Color _accent=Color.FromArgb(255,83,151,157),_secondaryAccent=Color.FromArgb(255,115,169,174);
    public async Task<Track?> Read()
    {
        using var budget=new CancellationTokenSource(TimeSpan.FromSeconds(3));
        if(_transportClosed)return null;
        try{return await ReadCore(budget.Token);}
        catch(Exception ex) when(SessionUnavailable(ex)||ex is OperationCanceledException)
        {
            ResetManager();
            _managerRetryAt=Environment.TickCount64+1000;
            if(!_transportClosed)App.Log("media session manager",ex);
            return null;
        }
    }

    private async Task<Track?> ReadCore(CancellationToken budget)
    {
        if(_manager==null)
        {
            if(Environment.TickCount64<_managerRetryAt)return null;
            var manager=await GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask(budget);
            if(_transportClosed)return null;
            _manager=manager;
            if(_manager==null)return null;
            _manager.SessionsChanged+=OnChanged;_manager.CurrentSessionChanged+=OnChanged;
        }
        var managerInUse=_manager;
        var current=managerInUse.GetCurrentSession();
        var previous=Session;
        var candidates=new List<(GlobalSystemMediaTransportControlsSession Session,bool Playing)>();
        foreach(var candidate in managerInUse.GetSessions())
        {
            if(candidate==null)continue;
            try
            {
                var state=candidate.GetPlaybackInfo();
                if(state!=null)candidates.Add((candidate,state.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing));
            }
            catch(Exception ex) when(SessionUnavailable(ex)){if(candidate==current&&IsDisconnected(ex))throw;}
        }
        var readAt=System.Diagnostics.Stopwatch.GetTimestamp();
        GlobalSystemMediaTransportControlsSessionMediaProperties? props=null;
        GlobalSystemMediaTransportControlsSessionPlaybackInfo? play=null;
        GlobalSystemMediaTransportControlsSessionTimelineProperties? timeline=null;
        GlobalSystemMediaTransportControlsSession? session=null;
        string source="";
        while(candidates.Count>0&&!budget.IsCancellationRequested)
        {
            var index=MediaRules.Select(candidates.Select(item=>(item.Playing,item.Session==current,item.Session==previous)).ToArray());
            var candidate=candidates[index].Session;
            candidates.RemoveAt(index);
            try
            {
                using var probe=CancellationTokenSource.CreateLinkedTokenSource(budget);
                probe.CancelAfter(TimeSpan.FromMilliseconds(1250));
                var initial=await candidate.TryGetMediaPropertiesAsync().AsTask(probe.Token);
                if(_transportClosed||!ReferenceEquals(_manager,managerInUse))return null;
                if(string.IsNullOrWhiteSpace(initial?.Title))continue;
                var playback=candidate.GetPlaybackInfo();
                if(playback?.Controls==null)continue;
                timeline=candidate.GetTimelineProperties();
                source=candidate.SourceAppUserModelId??"";
                props=initial;
                play=playback;
                session=candidate;
                break;
            }
            catch(Exception ex) when(SessionUnavailable(ex)||ex is OperationCanceledException)
            {if(candidate==current&&IsDisconnected(ex))throw;}
        }
        if(_transportClosed)return null;
        SelectSession(session);
        if(session==null||props==null||play==null)
        {
            _artworkCts?.Cancel();_coverKey="";_cover=null;_previousAlbumCover=null;_lastReported=null;
            _timelineIdentity.Reset();
            _lastTimelineStatus=null;
            return null;
        }
        var title=props.Title;
        var artist=props.Artist??"";
        var album=props.AlbumTitle??"";
        var reported=timeline==null?0:(timeline.EndTime-timeline.StartTime).TotalSeconds;
        var retained=previous==session&&_lastReported is {} last&&last.Source==source&&
            last.Title==title&&last.Artist==artist&&last.Album==album?last:null;
        var raw=timeline==null?-1:(timeline.Position-timeline.StartTime).TotalSeconds;
        var updated=timeline?.LastUpdatedTime??default;
        var playing=play.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        var rate=play.PlaybackRate is {} reportedRate&&double.IsFinite(reportedRate)?Math.Clamp(reportedRate,.1,4):1;
        var identity=_timelineIdentity.Read(previous==session,retained!=null,new(reported,raw,updated,playing,rate),Environment.TickCount64);
        var duration=identity.Duration;
        if(retained==null||_lastTimelineStatus!=identity.Status)
        {
            App.Trace("media-timeline",$"{identity.Status} reported={reported:F3}s accepted={duration:F3}s");
            _lastTimelineStatus=identity.Status;
        }
        var key=MediaRules.TrackKey(source,title,artist,album,duration);
        if(key!=_coverKey){
            var previousLoad=_artworkCts;_artworkCts=null;previousLoad?.Cancel();
            if(_lastReported is {} lastTrack&&!string.IsNullOrWhiteSpace(lastTrack.Album)&&!string.IsNullOrWhiteSpace(album)&&
                !StringComparer.OrdinalIgnoreCase.Equals(lastTrack.Album,album))
                _previousAlbumCover=_cover??_previousAlbumCover;
            else if(_cover!=null)_previousAlbumCover=null;
            _coverKey=key;_cover=null;_artworkAttempts=0;_retryArtworkAt=0;
            // Metadata can arrive before its thumbnail. Never pair a new song
            // with the previous song's colour while artwork is still loading.
            var fallback=CoverPalette.Extract([]);
            _accent=Color.FromArgb(255,fallback.Primary.R,fallback.Primary.G,fallback.Primary.B);
            _secondaryAccent=Color.FromArgb(255,fallback.Secondary.R,fallback.Secondary.G,fallback.Secondary.B);
            if(_artworkCache.TryGetValue(key,out var cached))(_cover,_accent,_secondaryAccent)=cached;
            App.Trace("media-latency",$"metadata read={System.Diagnostics.Stopwatch.GetElapsedTime(readAt).TotalMilliseconds:F1}ms event={(_changeAt==0?-1:System.Diagnostics.Stopwatch.GetElapsedTime(_changeAt).TotalMilliseconds):F1}ms");
        }
        var artworkEvent=Interlocked.Read(ref _artworkNotification);
        if(_coverEventVersion!=artworkEvent){_coverEventVersion=artworkEvent;if(_artworkAttempts>=4)_artworkAttempts=0;}
        if(_cover==null&&_artworkCts==null&&_artworkAttempts<4&&Environment.TickCount64>=_retryArtworkAt)
        {
            var work=new CancellationTokenSource(TimeSpan.FromSeconds(3));
            _artworkCts=work;_artworkAttempts++;_retryArtworkAt=Environment.TickCount64+1200;
            _=LoadArtwork(key,props,work,artworkEvent);
        }
        var position=(!identity.UseTimeline||updated.Year<2000)&&retained?.Key==key?
            retained.LivePosition:identity.UseTimeline?MediaRules.Position(raw,duration,playing,rate,updated,DateTimeOffset.Now):0;
        var controls=play.Controls;
        var kind=MediaRules.Classify(props.PlaybackType?.ToString());
        var site=BrowserMediaSite.Unknown;
        if(MediaRules.IsBrowser(source))
        {
            site=BrowserMediaSites.FromMetadata(props.Subtitle,props.Artist,props.AlbumTitle,props.AlbumArtist);
            if((site is BrowserMediaSite.Unknown or BrowserMediaSite.MusicServiceLabel)&&kind!=PlaybackKind.Video)
            {
                var observed=_browserOrigin.Read(key,Interlocked.Read(ref _browserOriginRevision),source,title,
                    ()=>OnChanged(this,EventArgs.Empty));
                if(observed is BrowserMediaSite.Music or BrowserMediaSite.Video||site==BrowserMediaSite.Unknown)site=observed;
            }
            if(site==BrowserMediaSite.Video)kind=PlaybackKind.Video;
            else if((site is BrowserMediaSite.Music or BrowserMediaSite.MusicServiceLabel)&&kind==PlaybackKind.Unknown)kind=PlaybackKind.Music;
        }
        return _lastReported=new(title,artist,album,source,playing,position,duration,_cover,_accent,key,new(controls.IsPlayPauseToggleEnabled,controls.IsPreviousEnabled,controls.IsNextEnabled,controls.IsPlaybackPositionEnabled,controls.IsShuffleEnabled,controls.IsRepeatEnabled),play.IsShuffleActive,play.AutoRepeatMode?.ToString(),_secondaryAccent,System.Diagnostics.Stopwatch.GetTimestamp(),rate,kind,site,_timelineIdentity.IsVerified);
    }
    private async Task LoadArtwork(string key,GlobalSystemMediaTransportControlsSessionMediaProperties properties,CancellationTokenSource work,long artworkEvent)
    {
        var started=System.Diagnostics.Stopwatch.GetTimestamp();
        var token=work.Token;
        var noThumbnail=false;
        try{
            // The WinRT thumbnail getter can wait for the player to marshal its
            // stream reference. Keep that wait away from the WinUI dispatcher.
            var thumbnail=await Task.Run(()=>
            {
                var lookup=System.Diagnostics.Stopwatch.GetTimestamp();
                var value=properties.Thumbnail;
                var elapsed=System.Diagnostics.Stopwatch.GetElapsedTime(lookup).TotalMilliseconds;
                if(elapsed>=150)App.Trace("media-latency",$"thumbnail lookup {elapsed:F1}ms");
                return value;
            },token);
            token.ThrowIfCancellationRequested();
            if(thumbnail==null){noThumbnail=true;return;}
            using var stream=await thumbnail.OpenReadAsync().AsTask(token);
            if(stream.Size==0||stream.Size>8*1024*1024)return;
            using var reader=new DataReader(stream.GetInputStreamAt(0));await reader.LoadAsync((uint)stream.Size).AsTask(token);
            var bytes=new byte[(int)stream.Size];reader.ReadBytes(bytes);
            if(MediaRules.ArtworkMatchesPreviousAlbum(_previousAlbumCover,bytes))return;
            var pair=await Palette(bytes);token.ThrowIfCancellationRequested();
            if(key!=_coverKey)return;
            if(_artworkCache.Count>=8)_artworkCache.Remove(_artworkCache.Keys.First());
            _artworkCache[key]=(bytes,pair.Primary,pair.Secondary);
            (_cover,_accent,_secondaryAccent)=(bytes,pair.Primary,pair.Secondary);_previousAlbumCover=null;
            App.Trace("media-latency",$"artwork {System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds:F1}ms");
            Changed?.Invoke();
        }catch(OperationCanceledException){}catch(Exception ex){App.Log("media artwork",ex);}
        finally
        {
            if(ReferenceEquals(_artworkCts,work))
            {
                _artworkCts=null;
                if(noThumbnail&&artworkEvent==Interlocked.Read(ref _artworkNotification))_artworkAttempts=4;
            }
            work.Dispose();
        }
    }
    private static bool SessionUnavailable(Exception ex)=>ex is System.Runtime.InteropServices.COMException or
        InvalidOperationException or ArgumentException or UnauthorizedAccessException;
    private static bool IsDisconnected(Exception ex)=>ex.HResult is
        unchecked((int)0x80010108) or unchecked((int)0x800706BA) or unchecked((int)0x800706BE) or unchecked((int)0x800401FD)
        or unchecked((int)0x80000013) or unchecked((int)0x80010007) or unchecked((int)0x80010012);

    public Task Toggle()=>SendControl(
        controls=>controls.IsPlayPauseToggleEnabled,(session,token)=>session.TryTogglePlayPauseAsync().AsTask(token),
        "播放器暂不支持播放 / 暂停控制。",allowMissing:true);
    public Task Next()=>SendControl(
        controls=>controls.IsNextEnabled,(session,token)=>session.TrySkipNextAsync().AsTask(token),
        "播放器暂不支持下一首。",allowMissing:true);
    public Task Previous()=>SendControl(
        controls=>controls.IsPreviousEnabled,(session,token)=>session.TrySkipPreviousAsync().AsTask(token),
        "播放器暂不支持上一首。",allowMissing:true);
    public Task SetShuffle(bool enabled)=>SendControl(
        controls=>controls.IsShuffleEnabled,(session,token)=>session.TryChangeShuffleActiveAsync(enabled).AsTask(token),
        "播放器暂不支持随机播放控制。");

    public Task SetRepeat(string mode)
    {
        if(mode is not ("None" or "Track" or "List"))throw new ArgumentException("循环模式有误。");
        var repeat=Enum.Parse<Windows.Media.MediaPlaybackAutoRepeatMode>(mode);
        return SendControl(controls=>controls.IsRepeatEnabled,
            (session,token)=>session.TryChangeAutoRepeatModeAsync(repeat).AsTask(token),"播放器暂不支持循环模式控制。");
    }

    private async Task SendControl(Func<GlobalSystemMediaTransportControlsSessionPlaybackControls,bool> supports,
        Func<GlobalSystemMediaTransportControlsSession,CancellationToken,Task<bool>> send,string unavailable,bool allowMissing=false)
    {
        var session=Session;
        if(session==null)
        {
            if(allowMissing)return;
            throw new InvalidOperationException("当前没有媒体会话。");
        }
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(3));
        try
        {
            await EnterTransport(timeout.Token);
            try
            {
                if(session!=Session)throw new InvalidOperationException("播放器已经切换。");
                var controls=session.GetPlaybackInfo()?.Controls;
                if(controls==null||!supports(controls)||!await send(session,timeout.Token))
                    throw new InvalidOperationException(unavailable);
            }
            finally{LeaveTransport();}
        }
        catch(OperationCanceledException){throw new TimeoutException("播放器没有及时响应，请稍后再试。");}
        catch(Exception ex) when(IsTransportFailure(ex)){throw TransportError(session,ex);}
    }
    internal MediaCommandTarget? SeekTarget(string? key)=>
        Session is {} session&&!string.IsNullOrWhiteSpace(key)?new(session,key):null;
    internal async Task Seek(double seconds,MediaCommandTarget? request)
    {
        if(request is not {} expected||!double.IsFinite(seconds))throw new InvalidOperationException("当前没有可调整进度的歌曲。");
        var session=expected.Session;
        if(session!=Session||_coverKey!=expected.TrackKey)throw new InvalidOperationException("歌曲已经切换。");

        _seekCts?.Cancel();
        using var work=new CancellationTokenSource();
        _seekCts=work;
        var token=work.Token;
        try
        {
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(3));
            await EnterTransport(timeout.Token);
            GlobalSystemMediaTransportControlsSessionTimelineProperties timeline;
            TimeSpan target;
            DateTimeOffset issuedAt;
            try
            {
                var properties=await session.TryGetMediaPropertiesAsync().AsTask(timeout.Token);
                token.ThrowIfCancellationRequested();
                timeline=session.GetTimelineProperties();
                if(properties==null||timeline==null||session!=Session||_coverKey!=expected.TrackKey)
                    throw new InvalidOperationException("歌曲已经切换。");
                var source=session.SourceAppUserModelId;
                var reported=(timeline.EndTime-timeline.StartTime).TotalSeconds;
                if(_lastReported is not {} previous||previous.Key!=expected.TrackKey||previous.Source!=source||
                    previous.Title!=properties.Title||previous.Artist!=(properties.Artist??"")||previous.Album!=(properties.AlbumTitle??""))
                    throw new InvalidOperationException("歌曲已经切换。");
                var duration=previous.Duration;
                if(duration<=0)throw new InvalidOperationException("播放器尚未提供歌曲时长。");
                if(reported>0&&!MediaTimelineIdentity.SameDuration(reported,duration))
                    throw new InvalidOperationException("播放器正在更新歌曲时长，请稍后调整进度。");
                target=timeline.StartTime+TimeSpan.FromSeconds(Math.Clamp(seconds,0,duration));
                issuedAt=DateTimeOffset.UtcNow;
                if(session.GetPlaybackInfo()?.Controls?.IsPlaybackPositionEnabled!=true||
                    !await session.TryChangePlaybackPositionAsync(target.Ticks).AsTask(timeout.Token))
                    throw new InvalidOperationException("播放器暂不支持调整播放进度。");
            }
            finally{LeaveTransport();}
            // Some GSMTC providers acknowledge the request before publishing an updated timeline.
            var started=Environment.TickCount64;
            while(Environment.TickCount64-started<6500)
            {
                token.ThrowIfCancellationRequested();
                if(session!=Session||_coverKey!=expected.TrackKey)throw new InvalidOperationException("歌曲已经切换。");
                var actual=session.GetTimelineProperties();
                if(actual!=null&&actual.LastUpdatedTime>timeline.LastUpdatedTime)
                {
                    var playback=session.GetPlaybackInfo();
                    var playing=playback?.PlaybackStatus==GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                    if(MediaRules.SeekConfirmed((actual.Position-target).TotalSeconds,actual.LastUpdatedTime,issuedAt,playing,playback?.PlaybackRate))return;
                }
                await Task.Delay(100,token);
            }
            throw new TimeoutException("播放器尚未更新进度，请稍后再试。");
        }
        catch(OperationCanceledException) when(!token.IsCancellationRequested)
        {
            throw new TimeoutException("播放器没有及时接收定位，请稍后再试。");
        }
        catch(Exception ex) when(IsTransportFailure(ex)){throw TransportError(session,ex);}
        finally{if(ReferenceEquals(_seekCts,work))_seekCts=null;}
    }
    private static bool IsTransportFailure(Exception ex)=>SessionUnavailable(ex)&&
        (ex is not InvalidOperationException||IsDisconnected(ex));

    private InvalidOperationException TransportError(GlobalSystemMediaTransportControlsSession session,Exception ex)
    {
        if(ReferenceEquals(session,Session)&&IsDisconnected(ex))ResetManager();
        OnChanged(this,EventArgs.Empty);
        return new InvalidOperationException("播放器暂时没有响应，请稍后再试。",ex);
    }

    private void OnChanged(object sender,object args)
    {
        if(_transportClosed)return;
        _changeAt=System.Diagnostics.Stopwatch.GetTimestamp();Changed?.Invoke();
    }
    private void OnMediaPropertiesChanged(GlobalSystemMediaTransportControlsSession sender,MediaPropertiesChangedEventArgs args)
    {
        Interlocked.Increment(ref _artworkNotification);
        Interlocked.Increment(ref _browserOriginRevision);
        OnChanged(sender,args);
    }
    private void SelectSession(GlobalSystemMediaTransportControlsSession? next)
    {
        if(Session==next)return;
        Interlocked.Increment(ref _browserOriginRevision);
        if(Session is {} previous)
        {
            ChangeSubscription(()=>previous.MediaPropertiesChanged-=OnMediaPropertiesChanged);
            ChangeSubscription(()=>previous.PlaybackInfoChanged-=OnChanged);
            ChangeSubscription(()=>previous.TimelinePropertiesChanged-=OnChanged);
        }
        Session=next;
        if(next!=null)
        {
            ChangeSubscription(()=>next.MediaPropertiesChanged+=OnMediaPropertiesChanged);
            ChangeSubscription(()=>next.PlaybackInfoChanged+=OnChanged);
            ChangeSubscription(()=>next.TimelinePropertiesChanged+=OnChanged);
        }
    }
    private static void ChangeSubscription(Action change)
    {
        try{change();}
        catch(Exception ex) when(SessionUnavailable(ex)||ex is OperationCanceledException){App.Log("media session event",ex);}
    }

    private void ResetManager()
    {
        var previous=_manager;
        _manager=null;
        SelectSession(null);
        if(previous==null)return;
        ChangeSubscription(()=>previous.SessionsChanged-=OnChanged);
        ChangeSubscription(()=>previous.CurrentSessionChanged-=OnChanged);
    }
    private async Task EnterTransport(CancellationToken token)
    {
        lock(_transportState)
        {
            ObjectDisposedException.ThrowIf(_transportClosed,this);
            _transportUsers++;
        }
        try{await _transport.WaitAsync(token);}
        catch{LeaveTransport(acquired:false);throw;}
    }
    private void LeaveTransport(bool acquired=true)
    {
        lock(_transportState)
        {
            if(acquired)_transport.Release();
            if(--_transportUsers==0&&_transportClosed)_transport.Dispose();
        }
    }
    public void Dispose()
    {
        lock(_transportState)
        {
            if(_transportClosed)return;
            _transportClosed=true;
            if(_transportUsers==0)_transport.Dispose();
        }
        _seekCts?.Cancel();
        _artworkCts?.Cancel();
        ResetManager();
        Changed=null;
    }
    internal static async Task<(Color Primary,Color Secondary)> Palette(byte[] bytes)
    {
        using var stream=new InMemoryRandomAccessStream();using(var writer=new DataWriter(stream)){writer.WriteBytes(bytes);await writer.StoreAsync();writer.DetachStream();}
        stream.Seek(0);var decoder=await BitmapDecoder.CreateAsync(stream);
        var pixels=(await decoder.GetPixelDataAsync(BitmapPixelFormat.Rgba8,BitmapAlphaMode.Straight,new BitmapTransform{ScaledWidth=32,ScaledHeight=32},ExifOrientationMode.IgnoreExifOrientation,ColorManagementMode.DoNotColorManage)).DetachPixelData();
        var pair=CoverPalette.Extract(pixels);return (Color.FromArgb(255,pair.Primary.R,pair.Primary.G,pair.Primary.B),Color.FromArgb(255,pair.Secondary.R,pair.Secondary.G,pair.Secondary.B));
    }
}
