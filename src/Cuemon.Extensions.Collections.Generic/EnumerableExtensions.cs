using System;
using System.Collections.Generic;
using System.Linq;
using Cuemon.Collections.Generic;

namespace Cuemon.Extensions.Collections.Generic;
/// <summary>
/// Extension methods for the <see cref="IEnumerable{T}"/> interface.
/// </summary>
public static class EnumerableExtensions
{
    /// <summary>
    /// Returns a chunked <see cref="IEnumerable{T}"/> sequence with a maximum of <see cref="PartitionerOptions.PartitionSize"/> elements per chunk.
    /// </summary>
    /// <typeparam name="T">The type of the elements of <paramref name="source" />.</typeparam>
    /// <param name="source">An <see cref="IEnumerable{T}" /> to extend.</param>
    /// <param name="setup">The <see cref="PartitionerOptions"/> which may be configured.</param>
    /// <returns>A <see cref="PartitionerEnumerable{T}" /> that, each time it is iterated, provides the next elements from the <paramref name="source" /> sequence; never more than <see cref="PartitionerOptions.PartitionSize"/>.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="source"/> cannot be null.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="setup"/> failed to configure an instance of <see cref="PartitionerOptions"/> in a valid state.
    /// </exception>
    /// <remarks>
    /// Iterate the returned sequence for as long as <see cref="PartitionerEnumerable{T}.HasPartitions"/> is <c>true</c>. A single iteration, e.g., by means of <c>ToList</c>, provides the first chunk only.<br/>
    /// With <see cref="PartitionerLifetime.Transient"/>, the <paramref name="source"/> is enumerated once per chunk and is released when the iteration of the chunk ends. It must provide the same elements each time; elements are lost if reading consumes it, e.g., a queue that is emptied.<br/>
    /// Set <see cref="PartitionerOptions.PartitionLifetime"/> to <see cref="PartitionerLifetime.Scoped"/> for a <paramref name="source"/> that can only be read once, and dispose the returned sequence if the remaining chunks are abandoned.<br/>
    /// This is not equivalent to the method of the same name from <c>System.Linq</c> (.NET 6 and later), which returns a sequence of arrays. In contrast, this method provides the elements of a chunk one at a time without buffering them. Both namespaces can be imported when this method is called without arguments or with a <paramref name="setup"/>.
    /// </remarks>
    public static PartitionerEnumerable<T> Chunk<T>(this IEnumerable<T> source, Action<PartitionerOptions> setup = null)
    {
        Validator.ThrowIfNull(source);
        return new PartitionerEnumerable<T>(source, setup);
    }

    /// <summary>
    /// Returns a chunked <see cref="IEnumerable{T}"/> sequence with a maximum of the specified <paramref name="size"/> that uses <see cref="PartitionerLifetime.Transient"/>.
    /// </summary>
    /// <typeparam name="T">The type of the elements of <paramref name="source" />.</typeparam>
    /// <param name="source">An <see cref="IEnumerable{T}" /> to extend.</param>
    /// <param name="size">The amount of elements to process at a time.</param>
    /// <returns>A <see cref="PartitionerEnumerable{T}" /> that, each time it is iterated, provides the next elements from the <paramref name="source" /> sequence; never more than the specified <paramref name="size" />.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="source"/> cannot be null.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="size"/> is lower than or equal to 0.
    /// </exception>
    /// <remarks>When <c>System.Linq</c> is also imported (.NET 6 and later), a call to this method as an extension is ambiguous to the compiler; the overload accepting <see cref="PartitionerOptions"/> does not have this limitation.</remarks>
    [Obsolete("Use the overload accepting Action<PartitionerOptions> and configure the PartitionSize property instead.")]
    public static PartitionerEnumerable<T> Chunk<T>(this IEnumerable<T> source, int size)
    {
        Validator.ThrowIfNull(source);
        Validator.ThrowIfLowerThanOrEqual(size, 0, nameof(size));
        return new PartitionerEnumerable<T>(source, FromPartitionSize(size));
    }

