using System.IO.Pipes;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;

namespace LumiBar;

internal readonly record struct FrontendPeer(Guid ConnectionId,int ProcessId);
internal sealed class FrontendApiException(string code,string message):Exception(message)
{
    public string Code {get;}=code;
}

/// <summary>Versioned local transport shared by the application and integration tests.</summary>
internal sealed class FrontendPipeServer : IDisposable
{
    internal static readonly JsonSerializerOptions Json=new(){PropertyNamingPolicy=JsonNamingPolicy.CamelCase};
    private readonly string _name;
    private readonly Func<FrontendPeer,string,JsonElement,CancellationToken,Task<object?>> _handler;
    private readonly Action<string,Exception>? _log;
    private readonly object _lifecycle=new();
    private readonly CancellationTokenSource _stop=new();
    internal const int MaxConnections=16;
    // A 1 MiB UTF-8 document can expand up to sixfold when JSON escapes it.
    internal const int MaxRequestChars=6*1024*1024+4096;
    private readonly SemaphoreSlim _slots=new(MaxConnections);
    [DllImport("kernel32.dll",SetLastError=true)] private static extern bool GetNamedPipeClientProcessId(Microsoft.Win32.SafeHandles.SafePipeHandle pipe,out uint pid);
    private Task? _listener;
    private bool _disposed;
    public FrontendPipeServer(string name,Func<string,JsonElement,CancellationToken,Task<object?>> handler):this(name,(_,method,args,ct)=>handler(method,args,ct)){}
    public FrontendPipeServer(string name,Func<FrontendPeer,string,JsonElement,CancellationToken,Task<object?>> handler,
        Action<string,Exception>? log=null){_name=name;_handler=handler;_log=log;}
    // Start is called from WinUI. Keep framing, JSON and pipe waits off its dispatcher.
    public void Start()
    {
        lock(_lifecycle)
        {
            if(!_disposed)_listener??=Task.Run(Listen);
        }
    }
    private async Task Listen()
    {
        var token=_stop.Token;
        var connections=new List<Task>();
        var delay=250;
        try
        {
            while(!token.IsCancellationRequested)
            {
                NamedPipeServerStream? pipe=null;var acquired=false;
                try
                {
                    await _slots.WaitAsync(token);acquired=true;
                    pipe=new(_name,PipeDirection.InOut,MaxConnections,PipeTransmissionMode.Byte,PipeOptions.Asynchronous|PipeOptions.CurrentUserOnly);
                    await pipe.WaitForConnectionAsync(token);
                    connections.RemoveAll(connection=>connection.IsCompleted);
                    connections.Add(Serve(pipe,token));pipe=null;acquired=false;delay=250;
                }
                catch(OperationCanceledException) when(token.IsCancellationRequested){break;}
                catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or Win32Exception or InvalidOperationException)
                {
                    if(token.IsCancellationRequested)break;
                    if(delay==250||ex is not IOException)_log?.Invoke("frontend pipe listener",ex);
                    try{await Task.Delay(delay,token);}catch(OperationCanceledException){break;}
                    delay=Math.Min(delay*2,4000);
                }
                finally
                {
                    try{pipe?.Dispose();}
                    finally{if(acquired)_slots.Release();}
                }
            }
        }
        finally{await Task.WhenAll(connections);}
    }
    private async Task Serve(NamedPipeServerStream pipe,CancellationToken stopping)
    {
        try
        {
            using(pipe)
            using(var reader=new StreamReader(pipe,new UTF8Encoding(false,true),false,4096,true))
            using(var writer=new StreamWriter(pipe,new UTF8Encoding(false),4096,true){AutoFlush=true,NewLine="\n"})
            {
                var pid=OperatingSystem.IsWindows()&&GetNamedPipeClientProcessId(pipe.SafePipeHandle,out var nativePid)?checked((int)nativePid):0;
                var peer=new FrontendPeer(Guid.NewGuid(),pid);var greeted=0;
                var frames=new RequestFrames(reader);
                using var connection=CancellationTokenSource.CreateLinkedTokenSource(stopping);
                var token=connection.Token;
                var inbox=Channel.CreateBounded<(string Text,TaskCompletionSource<bool>? Ack)>(4);
                var queuedChars=0;
                async Task Receive()
                {
                    try
                    {
                        while(!token.IsCancellationRequested)
                        {
                            using var idle=CancellationTokenSource.CreateLinkedTokenSource(token);idle.CancelAfter(TimeSpan.FromSeconds(60));
                            var line=await frames.ReadLine(idle.Token,Volatile.Read(ref greeted)==0?64*1024:MaxRequestChars);
                            if(line==null)break;
                            var ack=Volatile.Read(ref greeted)==0?new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously):null;
                            if(Interlocked.Add(ref queuedChars,line.Length)>MaxRequestChars||!inbox.Writer.TryWrite((line,ack)))
                                throw new InvalidDataException("Too many queued requests");
                            if(ack!=null)await ack.Task.WaitAsync(token);
                        }
                    }
                    catch(Exception ex) when(ex is IOException or OperationCanceledException or DecoderFallbackException or InvalidDataException){}
                    finally{inbox.Writer.TryComplete();connection.Cancel();}
                }
                var receive=Receive();
                try
                {
                await foreach(var frame in inbox.Reader.ReadAllAsync(token))
                {
                    var line=frame.Text;Interlocked.Add(ref queuedChars,-line.Length);
                    string? id=null;object response;
                    try
                    {
                        using var doc=JsonDocument.Parse(line,new JsonDocumentOptions{MaxDepth=16});var root=doc.RootElement;
                        if(root.ValueKind!=JsonValueKind.Object||!root.TryGetProperty("id",out var idNode)||idNode.ValueKind!=JsonValueKind.String||(id=idNode.GetString()) is not {Length:>0 and <=64})throw new FrontendApiException("invalid_request","id 必须为 1–64 字符的字符串。");
                        if(!root.TryGetProperty("method",out var methodNode)||methodNode.ValueKind!=JsonValueKind.String)throw new FrontendApiException("invalid_request","缺少 method。");
                        var method=methodNode.GetString()!;
                        // A UI callback may outlive its canceled request. Give it an owned value.
                        var args=root.TryGetProperty("params",out var p)?p.Clone():default;
                        if(method=="hello")
                        {
                            if(args.ValueKind!=JsonValueKind.Object||!args.TryGetProperty("protocolVersion",out var v)||v.ValueKind!=JsonValueKind.Number||!v.TryGetInt32(out var version)||version!=1)throw new FrontendApiException("version_mismatch","当前支持 protocolVersion 1。");
                            Volatile.Write(ref greeted,1);
                        }
                        else if(Volatile.Read(ref greeted)==0)throw new FrontendApiException("handshake_required","先发送 hello。");
                        var data=await _handler(peer,method,args,token).WaitAsync(token);
                        response=new{id,ok=true,data};
                    }
                    catch(JsonException){response=new{id,ok=false,error=new{code="invalid_json",message="JSON 格式有误。"}};}
                    catch(FrontendApiException ex){response=new{id,ok=false,error=new{code=ex.Code,message=ex.Message}};}
                    catch(OperationCanceledException) when(token.IsCancellationRequested){break;}
                    catch(Exception ex)
                    {
                        _log?.Invoke("frontend pipe request",ex);
                        response=new{id,ok=false,error=new{code="operation_failed",message="操作失败，请稍后重试。"}};
                    }
                    using var write=CancellationTokenSource.CreateLinkedTokenSource(token);write.CancelAfter(TimeSpan.FromSeconds(5));
                    await writer.WriteLineAsync(JsonSerializer.Serialize(response,Json).AsMemory(),write.Token);
                    frame.Ack?.TrySetResult(true);
                }
                }
                finally{connection.Cancel();await receive;}
            }
        }
        catch(Exception ex) when(ex is IOException or OperationCanceledException or DecoderFallbackException or InvalidDataException){}
        catch(Exception ex){if(!stopping.IsCancellationRequested)_log?.Invoke("frontend pipe connection",ex);}
        finally{_slots.Release();}
    }
    internal sealed class RequestFrames(StreamReader reader,int maxChars=MaxRequestChars)
    {
        private readonly char[] _buffer=new char[4096];
        private int _offset,_filled;

        internal async Task<string?> ReadLine(CancellationToken ct,int? limit=null)
        {
            var line=new StringBuilder();
            while(true)
            {
                if(_offset==_filled)
                {
                    _filled=await reader.ReadAsync(_buffer.AsMemory(),ct);
                    if(_filled==0)return null;
                    _offset=0;
                }
                var newline=Array.IndexOf(_buffer,'\n',_offset,_filled-_offset);
                var end=newline<0?_filled:newline;
                var available=end-_offset;
                if(line.Length+available>(limit??maxChars))throw new InvalidDataException("Request too long");
                line.Append(_buffer,_offset,available);
                _offset=end;
                if(newline>=0){_offset++;return line.ToString().TrimEnd('\r');}
            }
        }
    }
    public void Dispose()
    {
        Task? listener;
        lock(_lifecycle)
        {
            if(_disposed)return;
            _disposed=true;listener=_listener;
        }
        try{_stop.Cancel();}
        finally{_=ReleaseWhenStopped(listener);}
    }

    private async Task ReleaseWhenStopped(Task? listener)
    {
        try{if(listener!=null)await listener.ConfigureAwait(false);}
        catch(Exception ex){_log?.Invoke("frontend pipe shutdown",ex);}
        finally{_slots.Dispose();_stop.Dispose();}
    }
}
