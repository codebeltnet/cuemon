---
uid: Cuemon.Threading.AsyncTaskFactoryOptions
example:
- *content
---

The following example demonstrates how to configure `AsyncTaskFactoryOptions` to control task creation options and scheduler when using `AdvancedParallelFactory.For`.

```csharp
// Program.cs
using System;
using System.Threading.Tasks;
using Cuemon;
using Cuemon.Threading;

var rules = new ForLoopRuleset<int>(0, 10, 1);

AdvancedParallelFactory.For(rules, i =>
{
    Console.WriteLine($"Processing item {i}");
}, (AsyncTaskFactoryOptions options) =>
{
    options.CreationOptions = TaskCreationOptions.None;
    options.Scheduler = TaskScheduler.Default;
    options.PartitionSize = 2;
});
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="eb12e78ae9ef81f8808f15ea"><a href="~/run-actions/eb12e78ae9ef81f8808f15ea/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/eb12e78ae9ef81f8808f15ea/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
