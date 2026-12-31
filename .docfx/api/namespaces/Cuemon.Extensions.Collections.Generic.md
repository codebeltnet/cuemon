---
uid: Cuemon.Extensions.Collections.Generic
summary: *content
---
Partition, paginate, shuffle, and manage generic collections without writing custom extension methods. Use this namespace when you need safe, declarative collection operations like partitioning, shuffling, ordering, or dictionary merging. Start with `ToPartitioner<T>` or `ToPagination<T>` for batch processing of sequences, or `AddOrUpdate` on dictionaries for merge semantics.

`ToPartitioner<T>` provides the elements of one partition each time the returned sequence is iterated, and `HasPartitions` tells if there are more, without buffering partitions into arrays. This differs from `System.Linq.Enumerable.Chunk` (.NET 6 and later), which returns a sequence of arrays and is the better choice when each chunk is needed as an array. `Chunk<T>` is obsolete and superseded by `ToPartitioner<T>` (and avoids the `System.Linq` extension-method ambiguity).

By default (`PartitionerLifetime.Transient`), `ToPartitioner<T>` enumerates the source once per partition, so the source must provide the same elements each time. Specify `PartitionerLifetime.Scoped` for a source that can only be enumerated once, such as a queue that is emptied, and dispose the returned partitioner if remaining partitions are abandoned.

[!INCLUDE [availability-default](../../includes/availability-default.md)]

Complements: [Cuemon.Collections.Generic namespace](/api/dotnet/Cuemon.Collections.Generic.html) 📘

### Extension Members

|Type|Ext|Methods|
|--:|:-:|---|
|ICollection<T>|⬇️|`AddRange<T>`, `ToPartitioner<T>`|
|IEnumerable<T>|⬇️|`Chunk<T>`, `Shuffle<T>`, `OrderAscending<T>`, `OrderDescending<T>`, `RandomOrDefault<T>`, `ToPagination<T>`, `ToPaginationList<T>`, `ToPartitioner<T>`|
|IDictionary<TKey, TValue>|⬇️|`CopyTo<TKey, TValue>`, `GetValueOrDefault<TKey, TValue>`, `TryGetValueOrFallback<TKey, TValue>`, `ToEnumerable<TKey, TValue>`, `TryAdd<TKey, TValue>`, `AddOrUpdate<TKey, TValue>`|
|IEnumerable<KeyValuePair<TKey, TValue>>|⬇️|`ToDictionary<TKey, TValue>`|
|IList<T>|⬇️|`Remove<T>`, `HasIndex<T>`, `Next<T>`, `Previous<T>`, `TryAdd<T>`|
|Queue<T>|⬇️|`TryPeek<T>`|
|Stack<T>|⬇️|`TryPop<T>`|
|T|⬇️|`Yield<T>`|
