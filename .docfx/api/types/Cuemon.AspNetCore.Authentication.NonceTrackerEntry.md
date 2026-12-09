---
uid: Cuemon.AspNetCore.Authentication.NonceTrackerEntry
example:
- *content
---

The following example demonstrates a nonce tracker entry that holds nonce data for authentication.

```csharp
// Program.cs
using System;
using Cuemon.AspNetCore.Authentication;

var entry = new NonceTrackerEntry(1, new DateTime(2026, 11, 27, 15, 42, 56, DateTimeKind.Utc));
Console.WriteLine($"Count: {entry.Count}, Created: {entry.Created}");
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="43d4fc95cdf6faf543952f31"><a href="~/run-actions/43d4fc95cdf6faf543952f31/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/43d4fc95cdf6faf543952f31/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
