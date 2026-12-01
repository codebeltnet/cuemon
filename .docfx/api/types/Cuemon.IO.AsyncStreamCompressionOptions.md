---
uid: Cuemon.IO.AsyncStreamCompressionOptions
example:
- *content
---

`AsyncStreamCompressionOptions` configures compression level and buffer size for asynchronous stream compression operations. This example inspects default options (`CompressionLevel.Optimal` and `81920` buffer size), compresses repetitive text using `Decorator.Enclose(source).CompressDeflateAsync` with `CompressionLevel.Fastest` and a `4096` buffer, and compares original vs. compressed byte sizes.

```csharp
// Program.cs
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Cuemon;
using Cuemon.IO;

// Default compression: Optimal balance of speed and size
var defaultOptions = new AsyncStreamCompressionOptions();
Console.WriteLine($"Default level: {defaultOptions.Level}"); // Optimal
Console.WriteLine($"Default buffer size: {defaultOptions.BufferSize}"); // 81920

// Compress data using Cuemon's CompressDeflateAsync consumer API
byte[] original = Encoding.UTF8.GetBytes(string.Join(" ", Enumerable.Repeat("AsyncStreamCompressionOptions sample payload.", 8)));
using var source = new MemoryStream(original);
using var compressed = await Decorator.Enclose(source).CompressDeflateAsync(o =>
{
    o.Level = CompressionLevel.Fastest;
    o.BufferSize = 4096;
});

Console.WriteLine($"Original size: {original.Length} bytes");
Console.WriteLine($"Compressed size: {compressed.Length} bytes");
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="35f44deb3a41a7a8053c995b"><a href="~/run-actions/35f44deb3a41a7a8053c995b/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/35f44deb3a41a7a8053c995b/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
