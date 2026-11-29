---
uid: Cuemon.Net.FieldValueSeparator
example:
- *content
---

The following example demonstrates how to use <see cref="Cuemon.Net.FieldValueSeparator"/> with `NameValueCollection` to format query string key-value pairs using `&` or `;` separators.

```csharp
// Program.cs
using System;
using System.Collections.Specialized;
using Cuemon;
using Cuemon.Net;
using Cuemon.Net.Collections.Specialized;

var query = new NameValueCollection
{
    ["page"] = "1",
    ["sort"] = "asc"
};

Console.WriteLine(Decorator.Enclose(query).ToString(FieldValueSeparator.Ampersand, false));
Console.WriteLine(Decorator.Enclose(query).ToString(FieldValueSeparator.Semicolon, false));
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="56aa06447b1332d53e3c8b4c"><a href="~/run-actions/56aa06447b1332d53e3c8b4c/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/56aa06447b1332d53e3c8b4c/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
