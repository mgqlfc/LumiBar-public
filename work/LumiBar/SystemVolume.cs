using NAudio.CoreAudioApi;

namespace LumiBar;

internal sealed record OutputVolume(string DeviceId,double Level,bool Muted=false);

internal static class SystemVolume
{
    internal static OutputVolume Read()
    {
        using var devices=new MMDeviceEnumerator();
        using var endpoint=devices.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia);
        var volume=endpoint.AudioEndpointVolume;
        var level=volume.MasterVolumeLevelScalar;
        if(!float.IsFinite(level)||level is <0 or >1)throw new InvalidOperationException("当前输出设备不提供有效音量。");
        return new(endpoint.ID,level,volume.Mute);
    }

    internal static void ApplyUserSelection(OutputVolume observed,double level,bool unmute=false)
    {
        if(!double.IsFinite(level)||level is <0 or >1)throw new ArgumentOutOfRangeException(nameof(level));
        using var devices=new MMDeviceEnumerator();
        using var endpoint=devices.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia);
        if(!StringComparer.Ordinal.Equals(endpoint.ID,observed.DeviceId))
            throw new InvalidOperationException("默认输出设备已更换，请重新打开音量。");
        var volume=endpoint.AudioEndpointVolume;
        volume.MasterVolumeLevelScalar=(float)level;
        if(unmute&&level>0&&volume.Mute)volume.Mute=false;
    }
}
