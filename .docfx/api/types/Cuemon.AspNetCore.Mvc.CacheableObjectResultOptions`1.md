---
uid: Cuemon.AspNetCore.Mvc.CacheableObjectResultOptions`1
example:
- *content
---

The following example demonstrates how to configure <xref cref="Cuemon.AspNetCore.Mvc.CacheableObjectResultOptions{T}"/> to enable HTTP caching (ETag and Last-Modified) for a response model.

```csharp
// Program.cs
using System;
using System.Security.Cryptography;
using System.Text;
using Cuemon.AspNetCore.Mvc;

var options = new CacheableObjectResultOptions<string>
{
    ChecksumProvider = value => SHA256.HashData(Encoding.UTF8.GetBytes(value)),
    WeakChecksumProvider = _ => false,
    TimestampProvider = _ => new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc),
    ChangedTimestampProvider = _ => new DateTime(2025, 1, 2, 12, 0, 0, DateTimeKind.Utc)
};

options.ValidateOptions();

var data = "hello-world";
byte[] checksum = options.ChecksumProvider(data);
Console.WriteLine($"Checksum length: {checksum.Length}"); // 32 bytes (SHA256)
Console.WriteLine($"Created: {options.TimestampProvider(data)}");
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="4504a59b4b6d2163cc8829d0"><a href="~/run-actions/4504a59b4b6d2163cc8829d0/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/4504a59b4b6d2163cc8829d0/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
