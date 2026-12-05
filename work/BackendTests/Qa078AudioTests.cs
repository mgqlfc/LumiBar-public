using LumiBar;

internal static class Qa078AudioTests
{
    internal static async Task Run(Action<bool,string> check)
    {
        var work=new AudioEndpointWork();
        var entered=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release=new ManualResetEventSlim();
        var order=new List<int>();
        var first=work.Run(_=>{lock(order)order.Add(1);entered.TrySetResult();release.Wait();return 1;});
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var second=work.Run(_=>{lock(order)order.Add(2);return 2;});
        check(!first.IsCompleted&&!second.IsCompleted,"Audio work never overlaps a blocked endpoint operation");
        release.Set();
        check(await first==1&&await second==2&&order.SequenceEqual(new[]{1,2}),
            "Audio endpoint operations complete in serialized order");

        var invoked=0;
        using(var cancelled=new CancellationTokenSource())
        {
            cancelled.Cancel();
            try{await work.Run(_=>Interlocked.Increment(ref invoked),cancelled.Token);check(false,"Precancelled audio work is rejected");}
            catch(OperationCanceledException){check(invoked==0,"Precancelled audio work never enters CoreAudio");}
        }

        entered=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var unblock=new ManualResetEventSlim();
        var held=work.Run(_=>{entered.TrySetResult();unblock.Wait();return 3;});
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        using(var queuedCancel=new CancellationTokenSource())
        {
            var queued=work.Run(_=>Interlocked.Increment(ref invoked),queuedCancel.Token);
            queuedCancel.Cancel();
            try{await queued;check(false,"Queued audio work can be cancelled");}
            catch(OperationCanceledException){check(invoked==0,"Cancelled queued volume work never runs later");}
        }
        unblock.Set();await held;
        check(await work.Run(_=>5)==5,"A cancelled queued operation does not damage the audio serialization gate");

        entered=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var finishNativeActivation=new ManualResetEventSlim();
        using(var inFlightCancel=new CancellationTokenSource())
        {
            var delayedWrite=work.Run(ct=>
            {
                entered.TrySetResult();finishNativeActivation.Wait();
                ct.ThrowIfCancellationRequested();return Interlocked.Increment(ref invoked);
            },inFlightCancel.Token);
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            inFlightCancel.Cancel();
            try{await delayedWrite.WaitAsync(TimeSpan.FromSeconds(2));check(false,"A closed audio UI cancels its wait promptly");}
            catch(OperationCanceledException){check(true,"Cancelling the caller stops waiting for a blocked native activation");}
            var after=work.Run(_=>7);
            check(!after.IsCompleted,"Caller cancellation keeps the native operation serialized until it really exits");
            finishNativeActivation.Set();
            check(await after==7&&invoked==0,"Cancellation before the audio commit prevents a delayed volume write");
        }

        try{await work.Run<int>(_=>throw new InvalidOperationException("unavailable endpoint"));}
        catch(InvalidOperationException){}
        check(await work.Run(_=>9)==9,"An unavailable endpoint releases the gate for the next audio read");
    }
}
