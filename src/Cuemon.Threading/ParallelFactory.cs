namespace Cuemon.Threading;
/// <summary>
/// Provides a factory based way to encapsulate and re-use existing code while adding support for typically long-running parallel loops and regions.
/// </summary>
/// <remarks>
/// The methods that iterate over a sequence (<c>ForEach</c>, <c>ForEachResult</c>, <c>ForEachAsync</c> and <c>ForEachResultAsync</c>) read the sequence one partition at a time and process a partition before the next one is read. How the sequence is read is determined by <see cref="AsyncWorkloadOptions.PartitionLifetime"/>.<br/>
/// <see cref="Cuemon.Collections.Generic.PartitionerLifetime.Transient"/> (default) enumerates the sequence once per partition and releases it before the workers of a synchronous method are started, or before the workers of an asynchronous method are awaited:
/// <list type="bullet">
///     <item><description>The sequence must be stable and provide the same elements each time; elements are lost without an exception if reading consumes it, e.g., a queue that is emptied. Its side effects are repeated.</description></item>
///     <item><description><c>ForEach</c> ends with an empty partition. This includes elements that are added by workers of the last partition, but requires one more enumeration than the other methods, also when all elements fit in one partition.</description></item>
/// </list>
/// <see cref="Cuemon.Collections.Generic.PartitionerLifetime.Scoped"/> enumerates the sequence a single time, which makes it possible to process a sequence that can only be enumerated once. The sequence can remain open while workers are executing, which gives these limitations:
/// <list type="bullet">
///     <item><description>A sequence that holds a lock between its elements may cause a deadlock if a worker requires the same lock.</description></item>
///     <item><description>A sequence with thread affinity, e.g., one that holds a lock owned by a thread, may fail in <c>ForEachAsync</c> and <c>ForEachResultAsync</c>, as reading can resume on another thread.</description></item>
///     <item><description>Modifying a collection from a worker may invalidate its enumerator and cause an <see cref="System.InvalidOperationException"/>. A sequence that implements <see cref="System.Collections.Generic.IList{T}"/> is read by index and is not affected, but the loop does not end for as long as workers keep adding elements.</description></item>
/// </list>
/// With both lifetimes, removing elements while the loop is running may cause other elements to be skipped. Workers that keep adding elements may cause a loop that does not end; whether they do can depend on the number of elements in relation to the size of a partition, which by default depends on the number of processors.<br/>
/// In these situations, pass a stable snapshot of the sequence, e.g., by means of <c>ToList</c>. Take the snapshot as the sequence prescribes: hold its lock if it requires one, and prefer the snapshot method of a concurrent collection, e.g., <c>ConcurrentDictionary.ToArray</c>, since <c>ToList</c> may fail or give an incorrect result if the collection is modified at the same time.
/// </remarks>
public static partial class ParallelFactory
{
}
