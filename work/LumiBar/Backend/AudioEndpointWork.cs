namespace LumiBar;

// CoreAudio COM operations can block even after their caller leaves. Keep that
// work off the dispatcher and serialize its actual lifetime, not just the wait.
internal sealed class AudioEndpointWork
{
    private readonly SemaphoreSlim _gate=new(1,1);

    internal Task<T> Run<T>(Func<CancellationToken,T> action,CancellationToken cancellationToken=default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var work=RunCore(action,cancellationToken);
        _=work.ContinueWith(failed=>_ = failed.Exception,CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted|TaskContinuationOptions.ExecuteSynchronously,TaskScheduler.Default);
        return work.WaitAsync(cancellationToken);
    }

    private async Task<T> RunCore<T>(Func<CancellationToken,T> action,CancellationToken ct)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            return await Task.Run(()=>{ct.ThrowIfCancellationRequested();return action(ct);},CancellationToken.None)
                .ConfigureAwait(false);
        }
        finally{_gate.Release();}
    }
}
