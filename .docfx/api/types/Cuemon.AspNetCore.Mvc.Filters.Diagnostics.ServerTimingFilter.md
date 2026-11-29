---
uid: Cuemon.AspNetCore.Mvc.Filters.Diagnostics.ServerTimingFilter
example:
- *content
---

The following example requires `Cuemon.AspNetCore.Mvc` and `Cuemon.Extensions.AspNetCore`, and registers <xref cref="Cuemon.AspNetCore.Mvc.Filters.Diagnostics.ServerTimingFilter"/> globally in an ASP.NET Core MVC `WebApplication` via `options.Filters.Add<ServerTimingFilter>()` with `Development` hosting, `AddServerTiming`, and `UseTimeMeasureProfiler = true`. Sending a `GET /orders` request executes `OrdersController.GetOrdersAsync` through the MVC filter pipeline and emits a `Server-Timing` response header with the recorded action duration alongside the `200 OK` response body.

```csharp
// Program.cs
using System;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Cuemon.AspNetCore.Diagnostics;
using Cuemon.AspNetCore.Mvc.Filters.Diagnostics;
using Cuemon.Extensions.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using MyApp.Examples;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    EnvironmentName = Environments.Development
});
builder.Services.AddServerTiming(options =>
{
    options.UseTimeMeasureProfiler = true;
});
builder.Services.AddControllers(options =>
{
    options.Filters.Add<ServerTimingFilter>();
});

await using var app = builder.Build();
app.Urls.Add("http://127.0.0.1:0");
app.MapControllers();

await app.StartAsync();
try
{
    using var client = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };
    using var response = await client.GetAsync("/orders");
    response.EnsureSuccessStatusCode();
    Console.WriteLine($"Status: {(int)response.StatusCode} {response.StatusCode}");
    Console.WriteLine($"{ServerTiming.HeaderName}: {string.Join(", ", response.Headers.GetValues(ServerTiming.HeaderName))}");
    Console.WriteLine($"Body: {await response.Content.ReadAsStringAsync()}");
}
finally
{
    await app.StopAsync();
}

namespace MyApp.Examples
{
    [ApiController]
    [Route("orders")]
    public sealed class OrdersController : ControllerBase
    {
        [HttpGet]
        public async Task<IActionResult> GetOrdersAsync()
        {
            await Task.Delay(25);
            return Ok("Orders processed");
        }
    }
}
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="da3052199037f756994d5ae2"><a href="~/run-actions/da3052199037f756994d5ae2/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/da3052199037f756994d5ae2/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
