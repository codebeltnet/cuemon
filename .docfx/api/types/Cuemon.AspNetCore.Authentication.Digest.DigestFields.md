---
uid: Cuemon.AspNetCore.Authentication.Digest.DigestFields
example:
- *content
---

The following example demonstrates how to build a Digest access authorization header and inspect the field constants defined by `DigestFields`.

```csharp
// Program.cs
using System;
using Cuemon.AspNetCore.Authentication.Digest;

var builder = new DigestAuthorizationHeaderBuilder(DigestCryptoAlgorithm.Sha256)
    .AddRealm("my-realm")
    .AddUserName("alice")
    .AddUri("/api/resource")
    .AddQopAuthentication()
    .AddNc(1)
    .AddCnonce("0a4f113b")
    .AddOrUpdate(DigestFields.Nonce, "dcd98b7102dd2f0e8b11d0f600bfb0c093")
    .AddOrUpdate(DigestFields.Opaque, "5ccc069c403ebaf9f0171e9517f40e41")
    .AddOrUpdate(DigestFields.Algorithm, "SHA-256")
    .AddResponse("s3cret", "GET");
var header = builder.Build();

Console.WriteLine($"Header: {header}");
Console.WriteLine($"Fields: {DigestFields.Realm}, {DigestFields.Nonce}, {DigestFields.QualityOfProtection}");
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="a158509beb7a0424f6d0b402"><a href="~/run-actions/a158509beb7a0424f6d0b402/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/a158509beb7a0424f6d0b402/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
