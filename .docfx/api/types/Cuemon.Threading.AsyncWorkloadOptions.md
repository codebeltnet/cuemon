---
uid: Cuemon.Threading.AsyncWorkloadOptions
example:
- *content
---

The following example demonstrates how to configure `AsyncWorkloadOptions` to control the partition size when processing items in parallel with `AdvancedParallelFactory.ForAsync`.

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

With `PartitionSize`, one slow item holds back the entire next partition. The following example uses `MaximumConcurrency` instead, so that the next download starts as soon as another has completed. No more than four downloads are in progress at any time, and the result is in the order of the source, although some pages take longer than others.

```csharp
// Program.cs
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cuemon.Threading;

var gate = new object();
var inProgress = 0;
var peak = 0;
var urls = Enumerable.Range(1, 12).Select(i => $"/products/{i}");

var pages = await ParallelFactory.ForEachResultAsync(urls, DownloadAsync, options => options.MaximumConcurrency = 4);

Console.WriteLine($"Downloaded {pages.Count} pages, from '{pages.First()}' to '{pages.Last()}'.");
Console.WriteLine($"No more than four at a time: {peak <= 4}");

async Task<string> DownloadAsync(string url, CancellationToken cancellationToken)
{
    lock (gate) { peak = Math.Max(peak, ++inProgress); }
    await Task.Delay(url.EndsWith("1") ? 100 : 10, cancellationToken);
    lock (gate) { inProgress--; }
    return $"Content of {url}";
}

// Output:
// Downloaded 12 pages, from 'Content of /products/1' to 'Content of /products/12'.
// No more than four at a time: True
```
