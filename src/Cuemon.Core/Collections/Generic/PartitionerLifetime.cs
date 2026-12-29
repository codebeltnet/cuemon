namespace Cuemon.Collections.Generic;
/// <summary>
/// Specifies for how long a partitioner keeps the enumeration of its source, and thereby the resources of the source, alive.
/// </summary>
/// <remarks>
/// Both lifetimes provide the same partitions for a stable sequence, e.g., a collection that is not modified. They differ in what they require from the sequence, and in when its resources are released:
/// <list type="table">
///     <listheader>
///         <term>Lifetime</term>
///         <description>Choose it when</description>
///     </listheader>
///     <item>
///         <term><see cref="Transient"/></term>
///         <description>The sequence can be read repeatedly, and its resources should be released while a partition is processed.</description>
///     </item>
///     <item>
///         <term><see cref="Scoped"/></term>
///         <description>The sequence can only be read once, is consumed by being read, or is expensive to read repeatedly.</description>
///     </item>
/// </list>
/// When neither fits, e.g., a queue whose lock is required by the code that processes a partition, iterate a snapshot of the sequence instead. A partitioner never takes a snapshot by itself, and neither lifetime makes it thread-safe.
/// </remarks>
/// <seealso cref="PartitionerOptions"/>
public enum PartitionerLifetime
{
    /// <summary>
    /// Reads each partition independently and releases the associated resources when the partition ends. Use this option when the source can be read repeatedly.
    /// </summary>
    /// <remarks>
    /// This is the initial value of <see cref="PartitionerOptions.DefaultPartitionLifetime"/>, and how sequences have always been partitioned.
    /// <list type="bullet">
    ///     <item><description>Source: must provide the same elements in the same order each time it is enumerated. If reading consumes the sequence, e.g., a queue that is emptied, elements are lost without an exception.</description></item>
    ///     <item><description>Resources: the sequence, including any lock or file it holds, is acquired when the first element of a partition is requested and released when the iteration of that partition ends, also when the iteration is stopped early. Nothing is held between partitions, and nothing has to be disposed when the remaining partitions are abandoned.</description></item>
    ///     <item><description>Cost: each partition starts from the beginning and skips the elements that were already provided. Side effects of the sequence, e.g., a query or a request, are repeated, and the total number of reads grows with the square of the number of elements.</description></item>
    ///     <item><description>Read ahead: a partition that is iterated to its end reads one element more to determine if there are more partitions.</description></item>
    ///     <item><description>Threads: each partition has its own enumerator. Partitions can be iterated from different threads, one at a time, also when the sequence has thread affinity.</description></item>
    ///     <item><description>Collections: a collection can be modified between partitions, but not while a partition is iterated. Elements that are added are included, unless the end was already found. Elements that are removed may cause others to be skipped.</description></item>
    ///     <item><description>Lists: .NET skips by index in a sequence that implements <see cref="System.Collections.Generic.IList{T}"/>, which avoids the repeated reads; .NET Framework does not.</description></item>
    /// </list>
    /// </remarks>
    Transient = 0,
    /// <summary>
    /// Reads the source once, continuing where the previous partition ended. Use this option when the source can only be read once or is expensive to read repeatedly.
    /// </summary>
    /// <remarks>
    /// <list type="bullet">
    ///     <item><description>Source: can be a sequence that is only enumerated once or is consumed by being read. Each element is read once, and side effects are not repeated.</description></item>
    ///     <item><description>Resources: the sequence, including any lock or file it holds, is acquired when the first element is requested and remains open between partitions until its end is found, it fails, or the partitioner is disposed. Dispose the partitioner if the remaining partitions are abandoned.</description></item>
    ///     <item><description>Read ahead: <see cref="PartitionerEnumerable{T}.HasPartitions"/> reads one element, which is kept for the next partition. A consumed sequence has lost that element if the remaining partitions are abandoned.</description></item>
    ///     <item><description>Locks: a sequence that holds a lock between its elements also holds it while a partition is processed. This may cause a deadlock if that work requires the same lock from another thread.</description></item>
    ///     <item><description>Threads: a sequence with thread affinity, e.g., one that holds a lock owned by a thread, may fail when partitions are iterated from different threads. This includes asynchronous code that resumes on another thread.</description></item>
    ///     <item><description>Collections: an enumerator that is invalidated by modifications throws an <see cref="System.InvalidOperationException"/> if the collection is modified between partitions.</description></item>
    ///     <item><description>Lists: a sequence that implements <see cref="System.Collections.Generic.IList{T}"/> is not enumerated but read by index. Nothing is held open, and elements that are added are included, also after the last partition. Processing does not end for as long as it keeps adding elements.</description></item>
    /// </list>
    /// </remarks>
    Scoped = 1
}
