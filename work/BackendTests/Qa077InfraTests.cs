using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using LumiBar;

internal static class Qa077InfraTests
{
    internal static async Task Run(Action<bool,string> check)
    {
        var edge=new CapsuleEdgePixels();
        for(var pass=0;pass<2;pass++)
        {
            var before=edge.RasterizeCount;
            foreach(var pixelWidth in Enumerable.Range(80,1121))
            {
                var width=(float)(pixelWidth/1.65625)*1.65625;
                var height=CapsuleGeometry.OuterHeight*1.65625;
                edge.Draw(new byte[(int)Math.Ceiling(width)*(int)Math.Ceiling(height)*4],width,height,1.65625,true);
            }
            if(pass==1)check(edge.RasterizeCount==before,"QA077 a full fractional DPI resize sweep reuses every exact cap without cache churn");
        }
        check(!ReservationSnapshot.IsStale(2500,1000)&&ReservationSnapshot.IsStale(2501,1000),"QA077 reservation freshness boundary is shared");
        var leases=new RendererLeaseStore();var lease=leases.Register(17,1,"fixture",21,22,new(),100);
        Parallel.For(0,500,_=>leases.RenewFor(17,lease.Id,lease.Token,200));
        check(lease.Deadline==5200,"QA077 renderer heartbeats can renew independently of the UI thread");
        leases.Release("done");var rejected=false;
        try{leases.Renew(lease,300);}catch(FrontendApiException){rejected=true;}
        check(rejected,"QA077 released renderer leases cannot be revived by a late heartbeat");
        check(!DiagnosticPrivacy.Redact("file C:/Users/Example/Documents/sample.log").Contains("Example"),"QA077 diagnostic redaction covers forward slash user paths");
        check(!DiagnosticPrivacy.Redact("password=two secret words; state=ready").Contains("secret words"),"QA077 diagnostic redaction covers unquoted multiword credentials");
        var name="LumiBar.Qa077."+Guid.NewGuid().ToString("N");var entered=0;var canceled=0;
        using var server=new FrontendPipeServer(name,async(method,args,ct)=>
        {
            if(method=="wait")
            {
                Interlocked.Increment(ref entered);
                try{await Task.Delay(25000,ct);}catch(OperationCanceledException){Interlocked.Increment(ref canceled);throw;}
            }
            return new{ready=true};
        });server.Start();
        using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(10));
        async Task<NamedPipeClientStream> Connect()
        {
            var pipe=new NamedPipeClientStream(".",name,PipeDirection.InOut,PipeOptions.Asynchronous);
            await pipe.ConnectAsync(deadline.Token);return pipe;
        }
        async Task Greet(NamedPipeClientStream pipe)
        {
            var bytes=Encoding.UTF8.GetBytes("{\"id\":\"hello\",\"method\":\"hello\",\"params\":{\"protocolVersion\":1}}\n");
            await pipe.WriteAsync(bytes,deadline.Token);
            using var reader=new StreamReader(pipe,Encoding.UTF8,false,4096,true);
            using var doc=JsonDocument.Parse((await reader.ReadLineAsync(deadline.Token))!);
            if(!doc.RootElement.GetProperty("ok").GetBoolean())throw new InvalidDataException("hello failed");
        }
        for(var i=0;i<FrontendPipeServer.MaxConnections;i++)
        {
            using var pipe=await Connect();await Greet(pipe);
            await pipe.WriteAsync(Encoding.UTF8.GetBytes("{\"id\":\"wait\",\"method\":\"wait\"}\n"),deadline.Token);
            var until=Environment.TickCount64+700;
            while(Volatile.Read(ref entered)<=i&&Environment.TickCount64<until)await Task.Delay(5,deadline.Token);
        }
        var stopAt=Environment.TickCount64+2000;
        while(Volatile.Read(ref canceled)<16&&Environment.TickCount64<stopAt)await Task.Delay(10,deadline.Token);
        check(canceled==16,"QA077 disconnect cancels all long polls without waiting 25 seconds");
        using(var usable=await Connect()){await Greet(usable);check(true,"QA077 shutdown connection slot remains available after abandoned long polls");}
        using(var oversized=await Connect())
        {
            try{await oversized.WriteAsync(Encoding.UTF8.GetBytes(new string('x',70*1024)+"\n"),deadline.Token);}
            catch(IOException){}
            using var reader=new StreamReader(oversized);
            var closed=false;
            try{closed=await reader.ReadLineAsync(deadline.Token)==null;}catch(IOException){closed=true;}
            check(closed,"QA077 pre-handshake frames reject a 70KiB payload");
        }
    }
}
