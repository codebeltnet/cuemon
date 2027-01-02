using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace Cuemon.Resilience;
internal sealed class AsyncActionTransientWorker : AsyncTransientWorker
{
    internal AsyncActionTransientWorker(MethodInfo delegateInfo, object[] runtimeArguments, Action<AsyncTransientOperationOptions> setup) : base(delegateInfo, runtimeArguments, setup)
    {
    }

    public async Task ResilientActionAsync(Func<CancellationToken, Task> operation)
    {
        if (!Options.EnableRecovery)
        {
            await operation(Options.CancellationToken).ConfigureAwait(false);
            return;
        }

        for (var attempts = 0; ;)
        {
            Options.CancellationToken.ThrowIfCancellationRequested();
            var waitTime = Options.RetryStrategy(attempts);
            try
            {
                ResilientTry();
                await operation(Options.CancellationToken).ConfigureAwait(false);
                break;
            }
            catch (OperationCanceledException) when (Options.CancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                var sleep = waitTime;
                if (await ResilientCatchAsync(attempts, waitTime, ex, () => Task.Delay(sleep, Options.CancellationToken)).ConfigureAwait(false))
                {
                    break;
                }
                attempts++;
            }
        }
        ResilientThrower();
    }
}
