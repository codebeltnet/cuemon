---
uid: Cuemon.Text.ProtocolRelativeUriStringOptions
example:
- *content
---

The following example demonstrates how to configure `ProtocolRelativeUriStringOptions` with `ParserFactory.FromProtocolRelativeUri` to resolve protocol-relative URIs (such as `//example.com/resource`) by specifying the default protocol scheme.

```csharp
// Program.cs
using System;
using Cuemon;
using Cuemon.Text;

var parser = ParserFactory.FromProtocolRelativeUri();

Uri httpsUri = parser.Parse("//example.com/resource", (ProtocolRelativeUriStringOptions options) =>
{
    options.Protocol = UriScheme.Https;
    options.RelativeReference = Alphanumeric.NetworkPathReference;
});
Console.WriteLine($"HTTPS: {httpsUri}");

Uri httpUri = parser.Parse("//example.com/resource", (ProtocolRelativeUriStringOptions options) =>
{
    options.Protocol = UriScheme.Http;
});
Console.WriteLine($"HTTP: {httpUri}");
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="fd0527a3407bf75fcad1ee77"><a href="~/run-actions/fd0527a3407bf75fcad1ee77/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/fd0527a3407bf75fcad1ee77/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
