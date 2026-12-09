---
uid: Cuemon.AspNetCore.Mvc.CacheableFactory
example:
- *content
---

The following example demonstrates how to create cacheable response objects using `CacheableFactory`.

```csharp
// Program.cs
using System;
using System.Security.Cryptography;
using System.Text;
using Cuemon.AspNetCore.Mvc;
using Cuemon.Data.Integrity;

var content = "hello-world";

var lastModified = CacheableFactory.CreateHttpLastModified(content, o =>
{
    o.TimestampProvider = _ => DateTime.UtcNow;
    o.ChangedTimestampProvider = _ => DateTime.UtcNow;
});

var entityTag = CacheableFactory.CreateHttpEntityTag(content, o =>
{
    o.ChecksumProvider = value => SHA256.HashData(Encoding.UTF8.GetBytes(value));
    o.WeakChecksumProvider = _ => false;
});

var combined = CacheableFactory.Create(content, o =>
{
    o.TimestampProvider = _ => DateTime.UtcNow;
    o.ChecksumProvider = value => SHA256.HashData(Encoding.UTF8.GetBytes(value));
    o.ChangedTimestampProvider = _ => DateTime.UtcNow;
    o.WeakChecksumProvider = _ => false;
});

Console.WriteLine(lastModified is ICacheableObjectResult);
Console.WriteLine(entityTag is ICacheableObjectResult);
Console.WriteLine(combined is ICacheableObjectResult);
Console.WriteLine(((IEntityDataIntegrity)combined).Checksum.GetBytes().Length);
Console.WriteLine(combined.Value);
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="8ff0cc78ea5c2f1c264cb75e"><a href="~/run-actions/8ff0cc78ea5c2f1c264cb75e/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/8ff0cc78ea5c2f1c264cb75e/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
