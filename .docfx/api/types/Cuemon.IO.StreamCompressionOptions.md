---
uid: Cuemon.IO.StreamCompressionOptions
example:
- *content
---

`StreamCompressionOptions` configures the compression level for synchronous stream compression operations. This example inspects default options (`CompressionLevel.Optimal`), compresses repetitive sample data via `Decorator.Enclose(source).CompressDeflate` with `CompressionLevel.Fastest`, and compares the original vs. compressed byte sizes.

```csharp
// Program.cs
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Cuemon;
using Cuemon.IO;

// Default options: Optimal compression level
var defaultOptions = new StreamCompressionOptions();
Console.WriteLine($"Default compression level: {defaultOptions.Level}"); // Optimal

// Compress repetitive data with Fastest compression
var originalData = Encoding.UTF8.GetBytes(string.Join(" ", Enumerable.Repeat("This is a test string that will be compressed.", 6)));
using var source = new MemoryStream(originalData);
using var compressed = Decorator.Enclose(source).CompressDeflate(o =>
{
    o.Level = CompressionLevel.Fastest;
});

Console.WriteLine($"Original size: {originalData.Length} bytes");
Console.WriteLine($"Compressed size: {compressed.Length} bytes");
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="96aeb8db765b8d11f84c82d8"><a href="~/run-actions/96aeb8db765b8d11f84c82d8/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/96aeb8db765b8d11f84c82d8/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
