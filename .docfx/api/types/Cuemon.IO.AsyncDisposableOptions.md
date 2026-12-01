---
uid: Cuemon.IO.AsyncDisposableOptions
example:
- *content
---

The following example demonstrates how to configure `AsyncDisposableOptions` to control whether a disposable resource is left open after an async operation.

```csharp
using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Cuemon;
using Cuemon.IO;

namespace MyApp.Examples;

public class AsyncDisposableOptionsExample
{
    public static async Task Main()
    {
        var options = new AsyncDisposableOptions
        {
            LeaveOpen = true
        };

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes("Hello, AsyncDisposableOptions!"));
        string content = await Decorator.Enclose(stream).ToEncodedStringAsync(o =>
        {
            o.LeaveOpen = options.LeaveOpen;
        });

        Console.WriteLine("Content: {0}", content);
        Console.WriteLine("LeaveOpen: {0}", options.LeaveOpen);
        Console.WriteLine("Stream still open: {0}", stream.CanRead);
    }
}

```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="7607d71353a425bce4e67c22"><a href="~/run-actions/7607d71353a425bce4e67c22/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/7607d71353a425bce4e67c22/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
