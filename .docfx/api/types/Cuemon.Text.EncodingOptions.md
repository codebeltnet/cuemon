---
uid: Cuemon.Text.EncodingOptions
example:
- *content
---

The following example demonstrates how to use <see cref="EncodingOptions"/> with `Convertible.GetBytes` to control encoding selection and BOM preamble handling.

```csharp
// Program.cs
using System;
using System.Text;
using Cuemon;
using Cuemon.Text;

byte[] withoutBom = Convertible.GetBytes("Hello", (EncodingOptions options) =>
{
    options.Encoding = Encoding.UTF8;
    options.Preamble = PreambleSequence.Remove;
});
Console.WriteLine($"UTF-8 without BOM: {withoutBom.Length} bytes");

byte[] withBom = Convertible.GetBytes("Hello", (EncodingOptions options) =>
{
    options.Encoding = Encoding.UTF8;
    options.Preamble = PreambleSequence.Keep;
});
Console.WriteLine($"UTF-8 with BOM: {withBom.Length} bytes");
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="b91179cb3384e2c2f804dd7e"><a href="~/run-actions/b91179cb3384e2c2f804dd7e/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/b91179cb3384e2c2f804dd7e/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
