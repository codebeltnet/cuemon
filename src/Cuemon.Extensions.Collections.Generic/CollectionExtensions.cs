using System;
using System.Collections.Generic;
using Cuemon.Collections.Generic;

namespace Cuemon.Extensions.Collections.Generic;
/// <summary>
/// Extension methods for the <see cref="ICollection{T}"/> interface.
/// </summary>
public static class CollectionExtensions
{
    /// <summary>
    /// Extends the specified <paramref name="collection"/> to support iterating in partitions.
    /// </summary>
    /// <typeparam name="T">The type of elements in the <paramref name="collection"/>.</typeparam>
    /// <param name="collection">The <see cref="ICollection{T}"/> to extend.</param>
    /// <param name="setup">The <see cref="PartitionerOptions"/> which may be configured.</param>
    /// <returns>An instance of <see cref="PartitionerCollection{T}"/>.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="collection"/> cannot be null.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="setup"/> failed to configure an instance of <see cref="PartitionerOptions"/> in a valid state.
    /// </exception>
    /// <remarks>
    /// Iterate the returned sequence for as long as <see cref="PartitionerEnumerable{T}.HasPartitions"/> is <c>true</c>. A single iteration, e.g., by means of <c>ToList</c>, provides the first partition only.<br/>
    /// Set <see cref="PartitionerOptions.PartitionLifetime"/> to <see cref="PartitionerLifetime.Scoped"/> for a <paramref name="collection"/> that can only be read once, and dispose the returned sequence if the remaining partitions are abandoned.
    /// </remarks>
    public static PartitionerCollection<T> ToPartitioner<T>(this ICollection<T> collection, Action<PartitionerOptions> setup = null)
    {
        Validator.ThrowIfNull(collection);
        return new PartitionerCollection<T>(collection, setup);
    }

    /// <summary>
    /// Extends the specified <paramref name="collection"/> to support iterating in partitions of the specified <paramref name="partitionSize"/> that uses <see cref="PartitionerLifetime.Transient"/>.
    /// </summary>
    /// <typeparam name="T">The type of elements in the <paramref name="collection"/>.</typeparam>
    /// <param name="collection">The <see cref="ICollection{T}"/> to extend.</param>
    /// <param name="partitionSize">The size of the partitions.</param>
    /// <returns>An instance of <see cref="PartitionerCollection{T}"/>.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="collection"/> cannot be null.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="partitionSize" /> is lower than or equal to 0.
    /// </exception>
    [Obsolete("Use the overload accepting Action<PartitionerOptions> and configure the PartitionSize property instead.")]
    public static PartitionerCollection<T> ToPartitioner<T>(this ICollection<T> collection, int partitionSize)
    {
        Validator.ThrowIfNull(collection);
        Validator.ThrowIfLowerThanOrEqual(partitionSize, 0, nameof(partitionSize));
        return new PartitionerCollection<T>(collection, EnumerableExtensions.FromPartitionSize(partitionSize));
    }

    /// <summary>
    /// Adds the elements of the specified <paramref name="source"/> to the <paramref name="collection"/>.
    /// </summary>
    /// <typeparam name="T">The type of elements in the <see cref="ICollection{T}"/>.</typeparam>
    /// <param name="collection">The <see cref="ICollection{T}"/> to extend.</param>
    /// <param name="source">The sequence of elements that should be added to <paramref name="collection"/>.</param>
    public static void AddRange<T>(this ICollection<T> collection, params T[] source)
    {
        AddRange(collection, (IEnumerable<T>)source);
    }

    /// <summary>
    /// Adds the elements of the specified <paramref name="source"/> to the <paramref name="collection"/>.
    /// </summary>
    /// <typeparam name="T">The type of elements in the <see cref="ICollection{T}"/>.</typeparam>
    /// <param name="collection">The <see cref="ICollection{T}"/> to extend.</param>
    /// <param name="source">The sequence of elements that should be added to <paramref name="collection"/>.</param>
    public static void AddRange<T>(this ICollection<T> collection, IEnumerable<T> source)
    {
        Validator.ThrowIfNull(collection);
        Validator.ThrowIfNull(source);
        if (collection is List<T> list)
        {
            list.AddRange(source);
            return;
        }
        foreach (var item in source) { collection.Add(item); }
    }
}