    /// <summary>
    /// Shuffles the specified <paramref name="source"/> like a deck of cards.
    /// </summary>
    /// <param name="source">An <see cref="IEnumerable{T}" /> to extend.</param>
    /// <returns>A sequence of <typeparamref name="T"/> with the shuffled <paramref name="source"/>.</returns>
    /// <remarks>Fisher–Yates shuffle: https://en.wikipedia.org/wiki/Fisher–Yates_shuffle</remarks>
    public static IEnumerable<T> Shuffle<T>(this IEnumerable<T> source)
    {
        return source.Shuffle(Generate.RandomNumber);
    }

    /// <summary>
    /// Shuffles the specified <paramref name="source"/> like a deck of cards.
    /// </summary>
    /// <param name="source">An <see cref="IEnumerable{T}" /> to extend.</param>
    /// <param name="randomizer">The function delegate that will handle the randomization of <paramref name="source"/>.</param>
    /// <returns>A sequence of <typeparamref name="T"/> with the shuffled <paramref name="source"/>.</returns>
    /// <remarks>Fisher–Yates shuffle: https://en.wikipedia.org/wiki/Fisher–Yates_shuffle</remarks>
    public static IEnumerable<T> Shuffle<T>(this IEnumerable<T> source, Func<int, int, int> randomizer)
    {
        Validator.ThrowIfNull(source);
        Validator.ThrowIfNull(randomizer);
        var buffer = source.ToArray();
        var length = buffer.Length;
        while (length > 0)
        {
            length--;
            var random = randomizer(0, length + 1);
            var shuffled = buffer[random];
            yield return shuffled;
            buffer[random] = buffer[length];
        }
    }

    /// <summary>
    /// Returns ascending sorted elements from a sequence by using the default comparer to compare values.
    /// </summary>
    /// <typeparam name="T">The type of the elements of <paramref name="source"/>.</typeparam>
    /// <param name="source">An <see cref="IEnumerable{T}" /> to extend.</param>
    /// <returns>An <see cref="IEnumerable{T}"/> that contains ascending sorted elements from the source sequence.</returns>
    public static IEnumerable<T> OrderAscending<T>(this IEnumerable<T> source)
    {
        return source.OrderAscending(Comparer<T>.Default);
    }

    /// <summary>
    /// Returns ascending sorted elements from a sequence by using a specified <see cref="IComparer{T}"/> to compare values.
    /// </summary>
    /// <typeparam name="T">The type of the elements of <paramref name="source"/>.</typeparam>
    /// <param name="source">An <see cref="IEnumerable{T}" /> to extend.</param>
    /// <param name="comparer">An <see cref="IComparer{T}"/> to compare values.</param>
    /// <returns>An <see cref="IEnumerable{T}"/> that contains ascending sorted elements from the source sequence.</returns>
    public static IEnumerable<T> OrderAscending<T>(this IEnumerable<T> source, IComparer<T> comparer)
    {
        Validator.ThrowIfNull(source);
        Validator.ThrowIfNull(comparer);
        return source.OrderBy(t => t, comparer);
    }

    /// <summary>
    /// Returns descending sorted elements from a sequence by using the default comparer to compare values.
    /// </summary>
    /// <typeparam name="T">The type of the elements of <paramref name="source"/>.</typeparam>
    /// <param name="source">An <see cref="IEnumerable{T}" /> to extend.</param>
    /// <returns>An <see cref="IEnumerable{T}"/> that contains descending sorted elements from the source sequence.</returns>
    public static IEnumerable<T> OrderDescending<T>(this IEnumerable<T> source)
    {
        return source.OrderDescending(Comparer<T>.Default);
    }

    /// <summary>
    /// Returns descending sorted elements from a sequence by using a specified <see cref="IComparer{T}"/> to compare values.
    /// </summary>
    /// <typeparam name="T">The type of the elements of <paramref name="source"/>.</typeparam>
    /// <param name="source">An <see cref="IEnumerable{T}" /> to extend.</param>
    /// <param name="comparer">An <see cref="IComparer{T}"/> to compare values.</param>
    /// <returns>An <see cref="IEnumerable{T}"/> that contains descending sorted elements from the source sequence.</returns>
    public static IEnumerable<T> OrderDescending<T>(this IEnumerable<T> source, IComparer<T> comparer)
    {
        Validator.ThrowIfNull(source);
        Validator.ThrowIfNull(comparer);
        return source.OrderByDescending(t => t, comparer);
    }

