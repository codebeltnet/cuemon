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
/// A sequence that implements <see cref="IList{T}"/> is read by index and can change between partitions. Any other sequence is enumerated a single time, no matter the number of partitions, which makes it safe to partition a sequence that cannot be iterated more than once.<br/>
/// An iteration never reads beyond its own partition. Enumerators obtained from this instance share the position in the sequence; disposing one of them does not affect the remaining partitions. This class is not thread-safe.<br/>
/// The enumerator of the sequence is disposed once the sequence is known to have reached its end or has failed. Until then it remains open between partitions, including any lock or resource held by the sequence. Dispose this instance if the remaining partitions are abandoned and the sequence holds on to resources.
/// </remarks>
public class PartitionerEnumerable<T> : Disposable, IEnumerable<T>
{
    private readonly IEnumerable<T> _source;
    private readonly IList<T> _list;
    private readonly int _partitionSize;
    private IEnumerator<T> _enumerator;
    private bool _hasUnreadElement;
    private int _iteratedCount;
    private bool _hasIterated;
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
    /// <remarks>
    /// The value is always <c>true</c> until the first iteration, also when the sequence is empty.<br/>
    /// Hereafter, a sequence that does not implement <see cref="IList{T}"/> has to be read one element ahead to determine the value. This can block or throw when the sequence does. The element is retained as the first element of the next partition.
    /// </remarks>
    public bool HasPartitions => !_endOfSequence && (!_hasIterated || HasUnreadElement());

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
        _hasIterated = true;
        if (!HasUnreadElement())
        {
            element = default;
            return false;
        }
        element = _list == null ? ReadCurrent() : _list[_iteratedCount];
        _hasUnreadElement = false;
        _iteratedCount++;
        return true;
    }

    private T ReadCurrent()
    {
        try
        {
            return _enumerator.Current;
        }
        catch
        {
            ReleaseEnumerator();
            throw;
        }
    }

    private bool HasUnreadElement()
    {
        if (_endOfSequence) { return false; }
        if (_list != null) { return _iteratedCount < _list.Count; }
        if (_hasUnreadElement) { return true; }
        try
        {
            _enumerator ??= _source.GetEnumerator();
            _hasUnreadElement = _enumerator.MoveNext();
        }
        finally
        {
            if (!_hasUnreadElement) { ReleaseEnumerator(); }
        }
        return _hasUnreadElement;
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
