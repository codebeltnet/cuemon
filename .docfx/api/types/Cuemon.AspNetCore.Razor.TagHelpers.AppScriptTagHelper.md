---
uid: Cuemon.AspNetCore.Razor.TagHelpers.AppScriptTagHelper
example:
- *content
---

The following example demonstrates how to configure and render <xref cref="Cuemon.AspNetCore.Razor.TagHelpers.AppScriptTagHelper"/> with application-scoped options.

```csharp
// Program.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Encodings.Web;
using System.Threading.Tasks;
using Cuemon.AspNetCore.Razor.TagHelpers;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Options;

var options = Options.Create(new AppTagHelperOptions
{
    Scheme = ProtocolUriScheme.Relative,
    BaseUrl = "static.cuemon.net"
});

var tagHelper = new AppScriptTagHelper(options)
{
    Src = "js/app.js",
    Defer = true
};

var context = new TagHelperContext("app-script", new TagHelperAttributeList(), new Dictionary<object, object>(), Guid.NewGuid().ToString("N"));
var output = new TagHelperOutput("app-script", new TagHelperAttributeList(), (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));

await tagHelper.ProcessAsync(context, output);

using var writer = new StringWriter();
output.WriteTo(writer, HtmlEncoder.Default);
Console.WriteLine(writer.ToString());
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="e1171a0920c857e37582759d"><a href="~/run-actions/e1171a0920c857e37582759d/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/e1171a0920c857e37582759d/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
