using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using LumiBar;

internal static class PipeTests
{
    public static async Task<List<string>> Run()
    {
        var results=new List<string>();void Check(bool ok,string name)=>results.Add($"{(ok?"PASS":"FAIL")} {name}");
        await IpcStorageRegression.Run(Check);
        var name="LumiBar.Frontend.v1."+Guid.NewGuid().ToString("N");
        JsonElement captured=default;
        Task<object?> Hold(JsonElement args){captured=args;return Task.FromResult<object?>(null);}
        string? logged=null;
        using var server=new FrontendPipeServer(name,(_,method,args,ct)=>method switch
        {
            "hello"=>Task.FromResult<object?>(new{protocolVersion=1}),
            "state.get"=>Task.FromResult<object?>(new{title="微光",artist="Lumi Studio"}),
            "lyrics.import"=>Task.FromResult<object?>(FrontendPortContract.Import(args) is var doc
                ?new{length=doc.Text.Length,format=doc.Ttml?"ttml":"lrc"}:null),
            "test.hold"=>Hold(args),
            "test.fail"=>throw new InvalidOperationException("request fixture"),
            _=>throw new FrontendApiException("method_not_found","unknown")
        },(category,_)=>logged=category);
        var context=new CountingContext();var previous=SynchronizationContext.Current;
        try{SynchronizationContext.SetSynchronizationContext(context);server.Start();}finally{SynchronizationContext.SetSynchronizationContext(previous);}
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var pipe=new NamedPipeClientStream(".",name,PipeDirection.InOut,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);await pipe.ConnectAsync(timeout.Token);
        using var reader=new StreamReader(pipe,new UTF8Encoding(false),false,4096,true);
        async Task<JsonDocument> Call(string line)
        {
            var bytes=Encoding.UTF8.GetBytes(line+"\n");var split=Math.Min(3,bytes.Length);await pipe.WriteAsync(bytes.AsMemory(0,split),timeout.Token);await pipe.WriteAsync(bytes.AsMemory(split),timeout.Token);
            return JsonDocument.Parse((await reader.ReadLineAsync(timeout.Token))!);
        }
        using(var response=await Call("{\"id\":\"a\",\"method\":\"state.get\"}"))Check(response.RootElement.GetProperty("error").GetProperty("code").GetString()=="handshake_required","Pipe requires handshake");
        using(var response=await Call("{\"id\":\"b\",\"method\":\"hello\",\"params\":{\"protocolVersion\":2}}"))Check(response.RootElement.GetProperty("error").GetProperty("code").GetString()=="version_mismatch","Pipe rejects unsupported protocol version");
        using(var response=await Call("{\"id\":\"c\",\"method\":\"hello\",\"params\":{\"protocolVersion\":1}}"))Check(response.RootElement.GetProperty("ok").GetBoolean(),"Pipe accepts supported protocol");
        using(var response=await Call("{\"id\":\"d\",\"method\":\"state.get\"}"))Check(response.RootElement.GetProperty("id").GetString()=="d"&&response.RootElement.GetProperty("data").GetProperty("title").GetString()=="微光","Fragmented pipe frames retain IDs and UTF-8 data");
        using(var response=await Call("{\"id\":\"e\",\"method\":\"shell.execute\"}"))Check(response.RootElement.GetProperty("error").GetProperty("code").GetString()=="method_not_found","Unknown command rejected");
        using(var response=await Call("{"))Check(response.RootElement.GetProperty("error").GetProperty("code").GetString()=="invalid_json","Malformed JSON yields structured error");
        using(var response=await Call("{\"id\":\"f\",\"method\":\"state.get\"}"))Check(response.RootElement.GetProperty("ok").GetBoolean(),"Connection survives malformed request");
        using(var response=await Call("""{"id":"owned","method":"test.hold","params":{"value":"lyrics"}}"""))
            Check(response.RootElement.GetProperty("ok").GetBoolean()&&captured.GetProperty("value").GetString()=="lyrics",
                "Queued IPC arguments remain readable after the request document is disposed");
        using(var response=await Call("""{"id":"failure","method":"test.fail"}"""))
            Check(response.RootElement.GetProperty("error").GetProperty("code").GetString()=="operation_failed"&&logged=="frontend pipe request",
                "Unexpected pipe request errors leave a diagnostic and a structured error response");
        var document="<tt><body><div><p>"+new string('词',24000)+"</p></div></body></tt>";
        var largeRequest=JsonSerializer.Serialize(new{id="large",method="lyrics.import",@params=new{trackKey="qa",text=document,format="ttml"}});
        using(var response=await Call(largeRequest))
            Check(response.RootElement.GetProperty("ok").GetBoolean()&&
                response.RootElement.GetProperty("data").GetProperty("length").GetInt32()==document.Length&&
                response.RootElement.GetProperty("data").GetProperty("format").GetString()=="ttml",
                "Pipe receives a TTML document above the legacy 16 KiB frame limit");
        var adjacent=Encoding.UTF8.GetBytes("{\"id\":\"adj1\",\"method\":\"state.get\"}\r\n{\"id\":\"adj2\",\"method\":\"state.get\"}\n");
        await pipe.WriteAsync(adjacent,timeout.Token);
        using(var one=JsonDocument.Parse((await reader.ReadLineAsync(timeout.Token))!))
        using(var two=JsonDocument.Parse((await reader.ReadLineAsync(timeout.Token))!))
            Check(one.RootElement.GetProperty("id").GetString()=="adj1"&&two.RootElement.GetProperty("id").GetString()=="adj2",
                "Buffered pipe framing preserves consecutive requests and CRLF");
        var endpoint=Path.Combine(AppContext.BaseDirectory,"test-data","sdk-endpoint.json");Directory.CreateDirectory(Path.GetDirectoryName(endpoint)!);
        await File.WriteAllTextAsync(endpoint,JsonSerializer.Serialize(new{protocolVersion=1,pipeName=name}));
        using(var sdk=new LumiBar.Frontend.Sdk.LumiBarClient())
        {
            await sdk.ConnectAsync(endpoint,timeout.Token);var state=await sdk.RequestAsync("state.get",ct:timeout.Token);
            Check(state.GetProperty("title").GetString()=="微光","Delivered C# SDK connects and reads typed JSON");
        }
        Check(context.Posts==0,"Pipe transport does not capture frontend UI synchronization context");
        return results;
    }
}
internal sealed class CountingContext : SynchronizationContext
{
    private int _posts;
    public int Posts=>Volatile.Read(ref _posts);
    public override void Post(SendOrPostCallback d,object? state){Interlocked.Increment(ref _posts);ThreadPool.QueueUserWorkItem(_=>d(state));}
}
