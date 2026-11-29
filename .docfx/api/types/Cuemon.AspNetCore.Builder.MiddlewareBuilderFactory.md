---
uid: Cuemon.AspNetCore.Builder.MiddlewareBuilderFactory
example:
- *content
---

The following example demonstrates how to register a custom middleware in an ASP.NET Core `WebApplication` pipeline using `MiddlewareBuilderFactory`, attach a timing response header safely with `Response.OnStarting` before calling `Next`, and send an HTTP request to observe the response header and body.

```csharp
// Program.cs
using System;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Cuemon.AspNetCore;
using Cuemon.AspNetCore.Builder;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using MyApp.Examples;

await MiddlewareBuilderFactoryExample.DemonstrateAsync();

namespace MyApp.Examples
{
    public class TimingMiddleware : Middleware
    {
        public TimingMiddleware(RequestDelegate next) : base(next) { }

        public override async Task InvokeAsync(HttpContext context)
        {
            var sw = Stopwatch.StartNew();
            context.Response.OnStarting(() =>
            {
                sw.Stop();
                context.Response.Headers["X-Elapsed-Ms"] = sw.ElapsedMilliseconds.ToString();
                return Task.CompletedTask;
            });

            await Next(context);
            Console.WriteLine($"Executed {context.Request.Path} in {sw.ElapsedMilliseconds} ms");
        }
    }

    public static class MiddlewareBuilderFactoryExample
    {
        public static async Task DemonstrateAsync()
        {
            var builder = WebApplication.CreateBuilder();
            await using var app = builder.Build();
            app.Urls.Add("http://127.0.0.1:0");

            MiddlewareBuilderFactory.UseMiddleware<TimingMiddleware>(app);
            app.Run(httpContext => httpContext.Response.WriteAsync("OK"));

            await app.StartAsync();
            try
            {
                using var client = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
                using var response = await client.GetAsync("/orders");
                response.EnsureSuccessStatusCode();
                Console.WriteLine($"Status: {(int)response.StatusCode} {response.StatusCode}");
                Console.WriteLine($"X-Elapsed-Ms: {string.Join(", ", response.Headers.GetValues("X-Elapsed-Ms"))}");
                Console.WriteLine($"Body: {await response.Content.ReadAsStringAsync()}");
            }
            finally
            {
                await app.StopAsync();
            }
        }
    }
}
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="033e1a7408fdb6dee08091e8"><a href="~/run-actions/033e1a7408fdb6dee08091e8/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/033e1a7408fdb6dee08091e8/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
