---
uid: Cuemon.AspNetCore.Mvc.Filters.Cacheable.HttpCacheableFilter
example:
- *content
---

The following example requires `Cuemon.AspNetCore.Mvc` and `Cuemon.Extensions.AspNetCore.Mvc` and shows how to register and exercise <xref cref="Cuemon.AspNetCore.Mvc.Filters.Cacheable.HttpCacheableFilter"/> in an ASP.NET Core MVC `WebApplication`. It registers the filter globally with `AddHttpCacheable`, configures a private, revalidating `CacheControl` policy together with `AddEntityTagHeader` and `AddLastModifiedHeader` via `AddHttpCacheableOptions`, and sends a `GET /articles` request whose controller wraps the response content with `WithCacheableHeaders`. As the outcome, the action executes once and the `200 OK` response emits `Cache-Control`, `ETag`, and `Last-Modified` headers alongside the unwrapped response body.

```csharp
// Program.cs
using System;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Cuemon.Extensions.AspNetCore.Mvc;
using Cuemon.Extensions.AspNetCore.Mvc.Filters;
using Cuemon.Extensions.AspNetCore.Mvc.Filters.Cacheable;
using Cuemon.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using MyApp.Examples;

var builder = WebApplication.CreateBuilder();
builder.Services.AddControllers(options =>
{
    options.Filters.AddHttpCacheable();
}).AddHttpCacheableOptions(options =>
{
    options.CacheControl = new CacheControlHeaderValue
    {
        Private = true,
        MustRevalidate = true,
        MaxAge = TimeSpan.FromSeconds(60)
    };
    options.Filters.AddEntityTagHeader();
    options.Filters.AddLastModifiedHeader();
});

await using var app = builder.Build();
app.Urls.Add("http://127.0.0.1:0");
app.MapControllers();

await app.StartAsync();
try
{
    using var client = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
    using var response = await client.GetAsync("/articles");
    response.EnsureSuccessStatusCode();
    Console.WriteLine($"Status: {(int)response.StatusCode} {response.StatusCode}");
    Console.WriteLine($"Cache-Control: {response.Headers.CacheControl}");
    Console.WriteLine($"ETag: {response.Headers.ETag}");
    Console.WriteLine($"Last-Modified: {response.Content.Headers.LastModified:R}");
    Console.WriteLine($"Body: {await response.Content.ReadAsStringAsync()}");
}
finally
{
    await app.StopAsync();
}

namespace MyApp.Examples
{
    [ApiController]
    [Route("articles")]
    public sealed class ArticlesController : ControllerBase
    {
        [HttpGet]
        public IActionResult GetArticle()
        {
            return Ok("Hello, Cacheable!".WithCacheableHeaders(options =>
            {
                options.TimestampProvider = _ => new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
                options.ChangedTimestampProvider = _ => new DateTime(2025, 1, 2, 12, 0, 0, DateTimeKind.Utc);
                options.ChecksumProvider = content => HashFactory.CreateFnv64().ComputeHash(content).GetBytes();
                options.WeakChecksumProvider = _ => false;
            }));
        }
    }
}
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="4e15a43bcf7a581ef89f2881"><a href="~/run-actions/4e15a43bcf7a581ef89f2881/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/4e15a43bcf7a581ef89f2881/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
