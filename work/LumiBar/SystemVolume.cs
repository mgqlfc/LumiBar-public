using NAudio.CoreAudioApi;

namespace LumiBar;

internal sealed record OutputVolume(string DeviceId,double Level,bool Muted=false);

internal static class SystemVolume
{
    private static readonly AudioEndpointWork Work=new();

    internal static Task<OutputVolume> ReadAsync(CancellationToken ct=default)=>
        Run(Read,ct);

    internal static Task ApplyUserSelectionAsync(OutputVolume observed,double level,bool unmute=false,CancellationToken ct=default)=>
        Run(token=>{ApplyUserSelection(observed,level,unmute,token);return true;},ct);

    private static async Task<T> Run<T>(Func<CancellationToken,T> action,CancellationToken ct)
    {
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        try{return await Work.Run(action,timeout.Token).ConfigureAwait(false);}
        catch(OperationCanceledException) when(!ct.IsCancellationRequested)
        {throw new TimeoutException("输出设备响应较慢，请重新打开音量。");}
    }

    private static OutputVolume Read(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        using var devices=new MMDeviceEnumerator();
        using var endpoint=devices.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia);
        ct.ThrowIfCancellationRequested();
        var volume=endpoint.AudioEndpointVolume;
        var level=volume.MasterVolumeLevelScalar;
        ct.ThrowIfCancellationRequested();
        if(!float.IsFinite(level)||level is <0 or >1)throw new InvalidOperationException("当前输出设备不提供有效音量。");
        return new(endpoint.ID,level,volume.Mute);
    }

    private static void ApplyUserSelection(OutputVolume observed,double level,bool unmute,CancellationToken ct)
    {
        if(!double.IsFinite(level)||level is <0 or >1)throw new ArgumentOutOfRangeException(nameof(level));
        ct.ThrowIfCancellationRequested();
        using var devices=new MMDeviceEnumerator();
        using var endpoint=devices.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia);
        if(!StringComparer.Ordinal.Equals(endpoint.ID,observed.DeviceId))
            throw new InvalidOperationException("默认输出设备已更换，请重新打开音量。");
        var volume=endpoint.AudioEndpointVolume;
        // Cancellation while the enumerator or COM activation was blocked must
        // never become a delayed write after the user has closed the flyout.
        ct.ThrowIfCancellationRequested();
        volume.MasterVolumeLevelScalar=(float)level;
        ct.ThrowIfCancellationRequested();
        if(unmute&&level>0&&volume.Mute)volume.Mute=false;
    }
}
