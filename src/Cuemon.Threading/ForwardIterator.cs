using System;

namespace Cuemon.Threading;
internal abstract class ForwardIterator<TElement>
{
    public TElement Current { get; protected set; }

    public abstract bool Read();
}

internal sealed class ForwardIterator<TReader, TElement> : ForwardIterator<TElement>
{
    internal ForwardIterator(TReader reader, Func<bool> condition, Func<TReader, TElement> provider)
    {
        Reader = reader;
        Condition = condition;
        Provider = provider;
    }

    private TReader Reader { get; }

    private Func<bool> Condition { get; }

    private Func<TReader, TElement> Provider { get; }

    public override bool Read()
    {
        if (Condition())
        {
            Current = Provider(Reader);
            return true;
        }
        Current = default;
        return false;
    }
}
