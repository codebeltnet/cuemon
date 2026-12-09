---
uid: Cuemon.AspNetCore.Authentication.Hmac.HmacFields
example:
- *content
---

The following example demonstrates how to build an HMAC authorization header and inspect the field constants defined by `HmacFields`.

```csharp
// Program.cs
using System;
using System.Net.Http;
using Cuemon.AspNetCore.Authentication.Hmac;

using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.example.com/resource");
request.Headers.Date = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
request.Headers.Host = "api.example.com";

var builder = new HmacAuthorizationHeaderBuilder()
    .AddFromRequest(request)
    .AddClientId("my-client")
    .AddClientSecret("my-secret")
    .AddCredentialScope("20250101/us-east-1/service/aws4_request");

var header = builder.Build();

string schemeField = HmacFields.Scheme;
string signedHeadersField = HmacFields.SignedHeaders;
string canonicalRequestField = HmacFields.CanonicalRequest;
Console.WriteLine($"Header: {header}");
Console.WriteLine($"Fields: {schemeField}, {signedHeadersField}, {canonicalRequestField}");
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="b7230158ba59d0682d94a779"><a href="~/run-actions/b7230158ba59d0682d94a779/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/b7230158ba59d0682d94a779/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
