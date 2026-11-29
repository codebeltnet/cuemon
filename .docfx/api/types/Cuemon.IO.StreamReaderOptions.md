---
uid: Cuemon.IO.StreamReaderOptions
example:
- *content
---

`StreamReaderOptions` configures encoding, preamble handling, and buffer size for reading from streams. This example inspects default options (UTF-8, `PreambleSequence.Remove`, `BufferSize = 81920`), then reads UTF-32 BOM-prefixed data from a `MemoryStream` via `Decorator.Enclose(stream).ToEncodedString` with `Encoding.UTF32`, `PreambleSequence.Keep`, and `BufferSize = 4096`. Console output displays the default settings, the read content, and confirms the BOM character was preserved.

```csharp
// Program.cs
using System;
using System.IO;
using System.Linq;
using System.Text;
using Cuemon;
using Cuemon.IO;
using Cuemon.Text;

// Default options: UTF-8 without BOM, 81920 buffer
var defaultOptions = new StreamReaderOptions();
Console.WriteLine($"Default encoding: {defaultOptions.Encoding.EncodingName}"); // UTF-8
Console.WriteLine($"Default preamble: {defaultOptions.Preamble}"); // Remove
Console.WriteLine($"Default buffer size: {defaultOptions.BufferSize}"); // 81920

// Read UTF-32 data with PreambleSequence.Keep and a 4096-byte buffer
byte[] data = Encoding.UTF32.GetPreamble().Concat(Encoding.UTF32.GetBytes("Hello, World!")).ToArray();
using var stream = new MemoryStream(data);
string content = Decorator.Enclose(stream).ToEncodedString(options =>
{
    options.Encoding = Encoding.UTF32;
    options.Preamble = PreambleSequence.Keep;
    options.BufferSize = 4096;
});

Console.WriteLine($"Read content: {content}");
Console.WriteLine($"Preserved BOM char: {content.StartsWith('\uFEFF')}");
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="604b60e013a9306ed8ad2640"><a href="~/run-actions/604b60e013a9306ed8ad2640/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/604b60e013a9306ed8ad2640/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
