using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;

namespace Cuemon.Collections.Generic;
/// <summary>
/// Exposes the enumerator, which supports iteration in partitions over a collection of a specified type.
/// Implements the <see cref="Disposable" />
/// Implements the <see cref="IEnumerable{T}" />
/// </summary>
/// <typeparam name="T">The type of objects to enumerate.</typeparam>
/// <seealso cref="Disposable" />
/// <seealso cref="IEnumerable{T}" />
/// <seealso cref="PartitionerOptions" />
/// <remarks>
/// Each iteration of this instance provides the next partition of the sequence. Iterate for as long as <see cref="HasPartitions"/> is <c>true</c>.<br/>
/// How the sequence is read, and when its resources are released, is determined by <see cref="PartitionLifetime"/>:
/// <list type="bullet">
///     <item><description><see cref="PartitionerLifetime.Transient"/> enumerates the sequence once per partition and releases it when the iteration of the partition ends. The sequence must provide the same elements each time; its side effects are repeated.</description></item>
///     <item><description><see cref="PartitionerLifetime.Scoped"/> enumerates the sequence a single time and keeps it open between partitions, including any lock or resource it holds. Dispose this instance if the remaining partitions are abandoned.</description></item>
/// </list>
/// The state of an iteration is described by three properties that answer different questions:
/// <list type="table">
///     <listheader>
///         <term>Property</term>
///         <description>Question</description>
///     </listheader>
///     <item>
///         <term><see cref="HasPartitions"/></term>
///         <description>Should the iteration continue? Controls a loop, and may read one element ahead.</description>
///     </item>
///     <item>
///         <term><see cref="IsCompleted"/></term>
///         <description>Was the end of the sequence found? Reports the outcome, and never touches the sequence.</description>
///     </item>
///     <item>
///         <term><see cref="Disposable.Disposed"/></term>
///         <description>Was this instance disposed? Says nothing about how far the iteration came.</description>
///     </item>
/// </list>
/// Enumerators obtained from this instance share the position in the sequence. A failure of the sequence never affects the elements before it; if it occurs right after a full partition, it surfaces when more is asked for. This class is not thread-safe.
/// </remarks>
public class PartitionerEnumerable<T> : Disposable, IEnumerable<T>
{
    private readonly IEnumerable<T> _source;
    private readonly IList<T> _list;
    private readonly IEnumerator<T> _reader;
    private bool _hasUnreadElement;
    private bool _hasIterated;
    private ExceptionDispatchInfo _failure;

