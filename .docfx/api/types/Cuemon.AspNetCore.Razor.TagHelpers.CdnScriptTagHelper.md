---
uid: Cuemon.AspNetCore.Razor.TagHelpers.CdnScriptTagHelper
example:
- *content
---

The following example demonstrates how to configure and render `CdnScriptTagHelper` with CDN-specific options and cache-busting versioning.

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

await CdnScriptTagHelperExample.DemonstrateAsync();

namespace MyApp.Examples
{
    public static class CdnScriptTagHelperExample
    {
        private sealed class ScriptVersion : ICacheBusting
        {
            public string Version => "1.0.0";
        }

        public static async Task DemonstrateAsync()
        {
            var options = Options.Create(new CdnTagHelperOptions
            {
                Scheme = ProtocolUriScheme.Https,
                BaseUrl = "nblcdn.net"
            });

            var tagHelper = new CdnScriptTagHelper(options, new ScriptVersion())
            {
                Src = "packages/fontawesome/5.15.3/js/all.js",
                Defer = true
            };

            var context = new TagHelperContext("cdn-script", new TagHelperAttributeList(), new Dictionary<object, object>(), Guid.NewGuid().ToString("N"));
            var output = new TagHelperOutput("cdn-script", new TagHelperAttributeList(), (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));

            await tagHelper.ProcessAsync(context, output);

            using var writer = new StringWriter();
            output.WriteTo(writer, HtmlEncoder.Default);
            Console.WriteLine(writer.ToString());
        }
    }
}
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="04316fbe907146ef8657a322"><a href="~/run-actions/04316fbe907146ef8657a322/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/04316fbe907146ef8657a322/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
