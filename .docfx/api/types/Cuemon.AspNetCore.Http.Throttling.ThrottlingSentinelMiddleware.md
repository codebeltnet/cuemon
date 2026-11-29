---
uid: Cuemon.AspNetCore.Http.Throttling.ThrottlingSentinelMiddleware
example:
- *content
---

The following example demonstrates how to configure `ThrottlingSentinelOptions` and invoke <xref cref="Cuemon.AspNetCore.Http.Throttling.ThrottlingSentinelMiddleware"/> with `MemoryThrottlingCache` to enforce rate limiting across requests.

```csharp
// Program.cs
using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Cuemon.AspNetCore.Http.Throttling;

await ThrottlingSentinelMiddlewareExample.DemonstrateAsync();

namespace Cuemon.AspNetCore.Http.Throttling
{
    public static class ThrottlingSentinelMiddlewareExample
    {
        public static async Task DemonstrateAsync()
        {
            var options = Options.Create(new ThrottlingSentinelOptions
            {
                ContextResolver = _ => "client-1",
                Quota = new ThrottleQuota(1, TimeSpan.FromMinutes(1))
            });

            var cache = new MemoryThrottlingCache();
            var middleware = new ThrottlingSentinelMiddleware(
                httpContext =>
                {
                    httpContext.Response.StatusCode = StatusCodes.Status200OK;
                    return Task.CompletedTask;
                },
                options);

            var first = new DefaultHttpContext();
            await middleware.InvokeAsync(first, cache);
            Console.WriteLine($"First status: {first.Response.StatusCode}, Limit: {first.Response.Headers[options.Value.RateLimitHeaderName]}");

            var second = new DefaultHttpContext();
            try
            {
                await middleware.InvokeAsync(second, cache);
            }
            catch (TooManyRequestsException ex)
            {
                Console.WriteLine($"Second throttled: {(int)ex.StatusCode} {ex.Message}");
            }
        }
    }
}
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="3092eb7f46e214405ee45dc7"><a href="~/run-actions/3092eb7f46e214405ee45dc7/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/3092eb7f46e214405ee45dc7/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
