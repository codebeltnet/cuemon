---
uid: Cuemon.Text.GuidStringOptions
example:
- *content
---

The following example demonstrates how to configure `GuidStringOptions` to restrict which GUID formats are accepted when parsing with `ParserFactory.FromGuid`.

```csharp
// Program.cs
using System;
using Cuemon;
using Cuemon.Text;

var parser = ParserFactory.FromGuid();
var guidString = "{3f2504e0-4f89-41d3-9a0c-0305e82c3301}";

var result = parser.Parse(guidString, (GuidStringOptions o) =>
{
    o.Formats = GuidFormats.B;
});

Console.WriteLine(result);
Console.WriteLine($"Allowed with D only: {parser.TryParse(guidString, out _, (GuidStringOptions o) => o.Formats = GuidFormats.D)}");
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="655b2a61f907f3a8df345227"><a href="~/run-actions/655b2a61f907f3a8df345227/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/655b2a61f907f3a8df345227/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
