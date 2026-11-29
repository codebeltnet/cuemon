---
uid: Cuemon.Reflection.ActivatorOptions
example:
- *content
---

The following example demonstrates how to use <see cref="Cuemon.Reflection.ActivatorOptions"/> with <see cref="ActivatorFactory.CreateInstance{T,TInstance}"/> to customize object creation with specific binding flags.

```csharp
// Program.cs
using System;
using System.Reflection;
using Cuemon.Reflection;

// Create a Uri instance using a factory with explicit binding flags
var uri = ActivatorFactory.CreateInstance<string, Uri>("http://example.com", options =>
{
    options.Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.CreateInstance;
});

Console.WriteLine(uri.Host);
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="ffd89c456362060a42fa4c1f"><a href="~/run-actions/ffd89c456362060a42fa4c1f/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/ffd89c456362060a42fa4c1f/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
