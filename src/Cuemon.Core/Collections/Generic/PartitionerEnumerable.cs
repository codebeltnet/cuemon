using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace Cuemon.Collections.Generic;
/// <summary>
/// Exposes the enumerator, which supports iteration in partitions over a collection of a specified type.
/// Implements the <see cref="Disposable" />
/// Implements the <see cref="IEnumerable{T}" />
/// </summary>
/// <typeparam name="T">The type of objects to enumerate.</typeparam>
/// <seealso cref="Disposable" />
/// <seealso cref="IEnumerable{T}" />
/// <remarks>
/// Each iteration of this instance yields the next partition of the sequence, and each element of the sequence is yielded exactly once.<br/>
/// A sequence that implements <see cref="IList{T}"/> is read by index. Any other sequence is enumerated a single time, no matter the number of partitions, which makes it safe to partition a sequence that cannot be iterated more than once.<br/>
/// When a full partition has been iterated, one element is read ahead to determine the value of <see cref="HasPartitions"/>. This element is the first element of the next partition.<br/>
/// The enumerator of the sequence is disposed once the sequence has reached its end or has failed. Dispose this instance if the remaining partitions are abandoned and the sequence holds on to resources.
/// </remarks>
public class PartitionerEnumerable<T> : Disposable, IEnumerable<T>
{
    private readonly IEnumerable<T> _source;
    private readonly IList<T> _list;
    private readonly int _partitionSize;
    private IEnumerator<T> _enumerator;
    private bool _hasUnreadElement;
    private int _iteratedCount;
    private bool _endOfSequence;

    /// <summary>
    /// Initializes a new instance of the <see cref="PartitionerEnumerable{T}"/> class.
    /// </summary>
    /// <param name="source">The sequence to iterate in partitions.</param>
    /// <param name="partitionSize">The size of the partitions.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="partitionSize" /> is lower than or equal to 0.
    /// </exception>
    public PartitionerEnumerable(IEnumerable<T> source, int partitionSize = 128)
    {
        Validator.ThrowIfLowerThanOrEqual(partitionSize, 0, nameof(partitionSize));
        _source = source ?? Enumerable.Empty<T>();
        _list = _source as IList<T>;
        _partitionSize = partitionSize;
    }

    /// <summary>
    /// Gets the sequence that this instance was constructed with.
    /// </summary>
    /// <value>The sequence that this instance was constructed with.</value>
    protected IEnumerable<T> Origin => _source;

    /// <summary>
    /// Gets the number of elements per partition.
    /// </summary>
    /// <value>The number of elements per partition.</value>
    public int PartitionSize => _partitionSize;

    /// <summary>
    /// Gets the number of times the this instance was iterated.
    /// </summary>
    /// <value>The number of times the this instance was iterated.</value>
    public int IteratedCount => _iteratedCount;

    /// <summary>
    /// Gets a value indicating whether this instance has partitions remaining to be iterated.
    /// </summary>
    /// <value><c>true</c> if this instance has partitions remaining to be iterated; otherwise, <c>false</c>.</value>
    public bool HasPartitions => !_endOfSequence;

    /// <summary>
    /// Returns an enumerator that iterates through the partition of the collection.
    /// </summary>
    /// <returns>An enumerator that can be used to iterate through the partition of the collection.</returns>
    /// <exception cref="ObjectDisposedException">
    /// This instance has been disposed.
    /// </exception>
    public IEnumerator<T> GetEnumerator()
    {
        Validator.ThrowIfDisposed(Disposed, this);
        return new PartitionerEnumerator<T>(this);
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    internal bool TryRead(out T element)
    {
        if (_list == null)
        {
            if (_hasUnreadElement || MoveNext())
            {
                element = _enumerator.Current;
                _hasUnreadElement = false;
                _iteratedCount++;
                return true;
            }
        }
        else if (_iteratedCount < _list.Count && !Disposed)
        {
            element = _list[_iteratedCount];
            _endOfSequence = false;
            _iteratedCount++;
            return true;
        }
        element = default;
        return false;
    }

    internal void LookAhead() // determines if there is another partition
    {
        if (_list == null)
        {
            _hasUnreadElement = _hasUnreadElement || MoveNext();
        }
        else
        {
            _endOfSequence = Disposed || _iteratedCount >= _list.Count;
        }
    }

    private bool MoveNext()
    {
        if (_endOfSequence) { return false; }
        var hasElement = false;
        try
        {
            _enumerator ??= _source.GetEnumerator();
            hasElement = _enumerator.MoveNext();
            return hasElement;
        }
        finally
        {
            if (!hasElement) { ReleaseEnumerator(); }
        }
    }

    private void ReleaseEnumerator()
    {
        var enumerator = _enumerator;
        _enumerator = null;
        _hasUnreadElement = false;
        _endOfSequence = true;
        enumerator?.Dispose();
    }

    /// <summary>
    /// Called when this object is being disposed by either <see cref="Disposable.Dispose()" /> or <see cref="Disposable.Dispose(bool)" /> having <c>disposing</c> set to <c>true</c> and <see cref="Disposable.Disposed" /> is <c>false</c>.
    /// </summary>
    protected override void OnDisposeManagedResources()
    {
        ReleaseEnumerator();
    }
}
