---
uid: Cuemon.Extensions.Collections.Generic.CollectionExtensions
example:
- *content
---

`CollectionExtensions` provides extension methods for `ICollection<T>` including `AddRange` for bulk insertion and `ToPartitioner` for batched iteration. This example creates an empty `List<int>`, calls `AddRange(1, 2, 3, 4)` to insert four integers at once, then creates a partitioner with `ToPartitioner`. The size of a partition is not specified, so the default of 128 applies and one partition holds all elements. Console output confirms the element count (`4`) and the partition count (`1`).

```csharp
// Program.cs
using System;
using System.Collections.Generic;
using Cuemon.Extensions.Collections.Generic;

ICollection<int> values = new List<int>();
values.AddRange(1, 2, 3, 4);

var partitioner = values.ToPartitioner();

Console.WriteLine(values.Count);
Console.WriteLine(partitioner.PartitionsCount);
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="d214da0debb708b5f09b92cd"><a href="~/run-actions/d214da0debb708b5f09b92cd/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/d214da0debb708b5f09b92cd/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->

Use `setup` to configure the size of the partitions. With the default `PartitionerLifetime.Transient` lifetime, the collection is only enumerated while a partition is iterated, so a non-indexed collection such as `LinkedList<T>` can be modified in between (whereas `PartitionerLifetime.Scoped` would invalidate the shared enumerator). In the following example, the last subscriber leaves while the first partition is processed. Elements that are added or removed do not change `Count`, `PartitionsCount`, and `Remaining`, which are calculated from the number of elements when the partitioner was created.

```csharp
// Program.cs
using System;
using System.Collections.Generic;
using System.Linq;
using Cuemon.Extensions.Collections.Generic;

ICollection<string> subscriptions = new LinkedList<string>(new[] { "a", "b", "c", "d", "e" });
var partitioner = subscriptions.ToPartitioner(o => o.PartitionSize = 2);

while (partitioner.HasPartitions)
{
    var partition = partitioner.ToList();
    Console.WriteLine($"Partition {partitioner.CurrentPartition} of {partitioner.PartitionsCount}: {string.Join(", ", partition)}");
    if (partitioner.CurrentPartition == 1) { subscriptions.Remove("e"); }
}

Console.WriteLine($"Left out: {partitioner.Remaining}");

// Output:
// Partition 1 of 3: a, b
// Partition 2 of 3: c, d
// Left out: 1
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="c7a4926f4266209cabf3269a"><a href="~/run-actions/c7a4926f4266209cabf3269a/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/c7a4926f4266209cabf3269a/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
