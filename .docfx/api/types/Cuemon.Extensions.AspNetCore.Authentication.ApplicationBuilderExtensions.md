---
uid: Cuemon.Extensions.AspNetCore.Authentication.ApplicationBuilderExtensions
example:
- *content
---

The following example demonstrates how to register and execute the Basic, Digest, and HMAC authentication middleware in ASP.NET Core request pipelines. Each extension configures an independent scheme pipeline and returns its application builder for fluent chaining. The example shows unauthenticated requests rejected by all three pipelines and a valid Basic request reaching the terminal handler with `200 OK`.

```csharp
// Program.cs
using System;
using System.Security.Claims;
using System.Text;
using System.Threading.Tasks;
using Cuemon.AspNetCore.Authentication.Basic;
using Cuemon.AspNetCore.Authentication.Digest;
using Cuemon.AspNetCore.Authentication.Hmac;
using Cuemon.AspNetCore.Http;
using Cuemon.Extensions.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection();
services.AddLogging();
services.AddInMemoryDigestAuthenticationNonceTracker();
services.AddAuthentication("docs")
    .AddScheme<BasicAuthenticationOptions, BasicAuthenticationHandler>(BasicAuthorizationHeader.Scheme, _ => { })
    .AddScheme<DigestAuthenticationOptions, DigestAuthenticationHandler>(DigestAuthorizationHeader.Scheme, _ => { })
    .AddScheme<HmacAuthenticationOptions, HmacAuthenticationHandler>("hmac-docs", _ => { });

using var provider = services.BuildServiceProvider();

var basicApp = new ApplicationBuilder(provider);
var basicBuilder = basicApp.UseBasicAuthentication(options =>
{
    options.Realm = "SecureArea";
    options.Authenticator = (username, password) =>
    {
        if (username == "admin" && password == "secret")
        {
            return new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Name, username) }, "Basic"));
        }

        return null;
    };
    options.RequireSecureConnection = false;
});
basicApp.Run(context =>
{
    context.Response.StatusCode = StatusCodes.Status200OK;
    return Task.CompletedTask;
});

var digestApp = new ApplicationBuilder(provider);
var digestBuilder = digestApp.UseDigestAccessAuthentication(options =>
{
    options.Realm = "SecureArea";
    options.Authenticator = (string username, out string password) =>
    {
        password = "storedPassword";
        return new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Name, username) }, "Digest"));
    };
    options.RequireSecureConnection = false;
});
digestApp.Run(context =>
{
    context.Response.StatusCode = StatusCodes.Status200OK;
    return Task.CompletedTask;
});

var hmacApp = new ApplicationBuilder(provider);
var hmacBuilder = hmacApp.UseHmacAuthentication(options =>
{
    options.AuthenticationScheme = "MyHmac";
    options.Authenticator = (string clientId, out string clientSecret) =>
    {
        clientSecret = "storedSecret";
        return new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Name, clientId) }, "Hmac"));
    };
    options.RequireSecureConnection = false;
});
hmacApp.Run(context =>
{
    context.Response.StatusCode = StatusCodes.Status200OK;
    return Task.CompletedTask;
});

var basicPipeline = basicApp.Build();
var digestPipeline = digestApp.Build();
var hmacPipeline = hmacApp.Build();

var unauthenticated = new DefaultHttpContext { RequestServices = provider };
try
{
    await basicPipeline(unauthenticated);
}
catch (UnauthorizedException ex)
{
    Console.WriteLine($"Basic unauthenticated request rejected: {(int)ex.StatusCode} ({ex.Message})");
}

var authenticated = new DefaultHttpContext { RequestServices = provider };
authenticated.Request.Headers.Authorization = $"Basic {Convert.ToBase64String(Encoding.UTF8.GetBytes("admin:secret"))}";
await basicPipeline(authenticated);
Console.WriteLine($"Basic authenticated request status: {authenticated.Response.StatusCode}");

var digestUnauthenticated = new DefaultHttpContext { RequestServices = provider };
try
{
    await digestPipeline(digestUnauthenticated);
}
catch (UnauthorizedException ex)
{
    Console.WriteLine($"Digest unauthenticated request rejected: {(int)ex.StatusCode}");
}

var hmacUnauthenticated = new DefaultHttpContext { RequestServices = provider };
try
{
    await hmacPipeline(hmacUnauthenticated);
}
catch (UnauthorizedException ex)
{
    Console.WriteLine($"HMAC unauthenticated request rejected: {(int)ex.StatusCode}");
}

Console.WriteLine($"Basic middleware returned the application builder: {ReferenceEquals(basicApp, basicBuilder)}");
Console.WriteLine($"Digest middleware returned the application builder: {ReferenceEquals(digestApp, digestBuilder)}");
Console.WriteLine($"HMAC middleware returned the application builder: {ReferenceEquals(hmacApp, hmacBuilder)}");
Console.WriteLine($"Authenticated user: {authenticated.User.Identity?.Name} (isAuthenticated: {authenticated.User.Identity?.IsAuthenticated})");
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="4e587553ba243f0780a9b91c"><a href="~/run-actions/4e587553ba243f0780a9b91c/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/4e587553ba243f0780a9b91c/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
