---
uid: Cuemon.Runtime.Caching.SlimMemoryCacheOptions
example:
- *content
---

The following example demonstrates how to configure <see cref="SlimMemoryCacheOptions" /> for sweep intervals while retaining the default cache-key provider. The example compares keys for two different entries.

```csharp
// Program.cs
using System;
using Cuemon.Runtime.Caching;

var options = new SlimMemoryCacheOptions
{
    EnableCleanup = false,
    FirstSweep = TimeSpan.FromSeconds(10),
    SucceedingSweep = TimeSpan.FromSeconds(30)
};

options.ValidateOptions();

Console.WriteLine(options.EnableCleanup);
Console.WriteLine(options.FirstSweep);
Console.WriteLine(options.KeyProvider("session", "docs") != options.KeyProvider("account", "docs"));
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="862ce4c23649b8691ada94c3"><a href="~/run-actions/862ce4c23649b8691ada94c3/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/862ce4c23649b8691ada94c3/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
