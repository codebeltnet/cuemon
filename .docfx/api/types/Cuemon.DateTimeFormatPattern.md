---
uid: Cuemon.DateTimeFormatPattern
example:
- *content
---

The following example demonstrates how to use `DateTimeFormatPattern` to select a format pattern for date and time display.

```csharp
// Program.cs
using System;
using Cuemon;

var shortDate = DateTimeFormatPattern.ShortDate;
var longDateTime = DateTimeFormatPattern.LongDateTime;

Console.WriteLine($"Selected pattern: {shortDate} ({(int)shortDate})");
Console.WriteLine($"Selected pattern: {longDateTime} ({(int)longDateTime})");
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="bf2e37103ec4624f82f068f8"><a href="~/run-actions/bf2e37103ec4624f82f068f8/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/bf2e37103ec4624f82f068f8/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
