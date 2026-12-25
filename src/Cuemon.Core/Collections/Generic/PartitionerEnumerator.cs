using System;
using System.Collections;
using System.Collections.Generic;

namespace Cuemon.Collections.Generic;
internal sealed class PartitionerEnumerator<T> : IEnumerator<T>
{
    private readonly PartitionerEnumerable<T> _partitioner;
    private int _remaining;
    private bool _completed;
    private T _current;

    public PartitionerEnumerator(PartitionerEnumerable<T> partitioner)
    {
        _partitioner = partitioner;
        _remaining = partitioner.PartitionSize;
    }

    public T Current => _current;

    object IEnumerator.Current => _current;

    public bool MoveNext()
    {
        if (_remaining > 0 && _partitioner.TryRead(out _current))
        {
            _remaining--;
            return true;
        }
        if (!_completed) { _partitioner.LookAhead(); }
        Dispose();
        return false;
    }

    public void Reset()
    {
        throw new NotSupportedException();
    }

    public void Dispose() // the enumerator of the source is owned by the partitioner, as it is shared by all partitions
    {
        _completed = true;
        _remaining = 0;
        _current = default;
    }
}