    /// <summary>
    /// Returns a random element of a sequence of elements, or a default value if no element is found.
    /// </summary>
    /// <typeparam name="T">The type of the elements of <paramref name="source"/>.</typeparam>
    /// <param name="source">An <see cref="IEnumerable{T}" /> to extend.</param>
    /// <returns><c>default</c> if <paramref name="source"/> is empty; otherwise, a random element of <paramref name="source"/>.</returns>
    public static T RandomOrDefault<T>(this IEnumerable<T> source)
    {
        Validator.ThrowIfNull(source);
        var collection = source as ICollection<T> ?? new List<T>(source);
        return collection.Count == 0 ? default : collection.ElementAt(Generate.RandomNumber(collection.Count));
    }

    /// <summary>
    /// Returns an <see cref="IEnumerable{T}"/> sequence with the specified <paramref name="value"/> as the only element.
    /// </summary>
    /// <typeparam name="T">The type of the element of <see cref="IEnumerable{T}"/>.</typeparam>
    /// <param name="value">The <typeparamref name="T"/> to extend.</param>
    /// <returns>An <see cref="IEnumerable{T}"/> sequence with the specified <paramref name="value"/> as the only element.</returns>
    public static IEnumerable<T> Yield<T>(this T value)
    {
        return Arguments.Yield(value);
    }

    /// <summary>
    /// Creates a <see cref="Dictionary{TKey,TValue}"/> from the specified <paramref name="source"/> sequence.
    /// </summary>
    /// <typeparam name="TKey">The type of keys in the <paramref name="source"/>.</typeparam>
    /// <typeparam name="TValue">The type of values in the <paramref name="source"/>.</typeparam>
    /// <param name="source">An <see cref="IEnumerable{T}" /> to extend.</param>
    /// <returns>A <see cref="Dictionary{TKey,TValue}"/> that is equivalent to the specified <paramref name="source"/> sequence.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="source"/> is null.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="source"/> contains at least one <see cref="KeyValuePair{TKey,TValue}"/> that produces duplicate keys for two elements.
    /// </exception>
    public static IDictionary<TKey, TValue> ToDictionary<TKey, TValue>(this IEnumerable<KeyValuePair<TKey, TValue>> source)
    {
        return ToDictionary(source, EqualityComparer<TKey>.Default);
    }

    /// <summary>
    /// Creates a <see cref="Dictionary{TKey,TValue}"/> from the specified <paramref name="source"/> sequence.
    /// </summary>
    /// <typeparam name="TKey">The type of keys in the <paramref name="source"/>.</typeparam>
    /// <typeparam name="TValue">The type of values in the <paramref name="source"/>.</typeparam>
    /// <param name="source">An <see cref="IEnumerable{T}" /> to extend.</param>
    /// <param name="comparer">The <see cref="IEqualityComparer{T}"/> implementation to use when comparing keys.</param>
    /// <returns>A <see cref="Dictionary{TKey,TValue}"/> that is equivalent to the specified <paramref name="source"/> sequence.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="source"/> is null - or - <paramref name="comparer"/> is null.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="source"/> contains at least one <see cref="KeyValuePair{TKey,TValue}"/> that produces duplicate keys for two elements.
    /// </exception>
    public static IDictionary<TKey, TValue> ToDictionary<TKey, TValue>(this IEnumerable<KeyValuePair<TKey, TValue>> source, IEqualityComparer<TKey> comparer)
    {
        Validator.ThrowIfNull(source);
        Validator.ThrowIfNull(comparer);

        var result = new Dictionary<TKey, TValue>(comparer);
        foreach (var item in source)
        {
            result.Add(item.Key, item.Value);
        }
        return result;
    }

