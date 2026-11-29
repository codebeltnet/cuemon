---
uid: Cuemon.IO.FileInfoOptions
example:
- *content
---

`FileInfoOptions` is a parameter object that controls the maximum number of bytes to read from a file (`0` means no limit). This example creates a temporary file with 1000 `'A'` characters, reads a 100-byte header using `headerOptions.BytesToRead`, a 16-byte signature using `signatureOptions.BytesToRead`, and the full file when `noLimitOptions.BytesToRead` is `0`.

```csharp
// Program.cs
using System;
using System.IO;
using Cuemon.IO;

var defaultOptions = new FileInfoOptions();
Console.WriteLine($"Default bytes to read: {defaultOptions.BytesToRead}"); // 0

var headerOptions = new FileInfoOptions { BytesToRead = 100 };
var signatureOptions = new FileInfoOptions { BytesToRead = 16 };
var noLimitOptions = new FileInfoOptions { BytesToRead = 0 };

string tempFile = Path.GetTempFileName();
try
{
    File.WriteAllText(tempFile, new string('A', 1000));
    using var fileStream = File.OpenRead(tempFile);

    byte[] header = new byte[headerOptions.BytesToRead];
    int headerRead = fileStream.Read(header, 0, header.Length);
    Console.WriteLine($"Header read: {headerRead} bytes");

    fileStream.Position = 0;
    byte[] signature = new byte[signatureOptions.BytesToRead];
    int sigRead = fileStream.Read(signature, 0, signature.Length);
    Console.WriteLine($"Signature read: {sigRead} bytes");

    fileStream.Position = 0;
    int targetCount = noLimitOptions.BytesToRead > 0 ? noLimitOptions.BytesToRead : (int)fileStream.Length;
    byte[] full = new byte[targetCount];
    int fullRead = fileStream.Read(full, 0, full.Length);
    Console.WriteLine($"BytesToRead = 0 read: {fullRead} bytes");
}
finally
{
    File.Delete(tempFile);
}
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="9c20884411622c8493e4012e"><a href="~/run-actions/9c20884411622c8493e4012e/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/9c20884411622c8493e4012e/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
