---
uid: Cuemon.Collections.Generic.PartitionerCollection`1
example:
- *content
---

The following example shows how to partition a list of 300 numbers with `PartitionerCollection<T>`. The size of a partition is not specified, so the default of 128 applies. The collection is counted up front, which makes it possible to tell how many partitions and items remain.

```csharp
// Program.cs
using System;
using System.Linq;
using Cuemon.Collections.Generic;

var numbers = Enumerable.Range(1, 300).ToList();
var partitioner = new PartitionerCollection<int>(numbers);

Console.WriteLine($"Total items: {partitioner.Count}");
Console.WriteLine($"Partition size: {partitioner.PartitionSize}");
Console.WriteLine($"Total partitions: {partitioner.PartitionsCount}");

while (partitioner.HasPartitions)
{
    var partition = partitioner.ToList();
    Console.WriteLine($"Processed {partition.First()}-{partition.Last()}, {partitioner.Remaining} items remaining");
}

// Output:
// Total items: 300
// Partition size: 128
// Total partitions: 3
// Processed 1-128, 172 items remaining
// Processed 129-256, 44 items remaining
// Processed 257-300, 0 items remaining
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="25ccd47bbe06d3743f1abd8f"><a href="~/run-actions/25ccd47bbe06d3743f1abd8f/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/25ccd47bbe06d3743f1abd8f/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->

Use `setup` to configure the size, and `CurrentPartition` to report progress while a partition is processed. `CurrentPartition` is one-based (starting at `0` before the first element is provided) and is calculated from `IteratedCount` and `PartitionSize`, so no counter is needed. `Count` is read once at construction, so `Remaining` and `PartitionsCount` are calculated from that initial count.

```csharp
// Program.cs
using System;
using Cuemon.Collections.Generic;

var invoices = new[] { "INV-1", "INV-2", "INV-3", "INV-4", "INV-5" };
var batches = new PartitionerCollection<string>(invoices, o => o.PartitionSize = 2);

Console.WriteLine($"{batches.Count} invoices in batches of {batches.PartitionSize}");
while (batches.HasPartitions)
{
    foreach (var invoice in batches)
    {
        Console.WriteLine($"Batch {batches.CurrentPartition} of {batches.PartitionsCount}: {invoice} ({batches.IteratedCount} done, {batches.Remaining} to go)");
    }
}

// Output:
// 5 invoices in batches of 2
// Batch 1 of 3: INV-1 (1 done, 4 to go)
// Batch 1 of 3: INV-2 (2 done, 3 to go)
// Batch 2 of 3: INV-3 (3 done, 2 to go)
// Batch 2 of 3: INV-4 (4 done, 1 to go)
// Batch 3 of 3: INV-5 (5 done, 0 to go)
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="7085bd5bb2eca8a2a23ea8e1"><a href="~/run-actions/7085bd5bb2eca8a2a23ea8e1/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/7085bd5bb2eca8a2a23ea8e1/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
