---
uid: Cuemon.AspNetCore.Authentication.Digest.DigestCryptoAlgorithm
example:
- *content
---

The following example demonstrates how `DigestCryptoAlgorithm` selects the hash algorithm used by `DigestAuthorizationHeaderBuilder`.

```csharp
// Program.cs
using System;
using Cuemon.AspNetCore.Authentication.Digest;

var builder = new DigestAuthorizationHeaderBuilder(DigestCryptoAlgorithm.Sha512Slash256)
    .AddRealm("docs-example")
    .AddUserName("Agent")
    .AddUri("/resource")
    .AddQopAuthentication()
    .AddNc(1)
    .AddCnonce("client-nonce")
    .AddOrUpdate(DigestFields.Nonce, "abc123")
    .AddOrUpdate(DigestFields.Opaque, "opaque456")
    .AddOrUpdate(DigestFields.Algorithm, "SHA-512-256")
    .AddResponse("Test", "GET");

Console.WriteLine(builder.DigestAlgorithm);
Console.WriteLine(builder.Build().ToString());
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="ef6ebb1c0aee748cba0f6cd9"><a href="~/run-actions/ef6ebb1c0aee748cba0f6cd9/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/ef6ebb1c0aee748cba0f6cd9/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
