---
uid: Cuemon.Extensions.Net.Security.SignedUriOptions
example:
- *content
---

The following example demonstrates how to configure `SignedUriOptions` for generating time-limited signed URIs with HMAC-SHA256.

```csharp
// Program.cs
using System;
using System.Text;
using Cuemon.Extensions.Net.Security;
using Cuemon.Security.Cryptography;

var uri = new Uri("https://example.com/resource?file=report.pdf");
var secret = Encoding.UTF8.GetBytes("my-shared-secret");
var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
var expiry = start.AddHours(1);

var signedUri = uri.ToSignedUri(secret, start, expiry, (SignedUriOptions options) =>
{
    options.Algorithm = KeyedCryptoAlgorithm.HmacSha256;
    options.SignatureFieldName = "sig";
    options.StartFieldName = "st";
    options.ExpiryFieldName = "se";
    options.UrlEncode = true;
});

Console.WriteLine(signedUri);
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="4a46d95cfd4cfa5ba8eefe92"><a href="~/run-actions/4a46d95cfd4cfa5ba8eefe92/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/4a46d95cfd4cfa5ba8eefe92/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
