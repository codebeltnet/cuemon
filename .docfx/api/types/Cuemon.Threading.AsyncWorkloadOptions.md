---
uid: Cuemon.Threading.AsyncWorkloadOptions
example:
- *content
---

The following example demonstrates how to configure `AsyncWorkloadOptions` to control the partition size when processing items in parallel with `AdvancedParallelFactory.ForAsync`. For a loop that iterates over a sequence, `PartitionLifetime` selects how the sequence is read; see <xref:Cuemon.Threading.ParallelFactory> for an example.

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
