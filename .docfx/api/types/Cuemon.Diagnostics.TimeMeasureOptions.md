---
uid: Cuemon.Diagnostics.TimeMeasureOptions
example:
- *content
---

The following example demonstrates how to configure <xref:Cuemon.Diagnostics.TimeMeasureOptions> for use with the <xref:Cuemon.Diagnostics.TimeMeasure> class.

```csharp
// Program.cs
using System;
using System.Threading;
using Cuemon.Diagnostics;

TimeMeasure.CompletedCallback += e => Console.WriteLine($"Threshold exceeded: {e.Elapsed.TotalMilliseconds:F0}ms");

// Use with TimeMeasure to profile an action
var profiler = TimeMeasure.WithAction(() =>
{
    // Simulate work exceeding the 100ms threshold
    Thread.Sleep(120);
}, setup: o =>
{
    o.TimeMeasureCompletedThreshold = TimeSpan.FromMilliseconds(100);
});

Console.WriteLine($"Elapsed: {profiler.Elapsed}");
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="e810927a1248bcef40d956b7"><a href="~/run-actions/e810927a1248bcef40d956b7/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/e810927a1248bcef40d956b7/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
