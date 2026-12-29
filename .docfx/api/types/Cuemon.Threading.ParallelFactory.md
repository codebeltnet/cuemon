---
uid: Cuemon.Threading.ParallelFactory
example:
- *content
---

The following example demonstrates basic parallel loops using `ParallelFactory.For` and `ParallelFactory.ForEach`. Each iteration prints its index or item to the console, illustrating how the factory distributes work across threads.

```csharp
// Program.cs
using System;
using Cuemon.Threading;

ParallelFactory.For(0, 5, i =>
{
    Console.WriteLine($"Processing iteration {i}");
});

var items = new[] { "apple", "banana", "cherry" };
ParallelFactory.ForEach(items, item =>
{
    Console.WriteLine($"Processing {item}");
});
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="108e4b7459222a698ecba7d7"><a href="~/run-actions/108e4b7459222a698ecba7d7/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/108e4b7459222a698ecba7d7/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->

The loops that iterate over a sequence do so in partitions, and use `PartitionerLifetime.Transient` by default to enumerate the sequence once per partition. Select `PartitionerLifetime.Scoped` for a sequence that can only be read once; otherwise elements are lost or a subsequent enumeration fails. This applies to `ForEach`, `ForEachResult`, `ForEachAsync`, and `ForEachResultAsync`. The size and lifetime of a loop are configured by `setup` alone (`AsyncWorkloadOptions` / `AsyncTaskFactoryOptions`), and are not affected by the static defaults of `PartitionerOptions`; `ParallelFactory` owns and disposes the internal partitioner, though under `Scoped` the source can remain open while workers execute. The following example processes every job in a queue, and provides the results in the order of the queue.

```csharp
// Program.cs
using System;
using System.Collections.Generic;
using Cuemon.Collections.Generic;
using Cuemon.Threading;

var jobs = new Queue<int>(new[] { 1, 2, 3, 4, 5, 6, 7 });

var results = ParallelFactory.ForEachResult(Drain(jobs), job => job * job, o =>
{
    o.PartitionSize = 3;
    o.PartitionLifetime = PartitionerLifetime.Scoped;
});

Console.WriteLine(string.Join(", ", results));

static IEnumerable<int> Drain(Queue<int> queue)
{
    while (queue.Count > 0) { yield return queue.Dequeue(); }
}

// Output:
// 1, 4, 9, 16, 25, 36, 49
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="38241c321e364f20c619620d"><a href="~/run-actions/38241c321e364f20c619620d/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/38241c321e364f20c619620d/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
