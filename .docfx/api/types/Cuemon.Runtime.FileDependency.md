---
uid: Cuemon.Runtime.FileDependency
example:
- *content
---

`FileDependency` defers `FileWatcher` creation until monitoring begins by accepting a `Lazy<FileWatcher>` factory. This example creates a temporary `settings.json` file, wraps a `FileWatcher` in a `Lazy<>` with a 50ms polling period, and passes it to `FileDependency` with `breakTieOnChanged: true`. Key steps include checking `lazyWatcher.IsValueCreated` before and after `StartAsync` to confirm deferred creation, subscribing to `DependencyChanged`, and inspecting `HasChanged` after signaling. Console output shows the watcher creation status, `BreakTieOnChanged` value, and the changed state.

```csharp
// Program.cs
using System;
using System.IO;
using System.Threading.Tasks;
using Cuemon.Runtime;

string directory = Path.Combine(Path.GetTempPath(), "cuemon-docs");
Directory.CreateDirectory(directory);
string filePath = Path.Combine(directory, "settings.json");
File.WriteAllText(filePath, "{ }");

var changed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
var lazyWatcher = new Lazy<FileWatcher>(() => new FileWatcher(filePath, false, options =>
{
    options.DueTime = TimeSpan.FromMilliseconds(20);
    options.Period = TimeSpan.FromMilliseconds(50);
}));

var dependency = new FileDependency(lazyWatcher, breakTieOnChanged: true);
dependency.DependencyChanged += (_, e) =>
{
    Console.WriteLine($"Changed at: {e.UtcLastModified:O}");
    changed.TrySetResult(true);
};

Console.WriteLine(lazyWatcher.IsValueCreated);
Console.WriteLine(dependency.BreakTieOnChanged);

await dependency.StartAsync();
Console.WriteLine(lazyWatcher.IsValueCreated);

await Task.Delay(TimeSpan.FromSeconds(2));
File.WriteAllText(filePath, "{ \"updated\": true }");
await changed.Task.WaitAsync(TimeSpan.FromSeconds(5));

Console.WriteLine(dependency.HasChanged);
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="db80083617c94a9eae748cc0"><a href="~/run-actions/db80083617c94a9eae748cc0/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/db80083617c94a9eae748cc0/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
