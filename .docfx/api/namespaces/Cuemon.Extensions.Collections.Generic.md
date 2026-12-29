---
uid: Cuemon.Extensions.Collections.Generic
summary: *content
---
Partition, paginate, shuffle, and manage generic collections without writing custom extension methods. Use this namespace when you need safe, declarative collection operations like chunking, shuffling, ordering, or dictionary merging. Start with `Chunk<T>` or `ToPagination<T>` for batch processing of sequences, or `AddOrUpdate` on dictionaries for merge semantics.

`Chunk<T>` and `ToPartitioner<T>` provide the elements of one chunk each time the returned sequence is iterated, and `HasPartitions` tells if there are more, without buffering chunks into arrays. This differs from `Enumerable.Chunk` of .NET, which returns a sequence of arrays and is the better choice when each chunk is needed as an array. When `System.Linq` is also imported, the obsolete `Chunk<T>` overload that passes the size as an integer is ambiguous to the compiler; configure the size with `setup`, e.g., `Chunk(o => o.PartitionSize = 50)`.

By default (`PartitionerLifetime.Transient`), both enumerate the source once per chunk, so the source must provide the same elements each time. Specify `PartitionerLifetime.Scoped` for a source that can only be enumerated once, such as a queue that is emptied, and dispose the returned partitioner if remaining chunks are abandoned.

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
