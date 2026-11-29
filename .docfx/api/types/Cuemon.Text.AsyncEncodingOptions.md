---
uid: Cuemon.Text.AsyncEncodingOptions
example:
- *content
---

The following example demonstrates how to configure `AsyncEncodingOptions` with a cancellation token and pass it to `ToStreamAsync`.

```csharp
// Program.cs
using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Cuemon.Extensions.IO;
using Cuemon.Text;

using var cts = new CancellationTokenSource();
await using var stream = await "Hello, AsyncEncodingOptions!".ToStreamAsync(options =>
{
    options.Encoding = Encoding.UTF8;
    options.Preamble = PreambleSequence.Remove;
    options.CancellationToken = cts.Token;
});

using var reader = new StreamReader(stream, Encoding.UTF8);
Console.WriteLine(await reader.ReadToEndAsync());
Console.WriteLine($"Byte length (no BOM): {stream.Length}");
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="e081a73d9f842b69c3c2e295"><a href="~/run-actions/e081a73d9f842b69c3c2e295/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/e081a73d9f842b69c3c2e295/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
