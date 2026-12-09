---
uid: Cuemon.AspNetCore.Http.Headers.UserAgentSentinelMiddleware
example:
- *content
---

The following example demonstrates how to configure `UserAgentSentinelOptions` and invoke <xref cref="Cuemon.AspNetCore.Http.Headers.UserAgentSentinelMiddleware"/> to require an allowed `User-Agent` header on incoming requests.

```csharp
// Program.cs
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Cuemon.AspNetCore.Http.Headers;

await UserAgentSentinelMiddlewareExample.DemonstrateAsync();

namespace Cuemon.AspNetCore.Http.Headers
{
    public static class UserAgentSentinelMiddlewareExample
    {
        public static async Task DemonstrateAsync()
        {
            var options = Options.Create(new UserAgentSentinelOptions
            {
                RequireUserAgentHeader = true,
                ValidateUserAgentHeader = true,
                AllowedUserAgents = new List<string> { "Cuemon-Agent" }
            });

            var middleware = new UserAgentSentinelMiddleware(
                httpContext =>
                {
                    httpContext.Response.StatusCode = StatusCodes.Status200OK;
                    return Task.CompletedTask;
                },
                options);

            var allowedContext = new DefaultHttpContext();
            allowedContext.Request.Headers[HeaderNames.UserAgent] = "Cuemon-Agent";
            await middleware.InvokeAsync(allowedContext);
            Console.WriteLine($"Allowed status: {allowedContext.Response.StatusCode}");

            var missingContext = new DefaultHttpContext();
            try
            {
                await middleware.InvokeAsync(missingContext);
            }
            catch (UserAgentException ex)
            {
                Console.WriteLine($"Missing header rejected: {(int)ex.StatusCode} {ex.Message}");
            }
        }
    }
}
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="b6a99bb9a800e115ed332f68"><a href="~/run-actions/b6a99bb9a800e115ed332f68/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/b6a99bb9a800e115ed332f68/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
