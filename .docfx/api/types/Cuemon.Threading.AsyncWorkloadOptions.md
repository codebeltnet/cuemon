---
uid: Cuemon.Threading.AsyncWorkloadOptions
example:
- *content
---

The following example demonstrates how to configure `AsyncWorkloadOptions` to control the partition size (which defaults to `2 * Environment.ProcessorCount`) when processing items in parallel with `AdvancedParallelFactory.ForAsync`.

```csharp
// Program.cs
using System;
using System.Threading;
using System.Threading.Tasks;
using Cuemon;
using Cuemon.Threading;
using MyApp.Examples;

await new AsyncWorkloadOptionsExample().DemonstrateAsync();

namespace MyApp.Examples
{
    public class AsyncWorkloadOptionsExample
    {
        public async Task DemonstrateAsync()
        {
            var rules = new ForLoopRuleset<int>(0, 20, 1);

            await AdvancedParallelFactory.ForAsync(rules, (i, ct) =>
            {
                Console.WriteLine($"Processing item {i}");
                return Task.CompletedTask;
            }, (AsyncWorkloadOptions options) =>
            {
                options.PartitionSize = 4;
            });
        }
    }
}
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="8180e2ae0340989cb9e71cdf"><a href="~/run-actions/8180e2ae0340989cb9e71cdf/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/8180e2ae0340989cb9e71cdf/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->

For a <xref:Cuemon.Threading.ParallelFactory> loop that iterates over a sequence (`ForEach`, `ForEachResult`, `ForEachAsync`, or `ForEachResultAsync`), `PartitionLifetime` selects how the sequence is enumerated. It defaults to `PartitionerLifetime.Transient` and is independent of `PartitionerOptions.DefaultPartitionLifetime`; an undefined value throws `InvalidEnumArgumentException`. Use `PartitionerLifetime.Scoped` for a sequence that can only be read once, as shown below with `ParallelFactory.ForEachResultAsync` (which owns and disposes the internal partitioner automatically).

```csharp
// Program.cs
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Cuemon.Collections.Generic;
using Cuemon.Threading;

var messages = new Queue<string>(new[] { "order-1", "order-2", "order-3", "order-4", "order-5" });

var acknowledgements = await ParallelFactory.ForEachResultAsync(Drain(messages), (message, ct) =>
{
    return Task.FromResult($"ack:{message}");
}, options =>
{
    options.PartitionSize = 2;
    options.PartitionLifetime = PartitionerLifetime.Scoped;
});

Console.WriteLine(string.Join(", ", acknowledgements));
Console.WriteLine($"Remaining in queue: {messages.Count}");

static IEnumerable<string> Drain(Queue<string> queue)
{
    while (queue.Count > 0) { yield return queue.Dequeue(); }
}

// Output:
// ack:order-1, ack:order-2, ack:order-3, ack:order-4, ack:order-5
// Remaining in queue: 0
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="223fa6f5b64183fea32b0539"><a href="~/run-actions/223fa6f5b64183fea32b0539/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/223fa6f5b64183fea32b0539/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
