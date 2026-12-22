using System;
using System.Threading.Tasks;

namespace Cuemon.Threading;
internal abstract class AsyncForwardIterator<TElement>
{
    public TElement Current { get; protected set; }

    public abstract Task<bool> ReadAsync();
}

internal sealed class AsyncForwardIterator<TReader, TElement> : AsyncForwardIterator<TElement>
{
    internal AsyncForwardIterator(TReader reader, Func<Task<bool>> condition, Func<TReader, TElement> provider)
    {
        Reader = reader;
        ConditionAsync = condition;
        Provider = provider;
    }

    private TReader Reader { get; }

    private Func<Task<bool>> ConditionAsync { get; }

    private Func<TReader, TElement> Provider { get; }

    public override async Task<bool> ReadAsync()
    {
        if (await ConditionAsync().ConfigureAwait(false))
        {
            Current = Provider(Reader);
            return true;
        }
        Current = default;
        return false;
    }
}
