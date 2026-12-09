---
uid: Cuemon.AspNetCore.Razor.TagHelpers.CdnLinkTagHelper
example:
- *content
---

`CdnLinkTagHelper` renders an HTML `<link>` element whose `href` is resolved from CDN-specific `CdnTagHelperOptions`. This example configures `CdnTagHelperOptions` with `ProtocolUriScheme.Https` and `BaseUrl = "nblcdn.net"`, constructs a `CdnLinkTagHelper` with `Href = "packages/fontawesome/5.15.3/css/all.css"`, and invokes `ProcessAsync` with a `TagHelperContext` and `TagHelperOutput` to write and print the rendered `<link>` tag.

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
using MyApp.Examples;

await CdnLinkTagHelperExample.DemonstrateAsync();

namespace MyApp.Examples
{
    public static class CdnLinkTagHelperExample
    {
        public static async Task DemonstrateAsync()
        {
            var options = Options.Create(new CdnTagHelperOptions
            {
                Scheme = ProtocolUriScheme.Https,
                BaseUrl = "nblcdn.net"
            });

            var tagHelper = new CdnLinkTagHelper(options)
            {
                Href = "packages/fontawesome/5.15.3/css/all.css"
            };

            var context = new TagHelperContext("cdn-link", new TagHelperAttributeList(), new Dictionary<object, object>(), Guid.NewGuid().ToString("N"));
            var output = new TagHelperOutput("cdn-link", new TagHelperAttributeList(), (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));

            await tagHelper.ProcessAsync(context, output);

            using var writer = new StringWriter();
            output.WriteTo(writer, HtmlEncoder.Default);
            Console.WriteLine(writer.ToString());
        }
    }
}
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="7885d806fcf1cdca31aec130"><a href="~/run-actions/7885d806fcf1cdca31aec130/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/7885d806fcf1cdca31aec130/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