    /// <summary>
    /// Initializes a new instance of the <see cref="PartitionerEnumerable{T}"/> class.
    /// </summary>
    /// <param name="source">The sequence to iterate in partitions.</param>
    /// <param name="setup">The <see cref="PartitionerOptions"/> which may be configured.</param>
    /// <exception cref="ArgumentException">
    /// <paramref name="setup"/> failed to configure an instance of <see cref="PartitionerOptions"/> in a valid state.
    /// </exception>
    public PartitionerEnumerable(IEnumerable<T> source, Action<PartitionerOptions> setup = null)
    {
        Validator.ThrowIfInvalidConfigurator(setup, out var options);
        PartitionSize = options.PartitionSize;
        PartitionLifetime = options.PartitionLifetime;
        _source = source ?? Enumerable.Empty<T>();
        if (PartitionLifetime == PartitionerLifetime.Scoped)
        {
            _list = _source as IList<T>;
            if (_list == null) { _reader = ReadSource(); }
        }
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PartitionerEnumerable{T}"/> class that uses <see cref="PartitionerLifetime.Transient"/>.
    /// </summary>
    /// <param name="source">The sequence to iterate in partitions.</param>
    /// <param name="partitionSize">The size of the partitions.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="partitionSize" /> is lower than or equal to 0.
    /// </exception>
    [Obsolete("Use the constructor accepting Action<PartitionerOptions> and configure the PartitionSize property instead.")]
    public PartitionerEnumerable(IEnumerable<T> source, int partitionSize) : this(source, PartitionerOptions.FromPartitionSize(partitionSize))
    {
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
    public int PartitionSize { get; }

    /// <summary>
    /// Gets the lifetime that was selected when this instance was constructed.
    /// </summary>
    /// <value>The lifetime of the enumeration of the sequence.</value>
    public PartitionerLifetime PartitionLifetime { get; }

    /// <summary>
    /// Gets the number of elements that this instance has provided.
    /// </summary>
    /// <value>The number of elements that this instance has provided.</value>
    /// <remarks>An element that was read ahead, or that could not be retrieved, is not included.</remarks>
    public int IteratedCount { get; private set; }

    /// <summary>
    /// Gets the one-based number of the partition that the most recently provided element belongs to.
    /// </summary>
    /// <value>The one-based number of the partition that the most recently provided element belongs to; <c>0</c> if no element has been provided.</value>
    /// <remarks>The number is calculated from <see cref="IteratedCount"/> and <see cref="PartitionSize"/>, and is not affected by how many times this instance was iterated. When an iteration is stopped early, the next one provides a full partition from that point, and can thereby include elements from two of the partitions that are numbered here.</remarks>
    public int CurrentPartition => IteratedCount == 0 ? 0 : (IteratedCount - 1) / PartitionSize + 1;

    /// <summary>
    /// Gets a value indicating whether the end of the sequence has been found.
    /// </summary>
    /// <value><c>true</c> if the end of the sequence has been found; otherwise, <c>false</c>.</value>
    /// <remarks>
    /// Use this property to tell a completed iteration from one that was abandoned or failed, and <see cref="HasPartitions"/> to control the iteration. This property reports what has been observed: it never reads the sequence and never throws.
    /// <list type="bullet">
    ///     <item><description>The value is <c>false</c> until the end is found, also when the sequence is empty. All elements can be provided before that: with <see cref="PartitionerLifetime.Scoped"/>, a full last partition does not reveal the end, but the next use of <see cref="HasPartitions"/> does. The same applies to <see cref="PartitionerLifetime.Transient"/> when the iteration is stopped at the last element of a partition, in which case the next iteration finds the end.</description></item>
    ///     <item><description>Neither disposing this instance nor a failure of the sequence changes the value to <c>true</c>, and disposing this instance does not change it back to <c>false</c>.</description></item>
    ///     <item><description>The value changes back to <c>false</c> if the iteration is resumed and elements that were added to the sequence are found.</description></item>
    /// </list>
    /// </remarks>
    public bool IsCompleted { get; private set; }

    /// <summary>
    /// Gets a value indicating whether this instance has partitions remaining to be iterated.
    /// </summary>
    /// <value><c>true</c> if this instance has partitions remaining to be iterated; otherwise, <c>false</c>.</value>
    /// <remarks>
    /// The value is always <c>true</c> until the first iteration, also when the sequence is empty, and always <c>false</c> when this instance is disposed.<br/>
    /// With <see cref="PartitionerLifetime.Transient"/>, the value is determined by the iteration of a partition, which reads one element ahead when it is iterated to its end; reading this property never touches the sequence. If an iteration is stopped at the last element of a partition, e.g., by <c>break</c> or <c>Take</c>, the end is not detected and one empty partition can follow.<br/>
    /// With <see cref="PartitionerLifetime.Scoped"/>, a sequence that does not implement <see cref="IList{T}"/> is read one element ahead by this property. This can block or throw when the sequence does. The element is retained as the first element of the next partition.<br/>
    /// A value of <c>false</c> does not tell why there are no more partitions; see <see cref="IsCompleted"/>.
    /// </remarks>
    public bool HasPartitions
    {
        get
        {
            if (Disposed) { return false; }
            if (PartitionLifetime == PartitionerLifetime.Transient) { return !IsCompleted; }
            return !_hasIterated || HasUnreadElement();
        }
    }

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
        return PartitionLifetime == PartitionerLifetime.Scoped ? ReadScopedPartition() : ReadTransientPartition();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    private IEnumerator<T> ReadTransientPartition() // owns an enumerator of the sequence for the duration of one partition
    {
        if (Disposed) { yield break; }
        SurfaceFailure();
        var position = IteratedCount;
        var remaining = PartitionSize;
        using (var enumerator = _source.Skip(position).GetEnumerator())
        {
            while (remaining > 0)
            {
                if (!TryAdvance(enumerator, position)) { yield break; }
                position++;
                if (position <= IteratedCount) { continue; } // already provided by another enumerator of this instance
                var element = enumerator.Current;
                remaining--;
                IteratedCount++;
                yield return element;
            }
            if (position == IteratedCount) { LookAhead(enumerator, position); }
        }
    }

    private bool TryAdvance(IEnumerator<T> enumerator, int position)
    {
        if (Disposed) { return false; }
        var isNext = position == IteratedCount; // otherwise another enumerator came further, and this one has nothing to tell about the end
        if (isNext) // whatever is found now replaces what was known about the next element
        {
            _failure = null;
            IsCompleted = false;
        }
        if (enumerator.MoveNext()) { return true; }
        if (isNext) { IsCompleted = true; }
        return false;
    }

    private void LookAhead(IEnumerator<T> enumerator, int position) // the only way to know the end of the sequence without having to enumerate it again
    {
        try
        {
            TryAdvance(enumerator, position);
        }
        catch (Exception e)
        {
            _failure = ExceptionDispatchInfo.Capture(e); // belongs to the next partition
        }
    }

    private void SurfaceFailure()
    {
        var failure = _failure;
        _failure = null;
        failure?.Throw();
    }

    private IEnumerator<T> ReadScopedPartition()
    {
        for (var i = 0; i < PartitionSize && TryRead(out var element); i++) { yield return element; }
    }

    private IEnumerator<T> ReadSource() // owns the enumerator of the sequence: disposed at the end, on failure and by Dispose
    {
        foreach (var element in _source) { yield return element; }
        IsCompleted = true; // not reached on failure or by Dispose
    }

    private bool TryRead(out T element)
    {
        _hasIterated = true;
        if (!HasUnreadElement())
        {
            element = default;
            return false;
        }
        element = _list == null ? _reader.Current : _list[IteratedCount];
        _hasUnreadElement = false;
        IteratedCount++;
        return true;
    }

    private bool HasUnreadElement()
    {
        if (Disposed) { return false; }
        if (_list != null)
        {
            IsCompleted = IteratedCount >= _list.Count;
            return !IsCompleted;
        }
        if (!_hasUnreadElement) { _hasUnreadElement = _reader.MoveNext(); }
        return _hasUnreadElement;
    }

    /// <summary>
    /// Called when this object is being disposed by either <see cref="Disposable.Dispose()" /> or <see cref="Disposable.Dispose(bool)" /> having <c>disposing</c> set to <c>true</c> and <see cref="Disposable.Disposed" /> is <c>false</c>.
    /// </summary>
    protected override void OnDisposeManagedResources()
    {
        _reader?.Dispose();
    }
}
