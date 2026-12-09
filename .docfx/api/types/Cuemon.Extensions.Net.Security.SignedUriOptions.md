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
var start = DateTime.UtcNow;
var expiry = start.AddHours(1);

Action<SignedUriOptions> configure = options =>
{
    options.Algorithm = KeyedCryptoAlgorithm.HmacSha256;
    options.SignatureFieldName = "sig";
    options.StartFieldName = "st";
    options.ExpiryFieldName = "se";
    options.UrlEncode = false;
};

var signedUri = uri.ToSignedUri(secret, start, expiry, configure);
signedUri.ValidateSignedUri(secret, configure);

Console.WriteLine(signedUri);
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="755038358dca1368c4baf069"><a href="~/run-actions/755038358dca1368c4baf069/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/755038358dca1368c4baf069/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
