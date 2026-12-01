---
uid: Cuemon.Text.PreambleSequence
example:
- *content
---

The following example demonstrates how to use `PreambleSequence` with `EncodingOptions` and `Convertible.GetBytes` to control whether byte order marks (BOM) are preserved or removed.

```csharp
// Program.cs
using System;
using System.Text;
using Cuemon;
using Cuemon.Text;

byte[] kept = Convertible.GetBytes("Hello", options =>
{
    options.Encoding = Encoding.UTF8;
    options.Preamble = PreambleSequence.Keep;
});

byte[] removed = Convertible.GetBytes("Hello", options =>
{
    options.Encoding = Encoding.UTF8;
    options.Preamble = PreambleSequence.Remove;
});

Console.WriteLine($"Keep BOM: {kept.Length} bytes");
Console.WriteLine($"Remove BOM: {removed.Length} bytes");
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="93d8e9590384aeccf0e77d13"><a href="~/run-actions/93d8e9590384aeccf0e77d13/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/93d8e9590384aeccf0e77d13/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
