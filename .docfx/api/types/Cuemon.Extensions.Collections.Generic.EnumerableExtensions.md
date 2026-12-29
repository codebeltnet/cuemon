---
uid: Cuemon.Extensions.Collections.Generic.EnumerableExtensions
example:
- *content
---

`EnumerableExtensions` provides extension methods for `IEnumerable<T>` including chunking, shuffling, ordering, pagination, and materialization. This example starts with an `int[] { 4, 1, 3, 2 }` and applies `Chunk` to take the first chunk, which holds all elements because the default size is 128, `Shuffle` using both the default randomizer and a deterministic randomizer delegate, `OrderAscending` and `OrderDescending` for sorted output, `RandomOrDefault` for element selection, and `Yield` to wrap a single value. It also demonstrates `ToDictionary` from `KeyValuePair` sequences, `ToPartitioner` for partitioned iteration, and `ToPagination`/`ToPaginationList` for page-based access. Console output confirms each operation's results, such as the number of elements in the first chunk (`4`), sorted order (`1, 2, 3, 4`), and dictionary value for key `"beta"`.

```csharp
// Program.cs
using System;
using System.Collections.Generic;
using System.Linq;
using Cuemon.Extensions.Collections.Generic;
using CuemonEnumerableExtensions = Cuemon.Extensions.Collections.Generic.EnumerableExtensions;

var values = new[] { 4, 1, 3, 2 };
var chunked = CuemonEnumerableExtensions.Chunk(values).ToList();
var shuffled = CuemonEnumerableExtensions.Shuffle(values).ToArray();
var deterministicShuffle = CuemonEnumerableExtensions.Shuffle(values, (min, max) => min).ToArray();
var ascending = values.OrderAscending().ToArray();
var ascendingWithComparer = values.OrderAscending(Comparer<int>.Default).ToArray();
var descending = CuemonEnumerableExtensions.OrderDescending(values).ToArray();
var random = values.RandomOrDefault();
var yielded = 5.Yield().Single();
var dictionary = CuemonEnumerableExtensions.ToDictionary(new[]
{
    new KeyValuePair<string, int>("alpha", 1),
    new KeyValuePair<string, int>("beta", 2)
});
var partitioner = values.AsEnumerable().ToPartitioner().ToList();
var pagination = values.ToPagination(() => values.Length).ToList();
var paginationList = values.ToPaginationList(() => values.Length);

Console.WriteLine(chunked.Count);
Console.WriteLine(shuffled.Length + deterministicShuffle.Length);
Console.WriteLine(string.Join(", ", ascending));
Console.WriteLine(string.Join(", ", ascendingWithComparer));
Console.WriteLine(string.Join(", ", descending));
Console.WriteLine(random);
Console.WriteLine(yielded);
Console.WriteLine(dictionary["beta"]);
Console.WriteLine(partitioner.Count);
Console.WriteLine(pagination.Count);
Console.WriteLine(paginationList.Count);
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="01ab2721d3ac931bb3dee8b4"><a href="~/run-actions/01ab2721d3ac931bb3dee8b4/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/01ab2721d3ac931bb3dee8b4/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->

Use `setup` to configure the size of a chunk, and the lifetime when the sequence can only be read once. The delegate also makes the call distinguishable from `Enumerable.Chunk` of .NET, so both namespaces can be imported. The following example writes the lines of a reader in chunks of two; the reader moves on when it is read, and cannot start over.

```csharp
// Program.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cuemon.Collections.Generic;
using Cuemon.Extensions.Collections.Generic;

using (var reader = new StringReader("one\ntwo\nthree"))
using (var chunks = ReadLines(reader).Chunk(o =>
{
    o.PartitionSize = 2;
    o.PartitionLifetime = PartitionerLifetime.Scoped;
}))
{
    while (chunks.HasPartitions)
    {
        var lines = chunks.ToList();
        Console.WriteLine($"Chunk {chunks.CurrentPartition}: {string.Join(", ", lines)}");
    }
}

static IEnumerable<string> ReadLines(TextReader reader)
{
    while (reader.ReadLine() is string line) { yield return line; }
}

// Output:
// Chunk 1: one, two
// Chunk 2: three
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="7b2f8d44f512f60201a586c7"><a href="~/run-actions/7b2f8d44f512f60201a586c7/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/7b2f8d44f512f60201a586c7/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
