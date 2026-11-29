---
uid: Cuemon.IO.AsyncStreamEncodingOptions
example:
- *content
---

`AsyncStreamEncodingOptions` configures encoding, preamble handling, and stream lifetime when reading text from a stream asynchronously. This example creates a `MemoryStream` containing a UTF-8 BOM followed by text, then reads it via `Decorator.Enclose(stream).ToEncodedStringAsync` with `Encoding.UTF8`, `PreambleSequence.Remove`, and `LeaveOpen = false`. Console output displays `"Hello, AsyncStreamEncodingOptions!"` with the BOM stripped and confirms the stream was disposed.

```csharp
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Cuemon;
using Cuemon.IO;
using Cuemon.Text;

namespace MyApp.Examples;

public class AsyncStreamEncodingOptionsExample
{
    public static async Task Main()
    {
        byte[] preamble = Encoding.UTF8.GetPreamble();
        byte[] payload = Encoding.UTF8.GetBytes("Hello, AsyncStreamEncodingOptions!");
        byte[] bytes = preamble.Concat(payload).ToArray();

        using var stream = new MemoryStream(bytes);
        Action<AsyncStreamEncodingOptions> setup = options =>
        {
            options.Encoding = Encoding.UTF8;
            options.Preamble = PreambleSequence.Remove;
            options.LeaveOpen = false;
        };
        string result = await Decorator.Enclose(stream).ToEncodedStringAsync(setup);

        Console.WriteLine(result);
        Console.WriteLine($"Has BOM char: {result.StartsWith('\uFEFF')}");
        Console.WriteLine($"Stream still open: {stream.CanRead}");
    }
}
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="a656ed269f8f560f1e6892b2"><a href="~/run-actions/a656ed269f8f560f1e6892b2/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/a656ed269f8f560f1e6892b2/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
