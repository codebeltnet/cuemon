---
uid: Cuemon.AspNetCore.Razor.TagHelpers.AppLinkTagHelper
example:
- *content
---

The following example demonstrates how to configure and render <xref cref="Cuemon.AspNetCore.Razor.TagHelpers.AppLinkTagHelper"/> with application-scoped options and cache-busting versioning.

```csharp
// Program.cs
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Encodings.Web;
using System.Threading.Tasks;
using Cuemon.AspNetCore.Configuration;
using Cuemon.AspNetCore.Razor.TagHelpers;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Options;
using MyApp.Examples;

await AppLinkTagHelperExample.DemonstrateAsync();

namespace MyApp.Examples
{
    public static class AppLinkTagHelperExample
    {
        private sealed class StylesheetVersion : ICacheBusting
        {
            public string Version => "1.0.0";
        }

        public static async Task DemonstrateAsync()
        {
            var options = new AppTagHelperOptions
            {
                Scheme = ProtocolUriScheme.Relative,
                BaseUrl = "static.cuemon.net"
            };

            var tagHelper = new AppLinkTagHelper(Options.Create(options), new StylesheetVersion())
            {
                Href = "css/site.css"
            };

            var context = new TagHelperContext("app-link", new TagHelperAttributeList(), new Dictionary<object, object>(), Guid.NewGuid().ToString("N"));
            var output = new TagHelperOutput("app-link", new TagHelperAttributeList(), (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));

            await tagHelper.ProcessAsync(context, output);

            using var writer = new StringWriter();
            output.WriteTo(writer, HtmlEncoder.Default);
            Console.WriteLine(writer.ToString());
        }
    }
}
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="30b8f96471cfd3849f55f50e"><a href="~/run-actions/30b8f96471cfd3849f55f50e/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/30b8f96471cfd3849f55f50e/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
