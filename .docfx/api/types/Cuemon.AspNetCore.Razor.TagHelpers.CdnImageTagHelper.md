---
uid: Cuemon.AspNetCore.Razor.TagHelpers.CdnImageTagHelper
example:
- *content
---

The following example demonstrates how to configure and render `CdnImageTagHelper` with CDN-specific options and cache-busting versioning.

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

await CdnImageTagHelperExample.DemonstrateAsync();

namespace MyApp.Examples
{
    public static class CdnImageTagHelperExample
    {
        private sealed class AssetVersion : ICacheBusting
        {
            public string Version => "2.1.0";
        }

        public static async Task DemonstrateAsync()
        {
            var settings = new CdnTagHelperOptions
            {
                Scheme = ProtocolUriScheme.Https,
                BaseUrl = "nblcdn.net"
            };

            var tagHelper = new CdnImageTagHelper(Options.Create(settings), new AssetVersion())
            {
                Src = "images/logo.svg",
                Alt = "Codebelt logo"
            };

            var context = new TagHelperContext("cdn-img", new TagHelperAttributeList(), new Dictionary<object, object>(), Guid.NewGuid().ToString("N"));
            var output = new TagHelperOutput("cdn-img", new TagHelperAttributeList(), (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));

            await tagHelper.ProcessAsync(context, output);

            using var writer = new StringWriter();
            output.WriteTo(writer, HtmlEncoder.Default);
            Console.WriteLine(writer.ToString());
        }
    }
}
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="c3c675df38a2940bce722471"><a href="~/run-actions/c3c675df38a2940bce722471/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/c3c675df38a2940bce722471/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
