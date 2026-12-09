---
uid: Cuemon.AspNetCore.Razor.TagHelpers.AppImageTagHelper
example:
- *content
---

`AppImageTagHelper` renders an HTML `<img>` element whose `src` is resolved from application-scoped `AppTagHelperOptions`. This example configures `AppTagHelperOptions` with `ProtocolUriScheme.Relative` and `BaseUrl = "static.cuemon.net"`, constructs an `AppImageTagHelper` with `Src = "images/logo.svg"` and `Alt = "Codebelt logo"`, and invokes `ProcessAsync` with a `TagHelperContext` and `TagHelperOutput` to write and print the rendered `<img>` tag.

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

await AppImageTagHelperExample.DemonstrateAsync();

namespace MyApp.Examples
{
    public static class AppImageTagHelperExample
    {
        public static async Task DemonstrateAsync()
        {
            var options = Options.Create(new AppTagHelperOptions
            {
                Scheme = ProtocolUriScheme.Relative,
                BaseUrl = "static.cuemon.net"
            });

            var tagHelper = new AppImageTagHelper(options)
            {
                Src = "images/logo.svg",
                Alt = "Codebelt logo"
            };

            var context = new TagHelperContext("app-img", new TagHelperAttributeList(), new Dictionary<object, object>(), Guid.NewGuid().ToString("N"));
            var output = new TagHelperOutput("app-img", new TagHelperAttributeList(), (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));

            await tagHelper.ProcessAsync(context, output);

            using var writer = new StringWriter();
            output.WriteTo(writer, HtmlEncoder.Default);
            Console.WriteLine(writer.ToString());
        }
    }
}
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="0e3da63b6d003087d3725546"><a href="~/run-actions/0e3da63b6d003087d3725546/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/0e3da63b6d003087d3725546/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
