---
uid: Cuemon.Runtime.FileWatcher
example:
- *content
---

`FileWatcher` monitors a file on disk for modifications using configurable polling intervals and change-debouncing delays. This example creates a unique temporary health file, configures a `FileWatcher` with `readFile: false`, a 20ms initial `DueTime`, a 50ms `Period`, and a 50ms `DueTimeOnChanged` delay, then subscribes to the `Changed` event and calls `StartMonitoring()`. After updating the file contents on disk, the example awaits the `Changed` notification, prints the watcher's path, read mode, creation timestamp, and change event timestamp, and pauses signaling via `ChangeSignaling(Timeout.InfiniteTimeSpan)`.

```csharp
// Program.cs
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Cuemon.Runtime;

string directory = Path.Combine(Path.GetTempPath(), "cuemon-docs");
Directory.CreateDirectory(directory);
string filePath = Path.Combine(directory, $"health-{Guid.NewGuid():N}.txt");
File.WriteAllText(filePath, "ready");

var changed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
using var watcher = new FileWatcher(filePath, readFile: false, options =>
{
    options.DueTime = TimeSpan.FromMilliseconds(20);
    options.Period = TimeSpan.FromMilliseconds(50);
    options.DueTimeOnChanged = TimeSpan.FromMilliseconds(50);
});

watcher.Changed += (_, e) =>
{
    Console.WriteLine($"Changed: {e.UtcLastModified:O} ({e.Delayed.TotalMilliseconds} ms)");
    changed.TrySetResult(true);
};
watcher.StartMonitoring();

Console.WriteLine(watcher.Path);
Console.WriteLine(watcher.ReadFile);
Console.WriteLine(watcher.UtcCreated.ToString("O"));

await Task.Delay(TimeSpan.FromSeconds(2));
File.WriteAllText(filePath, "updated");
await changed.Task.WaitAsync(TimeSpan.FromSeconds(5));

watcher.ChangeSignaling(Timeout.InfiniteTimeSpan);
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="0bb032fa728da1edf0e37769"><a href="~/run-actions/0bb032fa728da1edf0e37769/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/0bb032fa728da1edf0e37769/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
