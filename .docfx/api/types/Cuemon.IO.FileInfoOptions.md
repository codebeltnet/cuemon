---
uid: Cuemon.IO.FileInfoOptions
example:
- *content
---

`FileInfoOptions` is a parameter object that specifies the number of bytes to read from a file (defaulting to `0`, which consumers such as `DataIntegrityFactory` treat as skipping file-content reads). This example creates a temporary file with 1000 `'A'` characters, reads a 100-byte header using `headerOptions.BytesToRead`, reads a 16-byte signature using `signatureOptions.BytesToRead`, and skips reading file content when `skipContentOptions.BytesToRead` is `0`.

```csharp
// Program.cs
using System;
using System.IO;
using Cuemon.IO;

var defaultOptions = new FileInfoOptions();
Console.WriteLine($"Default bytes to read: {defaultOptions.BytesToRead}"); // 0

var headerOptions = new FileInfoOptions { BytesToRead = 100 };
var signatureOptions = new FileInfoOptions { BytesToRead = 16 };
var skipContentOptions = new FileInfoOptions { BytesToRead = 0 };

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
    byte[] skipped = new byte[skipContentOptions.BytesToRead];
    int skippedRead = fileStream.Read(skipped, 0, skipped.Length);
    Console.WriteLine($"BytesToRead = 0 read: {skippedRead} bytes");
}
finally
{
    File.Delete(tempFile);
}
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="bd86e13e04a4457acfd8d047"><a href="~/run-actions/bd86e13e04a4457acfd8d047/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/bd86e13e04a4457acfd8d047/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
