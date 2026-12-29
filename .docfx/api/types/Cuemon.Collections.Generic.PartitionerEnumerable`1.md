---
uid: Cuemon.Collections.Generic.PartitionerEnumerable`1
example:
- *content
---

The following example demonstrates how to use `PartitionerEnumerable<T>` to process a sequence of 1000 numbers in partitions. The size of a partition is not specified, so the default of 128 applies. Each iteration, here by `ToList`, provides the next partition; `HasPartitions` tells if there are more, and `IteratedCount` how many elements have been provided so far.

```csharp
// Program.cs
using System;
using System.Linq;
using Cuemon.Collections.Generic;

var numbers = Enumerable.Range(1, 1000);
var partitioner = new PartitionerEnumerable<int>(numbers);

Console.WriteLine($"Partition size: {partitioner.PartitionSize}");
while (partitioner.HasPartitions)
{
    var partition = partitioner.ToList();
    Console.WriteLine($"{partition.Count} numbers from {partition[0]} to {partition[partition.Count - 1]}; {partitioner.IteratedCount} so far");
}

// Output:
// Partition size: 128
// 128 numbers from 1 to 128; 128 so far
// 128 numbers from 129 to 256; 256 so far
// 128 numbers from 257 to 384; 384 so far
// 128 numbers from 385 to 512; 512 so far
// 128 numbers from 513 to 640; 640 so far
// 128 numbers from 641 to 768; 768 so far
// 128 numbers from 769 to 896; 896 so far
// 104 numbers from 897 to 1000; 1000 so far
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="59f266260131a85ff16dd627"><a href="~/run-actions/59f266260131a85ff16dd627/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/59f266260131a85ff16dd627/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->

By default (`PartitionerLifetime.Transient`), the sequence is enumerated once per partition, which requires that it provides the same elements each time. A sequence that can only be enumerated once needs `PartitionerLifetime.Scoped`, which enumerates it a single time; dispose the partitioner (here via `using`) so the source enumerator is released if remaining batches are abandoned. The following example uses `Scoped` to empty a queue in batches of two; every message is part of exactly one batch. An iteration takes no more elements than its own batch; `HasPartitions` reads one element ahead and keeps it for the next batch.

```csharp
// Program.cs
using System;
using System.Collections.Generic;
using Cuemon.Collections.Generic;

var inbox = new Queue<string>(new[] { "a", "b", "c", "d", "e" });

using (var batches = new PartitionerEnumerable<string>(Drain(inbox), o =>
{
    o.PartitionSize = 2;
    o.PartitionLifetime = PartitionerLifetime.Scoped;
}))
{
    while (batches.HasPartitions)
    {
        Console.WriteLine($"Batch: {string.Join(", ", batches)}");
    }
}

Console.WriteLine($"Left in the inbox: {inbox.Count}");

static IEnumerable<string> Drain(Queue<string> queue)
{
    while (queue.Count > 0) { yield return queue.Dequeue(); }
}

// Output:
// Batch: a, b
// Batch: c, d
// Batch: e
// Left in the inbox: 0
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="78f6fbdcb1af5fb33c84644d"><a href="~/run-actions/78f6fbdcb1af5fb33c84644d/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/78f6fbdcb1af5fb33c84644d/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->

`HasPartitions` controls the loop, and `IsCompleted` tells if the end of the sequence was found. Neither says anything about how your own processing went: when the last partition is not full, reading it also finds the end, before you have looked at its elements. Keep the outcome of the processing in a variable of its own, as `isValid` does in the following example.

The example stops an import at the first batch with an invalid row. The second import is stopped before the end is found; the third has read everything, but fails all the same. In every case, leaving the `using` block closes the source.

```csharp
// Program.cs
using System;
using System.Collections.Generic;
using System.Linq;
using Cuemon.Collections.Generic;

Import("1", "2", "3", "4", "5");
Import("1", "2", "x", "4", "5");
Import("1", "2", "3", "4", "x");

static void Import(params string[] rows)
{
    var isValid = true;
    var batches = new PartitionerEnumerable<string>(Read(rows), o =>
    {
        o.PartitionSize = 2;
        o.PartitionLifetime = PartitionerLifetime.Scoped;
    });

    using (batches)
    {
        while (isValid && batches.HasPartitions)
        {
            var batch = batches.ToList();
            isValid = batch.All(row => int.TryParse(row, out _));
        }
    }

    Console.WriteLine($"End of source found: {batches.IsCompleted}");
    Console.WriteLine(isValid
        ? $"Imported {batches.IteratedCount} rows in {batches.CurrentPartition} batches"
        : $"Rejected: invalid row in batch {batches.CurrentPartition}");
}

static IEnumerable<string> Read(string[] rows)
{
    try
    {
        foreach (var row in rows) { yield return row; }
    }
    finally
    {
        Console.WriteLine("Source closed");
    }
}

// Output:
// Source closed
// End of source found: True
// Imported 5 rows in 3 batches
// Source closed
// End of source found: False
// Rejected: invalid row in batch 2
// Source closed
// End of source found: True
// Rejected: invalid row in batch 3
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="809786ebd6c76b6165e9415f"><a href="~/run-actions/809786ebd6c76b6165e9415f/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/809786ebd6c76b6165e9415f/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
