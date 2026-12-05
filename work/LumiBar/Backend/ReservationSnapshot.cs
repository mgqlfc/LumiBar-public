using System.IO.MemoryMappedFiles;

namespace LumiBar;

internal sealed record ReservationSnapshot(string Status,int Error,ScreenRect? Slot,double WidthDip,uint ExplorerPid,long At,int LayerError=0,uint TaskbarBand=0,uint LayerRepairs=0,uint CallbackCount=0,uint CandidateCount=0,int DiscoveryError=0,uint ContainerKind=0)
{
    internal bool Compatible=>Status is "ready" or "reserved";
    internal const int FreshnessMs=1500;
    internal bool Reserved=>Status=="reserved"&&Slot is {} r&&r.Right>r.Left&&Environment.TickCount64-At<=FreshnessMs;

    internal static bool IsStale(long now,long heartbeat)=>heartbeat>0&&now-heartbeat>FreshnessMs;
    internal static bool ConnectionExpired(long now,long connectedAt,long heartbeat,int status)=>
        heartbeat>0&&now-heartbeat>6000||
        now-connectedAt>8000&&(heartbeat<=0||status<2);

    internal static ReservationSnapshot? ReadNative(MemoryMappedViewAccessor view,uint pid,out int status)
    {
        status=0;
        var sequence=view.ReadInt32(44);
        Thread.MemoryBarrier();
        if((sequence&1)!=0)return null;
        status=view.ReadInt32(48);
        var error=view.ReadInt32(52);
        var heartbeat=view.ReadInt64(56);
        var slot=new ScreenRect(view.ReadInt32(64),view.ReadInt32(68),view.ReadInt32(72),view.ReadInt32(76));
        var width=view.ReadDouble(80);
        // Some diagnostics are best-effort because the native producer
        // updates them independently of the response sequence.
        var callbacks=view.ReadUInt32(96);
        var candidates=view.ReadUInt32(100);
        var discovery=view.ReadInt32(104);
        var container=view.ReadUInt32(108);
        var layerError=view.ReadInt32(132);
        var band=view.ReadUInt32(136);
        var repairs=view.ReadUInt32(140);
        Thread.MemoryBarrier();
        if(sequence!=view.ReadInt32(44))return null;
        var label=status switch
        {
            2=>"ready",3=>"reserved",4=>"released",5=>"unsupported",6=>"failed",7=>"layer-only",_=>"connecting"
        };
        return new(label,error,status==3?slot:null,width,pid,heartbeat,
            layerError,band,repairs,callbacks,candidates,discovery,container);
    }
}