    /// <summary>
    /// Extends the specified <paramref name="source"/> to support iterating in partitions.
    /// </summary>
    /// <typeparam name="T">The type of elements in the <paramref name="source"/>.</typeparam>
    /// <param name="source">The <see cref="IEnumerable{T}"/> to extend.</param>
    /// <param name="setup">The <see cref="PartitionerOptions"/> which may be configured.</param>
    /// <returns>An instance of <see cref="PartitionerEnumerable{T}"/>.</returns>
    /// <exception cref="ArgumentException">
    /// <paramref name="setup"/> failed to configure an instance of <see cref="PartitionerOptions"/> in a valid state.
    /// </exception>
    /// <remarks>
    /// Iterate the returned sequence for as long as <see cref="PartitionerEnumerable{T}.HasPartitions"/> is <c>true</c>. A single iteration, e.g., by means of <c>ToList</c>, provides the first partition only. If <paramref name="source"/> is <c>null</c>, it is treated as an empty sequence.<br/>
    /// Set <see cref="PartitionerOptions.PartitionLifetime"/> to <see cref="PartitionerLifetime.Scoped"/> for a <paramref name="source"/> that can only be read once, and dispose the returned sequence if the remaining partitions are abandoned.
    /// </remarks>
    public static PartitionerEnumerable<T> ToPartitioner<T>(this IEnumerable<T> source, Action<PartitionerOptions> setup = null)
    {
        return new PartitionerEnumerable<T>(source, setup);
    }

    /// <summary>
    /// Extends the specified <paramref name="source"/> to support iterating in partitions of the specified <paramref name="partitionSize"/> that uses <see cref="PartitionerLifetime.Transient"/>.
    /// </summary>
    /// <typeparam name="T">The type of elements in the <paramref name="source"/>.</typeparam>
    /// <param name="source">The <see cref="IEnumerable{T}"/> to extend.</param>
    /// <param name="partitionSize">The size of the partitions.</param>
    /// <returns>An instance of <see cref="PartitionerEnumerable{T}"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="partitionSize" /> is lower than or equal to 0.
    /// </exception>
    [Obsolete("Use the overload accepting Action<PartitionerOptions> and configure the PartitionSize property instead.")]
    public static PartitionerEnumerable<T> ToPartitioner<T>(this IEnumerable<T> source, int partitionSize)
    {
        Validator.ThrowIfLowerThanOrEqual(partitionSize, 0, nameof(partitionSize));
        return new PartitionerEnumerable<T>(source, FromPartitionSize(partitionSize));
    }

    /// <summary>
    /// Converts the specified <paramref name="source"/> to a generic and read-only pagination sequence.
    /// </summary>
    /// <typeparam name="T">The type of elements in the collection.</typeparam>
    /// <param name="source">An <see cref="IEnumerable{T}" /> to extend.</param>
    /// <param name="totalElementCounter">The total element counter.</param>
    /// <param name="setup">The <see cref="PaginationOptions"/> which may be configured.</param>
    /// <returns>An instance of <see cref="PaginationEnumerable{T}"/>.</returns>
    public static PaginationEnumerable<T> ToPagination<T>(this IEnumerable<T> source, Func<int> totalElementCounter, Action<PaginationOptions> setup = null)
    {
        return new PaginationEnumerable<T>(source, totalElementCounter, setup);
    }

    /// <summary>
    /// Converts the specified <paramref name="source"/> to an eagerly materialized generic and read-only pagination list.
    /// </summary>
    /// <typeparam name="T">The type of elements in the collection.</typeparam>
    /// <param name="source">An <see cref="IEnumerable{T}" /> to extend.</param>
    /// <param name="totalElementCounter">The total element counter.</param>
    /// <param name="setup">The <see cref="PaginationOptions"/> which may be configured.</param>
    /// <returns>An instance of <see cref="PaginationList{T}"/>.</returns>
    public static PaginationList<T> ToPaginationList<T>(this IEnumerable<T> source, Func<int> totalElementCounter, Action<PaginationOptions> setup = null)
    {
        return new PaginationList<T>(source, totalElementCounter, setup);
    }

    internal static Action<PartitionerOptions> FromPartitionSize(int partitionSize) // the contract of the overloads that accept a size: unaffected by the application-wide defaults
    {
        return o =>
        {
            o.PartitionSize = partitionSize;
            o.PartitionLifetime = PartitionerLifetime.Transient;
        };
    }
}
