---
uid: Cuemon.Collections.Generic.PartitionerEnumerable`1
example:
- *content
---

The following example demonstrates how to use <xref cref="Cuemon.Collections.Generic.PartitionerEnumerable{T}"/> to iterate over a sequence in fixed-size partitions. It wraps a sequence of 1000 integers with a partition size of 100, then processes partitions sequentially using `ToList` while tracking the remaining partitions via `HasPartitions`. A smaller string partitioner shows the same behavior with an uneven final batch. The example outputs partition counts and content to the console, verifying that batching works correctly.

```csharp
// Program.cs
using System;
using System.Linq;
using Cuemon.Collections.Generic;

// Create a sequence of 1000 numbers
var numbers = Enumerable.Range(1, 1000);

// Wrap in a partitioner with partition size of 100
var partitioner = new PartitionerEnumerable<int>(numbers, partitionSize: 100);

Console.WriteLine(partitioner.PartitionSize); // 100
Console.WriteLine(partitioner.HasPartitions); // True
Console.WriteLine(partitioner.IteratedCount); // 0

// Process the first partition (items 1-100)
var firstBatch = partitioner.ToList();
Console.WriteLine(firstBatch.Count);  // 100
Console.WriteLine(firstBatch[0]);     // 1
Console.WriteLine(firstBatch[99]);    // 100

Console.WriteLine(partitioner.IteratedCount); // 100
Console.WriteLine(partitioner.HasPartitions); // True

// Process the remaining partitions
while (partitioner.HasPartitions)
{
    var batch = partitioner.ToList();
    Console.WriteLine($"Batch {partitioner.IteratedCount}: {batch.Count} items");
}
// After exhausting the sequence:
Console.WriteLine(partitioner.HasPartitions); // False
Console.WriteLine(partitioner.IteratedCount); // 1000

// A partitioner can be iterated multiple times (each iteration
// advances through the source sequence)
var words = new PartitionerEnumerable<string>(
    new[] { "a", "b", "c", "d", "e", "f", "g", "h" },
    partitionSize: 3);

while (words.HasPartitions)
{
    var chunk = words.ToList();
    Console.WriteLine(string.Join(",", chunk));
}
// Output:
//   a,b,c
//   d,e,f
//   g,h
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="0a1aab292a0a94ec81d63baa"><a href="~/run-actions/0a1aab292a0a94ec81d63baa/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/0a1aab292a0a94ec81d63baa/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->

The sequence is iterated a single time, no matter the number of partitions. The following example takes advantage of this to empty a queue in batches of two; every message is part of exactly one batch. An iteration takes no more elements than its own batch; `HasPartitions` reads one element ahead and keeps it for the next batch. Disposing the partitioner releases the resources held by the sequence, which matters when the remaining partitions are abandoned.

```csharp
// Program.cs
using System;
using System.Collections.Generic;
using Cuemon.Collections.Generic;

var inbox = new Queue<string>(new[] { "a", "b", "c", "d", "e" });

using (var batches = new PartitionerEnumerable<string>(Drain(inbox), partitionSize: 2))
{
    while (batches.HasPartitions)
    {
        Console.WriteLine($"Batch: {string.Join(", ", batches)}");
    }
}

Console.WriteLine($"Left in the inbox: {inbox.Count}");

static IEnumerable<string> Drain(Queue<string> queue)
{
    while (queue.TryDequeue(out var message)) { yield return message; }
}

// Output:
// Batch: a, b
// Batch: c, d
// Batch: e
// Left in the inbox: 0
```
