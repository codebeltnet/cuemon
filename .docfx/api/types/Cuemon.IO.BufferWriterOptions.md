---
uid: Cuemon.IO.BufferWriterOptions
example:
- *content
---

The following example demonstrates how to configure `BufferWriterOptions` with `StreamFactory.Create` to write encoded bytes through an `IBufferWriter<byte>` into a `Stream`.

```csharp
using System;
using System.Buffers;
using System.IO;
using System.Text;
using Cuemon.IO;
using Cuemon.Text;

namespace MyApp.Examples;

public class BufferWriterOptionsExample
{
    public static void Main()
    {
        using var stream = StreamFactory.Create(writer =>
        {
            writer.Write(Encoding.UTF8.GetPreamble());
            byte[] data = Encoding.UTF8.GetBytes("Hello, BufferWriterOptions!");
            writer.Write(data);
        }, (BufferWriterOptions options) =>
        {
            options.BufferSize = 1024;
            options.Encoding = Encoding.UTF8;
            options.Preamble = PreambleSequence.Remove;
        });

        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: false);
        Console.WriteLine(reader.ReadToEnd());
    }
}
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="052420cab27e61121107969e"><a href="~/run-actions/052420cab27e61121107969e/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/052420cab27e61121107969e/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
