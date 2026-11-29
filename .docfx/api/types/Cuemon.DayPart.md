---
uid: Cuemon.DayPart
example:
- *content
---

The following example demonstrates how to use `DayPart` to determine the current part of the day and enumerate all built-in day parts.

```csharp
// Program.cs
using System;
using System.Linq;
using Cuemon;

var now = DateTime.Now.TimeOfDay;

var current = DayPart.All.FirstOrDefault(dp =>
    dp.Range.Start <= dp.Range.End
        ? now >= dp.Range.Start && now < dp.Range.End
        : now >= dp.Range.Start || now < dp.Range.End);

Console.WriteLine($"Current time: {now:hh\\:mm}");
Console.WriteLine($"Day part: {current?.Name ?? "Unknown"}");

Console.WriteLine("All day parts:");
foreach (var part in DayPart.All)
{
    Console.WriteLine($"  {part}");
}
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="557fb3085f86c93fc836f33d"><a href="~/run-actions/557fb3085f86c93fc836f33d/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/557fb3085f86c93fc836f33d/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
