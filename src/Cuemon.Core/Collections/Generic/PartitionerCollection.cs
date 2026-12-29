using System;
using System.Collections.Generic;

namespace Cuemon.Collections.Generic;
/// <summary>
/// Represents a generic and read-only collection that is iterated in partitions.
/// Implements the <see cref="PartitionerEnumerable{T}" />
/// Implements the <see cref="IReadOnlyCollection{T}" />
/// </summary>
/// <typeparam name="T">The type of elements in the collection.</typeparam>
/// <seealso cref="PartitionerEnumerable{T}" />
/// <seealso cref="IReadOnlyCollection{T}" />
/// <seealso cref="PartitionerOptions" />
/// <remarks><see cref="Count"/> is read when this instance is constructed. <see cref="Remaining"/> and <see cref="PartitionsCount"/> are calculated from that number and do not reflect elements that are later added to, or removed from, the collection.</remarks>
public class PartitionerCollection<T> : PartitionerEnumerable<T>, IReadOnlyCollection<T>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PartitionerCollection{T}"/> class.
    /// </summary>
    /// <param name="source">The collection to iterate in partitions.</param>
    /// <param name="setup">The <see cref="PartitionerOptions"/> which may be configured.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="source"/> cannot be null.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="setup"/> failed to configure an instance of <see cref="PartitionerOptions"/> in a valid state.
    /// </exception>
    public PartitionerCollection(ICollection<T> source, Action<PartitionerOptions> setup = null) : base(ValidateSource(source), setup)
    {
        Count = source.Count;
    }

    private static ICollection<T> ValidateSource(ICollection<T> source)
    {
        Validator.ThrowIfNull(source);
        return source;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PartitionerCollection{T}"/> class that uses <see cref="PartitionerLifetime.Transient"/>.
    /// </summary>
    /// <param name="source">The collection to iterate in partitions.</param>
    /// <param name="partitionSize">The size of the partitions.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="partitionSize" /> is lower than or equal to 0.
    /// </exception>
    [Obsolete("Use the constructor accepting Action<PartitionerOptions> and configure the PartitionSize property instead.")]
    public PartitionerCollection(ICollection<T> source, int partitionSize) : base(source, PartitionerOptions.FromPartitionSize(partitionSize))
    {
        Count = source.Count;
    }

    /// <summary>
    /// Gets the total number of elements in the sequence before partitioning is applied.
    /// </summary>
    /// <value>The total number of elements in the sequence before partitioning is applied.</value>
    public int Count { get; }

    /// <summary>
    /// Gets the number of elements remaining in the partitioned sequence.
    /// </summary>
    /// <value>The number of elements remaining in the partitioned sequence.</value>
    public int Remaining => (Count - IteratedCount);

    /// <summary>
    /// Gets the total amount of partitions for the elements in this sequence.
    /// </summary>
    /// <value>The total amount of partitions for the elements in this sequence.</value>
    public int PartitionsCount => Count / PartitionSize + (Count % PartitionSize == 0 ? 0 : 1);
}
