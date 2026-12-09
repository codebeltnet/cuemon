---
uid: Cuemon.AspNetCore.Mvc.ContentBasedObjectResultOptions`1
example:
- *content
---

The following example demonstrates how to configure <xref cref="Cuemon.AspNetCore.Mvc.ContentBasedObjectResultOptions{T}"/> to provide a checksum provider for generating ETags.

```csharp
// Program.cs
using System;
using System.Security.Cryptography;
using System.Text;
using Cuemon.AspNetCore.Mvc;

var options = new ContentBasedObjectResultOptions<string>
{
    ChecksumProvider = value => SHA256.HashData(Encoding.UTF8.GetBytes(value)),
    WeakChecksumProvider = _ => false // use strong ETag
};

// Validate that the required properties are configured
options.ValidateOptions();

Console.WriteLine(options.ChecksumProvider("hello-world").Length);
Console.WriteLine(options.WeakChecksumProvider("hello-world"));
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="cd971d947e977fe97a4579a5"><a href="~/run-actions/cd971d947e977fe97a4579a5/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/cd971d947e977fe97a4579a5/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
