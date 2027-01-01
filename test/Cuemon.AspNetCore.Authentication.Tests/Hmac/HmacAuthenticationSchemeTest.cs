using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Claims;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit;
using Codebelt.Extensions.Xunit.Hosting.AspNetCore;
using Cuemon.AspNetCore.Http;
using Cuemon.Extensions.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Cuemon.AspNetCore.Authentication.Hmac;
public class HmacAuthenticationSchemeTest : Test
{
    public HmacAuthenticationSchemeTest(ITestOutputHelper output) : base(output)
    {
    }

    [Theory]
    [InlineData("partner", "partner:True staff:False")]
    [InlineData("staff", "partner:False staff:True")]
    public async Task HandleAuthenticateAsync_ShouldUseOptionsOfItsOwnScheme(string scheme, string expected)
    {
        using (var filter = WebHostTestFactory.Create(services =>
               {
                   services.AddAuthentication().AddHmac(o => Setup(o, "partner", "partner")).AddHmac(o => Setup(o, "staff", "staff"));
               }, app =>
               {
                   app.Run(async context =>
                   {
                       var partner = await context.AuthenticateAsync("partner");
                       var staff = await context.AuthenticateAsync("staff");
                       await context.Response.WriteAsync($"partner:{partner.Succeeded} staff:{staff.Succeeded}");
                   });
               }))
        {
            var response = await filter.Host.GetTestClient().SendAsync(CreateRequest("/", scheme, scheme));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(expected, await response.Content.ReadAsStringAsync());
        }
    }

    [Theory]
    [InlineData("/", "partner", HttpStatusCode.OK, null)] // the default scheme is not affected by the other
    [InlineData("/staff", "staff", HttpStatusCode.OK, null)]
    [InlineData("/staff", "partner", HttpStatusCode.Unauthorized, "staff")]
    public async Task HandleAuthenticateAsync_ShouldUseOptionsOfSchemeRequiredByEndpoint_WhenAnotherSchemeIsDefault(string path, string scheme, HttpStatusCode expected, string expectedChallenge)
    {
        using (var filter = WebHostTestFactory.Create(services =>
               {
                   services.AddRouting();
                   services.AddAuthorization();
                   services.AddAuthentication("partner").AddHmac(o => Setup(o, "partner", "partner")).AddHmac(o => Setup(o, "staff", "staff"));
               }, app =>
               {
                   app.UseRouting();
                   app.UseAuthentication();
                   app.UseAuthorization();
                   app.UseEndpoints(routes =>
                   {
                       routes.MapGet("/", context => context.Response.WriteAsync(context.User.Identity.Name)).RequireAuthorization();
                       routes.MapGet("/staff", context => context.Response.WriteAsync(context.User.Identity.Name)).RequireAuthorization(new AuthorizeAttribute { AuthenticationSchemes = "staff" });
                   });
               }))
        {
            var response = await filter.Host.GetTestClient().SendAsync(CreateRequest(path, scheme, scheme));

            Assert.Equal(expected, response.StatusCode);
            Assert.Equal(expectedChallenge, response.Headers.WwwAuthenticate.SingleOrDefault()?.ToString());
            Assert.Equal(expected == HttpStatusCode.OK ? scheme : "", await response.Content.ReadAsStringAsync());
        }
    }

    [Theory]
    [InlineData("/", "partner", HttpStatusCode.OK)] // accepted by the first middleware, which is the only one
    [InlineData("/staff", "staff", HttpStatusCode.OK)]
    [InlineData("/staff", "partner", HttpStatusCode.Unauthorized)]
    public async Task InvokeAsync_ShouldUseItsOwnOptions_WhenPrecededByAnotherMiddleware(string path, string clientId, HttpStatusCode expected)
    {
        using (var filter = WebHostTestFactory.Create(_ => { }, app =>
               {
                   app.Use(async (context, next) =>
                   {
                       try
                       {
                           await next(context);
                       }
                       catch (UnauthorizedException ex)
                       {
                           context.Response.StatusCode = ex.StatusCode;
                       }
                   });
                   app.UseHmacAuthentication(o => Setup(o, HmacFields.Scheme, "partner", "staff"));
                   app.UseWhen(context => context.Request.Path == "/staff", branch => branch.UseHmacAuthentication(o => Setup(o, HmacFields.Scheme, "staff")));
                   app.Run(context => context.Response.WriteAsync(context.User.Identity.Name));
               }))
        {
            var response = await filter.Host.GetTestClient().SendAsync(CreateRequest(path, HmacFields.Scheme, clientId));

            Assert.Equal(expected, response.StatusCode);
            Assert.Equal(expected == HttpStatusCode.OK ? clientId : "", await response.Content.ReadAsStringAsync());
        }
    }

    [Theory]
    [InlineData("/", "partner", HttpStatusCode.OK, null)]
    [InlineData("/staff", "staff", HttpStatusCode.OK, null)]
    [InlineData("/staff", "partner", HttpStatusCode.Unauthorized, "staff")]
    public async Task HandleAuthenticateAsync_ShouldPreserveBodyAndUseOwnOptions_WhenMultipleSchemesEvaluateSequentiallyWithBody(string path, string scheme, HttpStatusCode expected, string expectedChallenge)
    {
        const string body = "{\"text\":\"bl\u00E5b\u00E6r\"}";
        using (var filter = WebHostTestFactory.Create(services =>
               {
                   services.AddRouting();
                   services.AddAuthorization();
                   services.AddAuthentication("partner").AddHmac(o => Setup(o, "partner", "partner")).AddHmac(o => Setup(o, "staff", "staff"));
               }, app =>
               {
                   app.Use(async (context, next) =>
                   {
                       context.Request.Body = new NonSeekableAsyncOnlyStream(context.Request.Body);
                       await next(context);
                   });
                   app.UseRouting();
                   app.UseAuthentication();
                   app.UseAuthorization();
                   app.UseEndpoints(routes =>
                   {
                       routes.MapPost("/", EchoUserAndBodyAsync).RequireAuthorization();
                       routes.MapPost("/staff", EchoUserAndBodyAsync).RequireAuthorization(new AuthorizeAttribute { AuthenticationSchemes = "staff" });
                   });
               }))
        {
            var response = await filter.Host.GetTestClient().SendAsync(CreatePostRequest(path, scheme, scheme, body));

            Assert.Equal(expected, response.StatusCode);
            Assert.Equal(expectedChallenge, response.Headers.WwwAuthenticate.SingleOrDefault()?.ToString());
            Assert.Equal(expected == HttpStatusCode.OK ? $"{scheme}:{body}" : "", await response.Content.ReadAsStringAsync());
        }
    }

    [Theory]
    [InlineData("/", "partner", HttpStatusCode.OK)]
    [InlineData("/staff", "staff", HttpStatusCode.OK)]
    [InlineData("/staff", "partner", HttpStatusCode.Unauthorized)]
    public async Task InvokeAsync_ShouldPreserveBodyAndUseOwnOptions_WhenPrecededByAnotherMiddlewareWithBody(string path, string clientId, HttpStatusCode expected)
    {
        const string body = "{\"text\":\"bl\u00E5b\u00E6r\"}";
        using (var filter = WebHostTestFactory.Create(_ => { }, app =>
               {
                   app.Use(async (context, next) =>
                   {
                       context.Request.Body = new NonSeekableAsyncOnlyStream(context.Request.Body);
                       try
                       {
                           await next(context);
                       }
                       catch (UnauthorizedException ex)
                       {
                           context.Response.StatusCode = ex.StatusCode;
                       }
                   });
                   app.UseHmacAuthentication(o => Setup(o, HmacFields.Scheme, "partner", "staff"));
                   app.UseWhen(context => context.Request.Path == "/staff", branch => branch.UseHmacAuthentication(o => Setup(o, HmacFields.Scheme, "staff")));
                   app.Run(EchoUserAndBodyAsync);
               }))
        {
            var response = await filter.Host.GetTestClient().SendAsync(CreatePostRequest(path, HmacFields.Scheme, clientId, body));

            Assert.Equal(expected, response.StatusCode);
            Assert.Equal(expected == HttpStatusCode.OK ? $"{clientId}:{body}" : "", await response.Content.ReadAsStringAsync());
        }
    }

    [Theory]
    [InlineData("partner", "partner:True staff:False")]
    [InlineData("staff", "partner:False staff:True")]
    public async Task HandleAuthenticateAsync_ShouldPreserveBodyAndUseOwnOptions_WhenSameHeaderSchemeEvaluatesSequentially(string clientId, string expectedAuth)
    {
        const string body = "{\"text\":\"bl\u00E5b\u00E6r\"}";
        using (var filter = WebHostTestFactory.Create(services =>
               {
                   services.AddAuthentication()
                       .AddScheme<HmacAuthenticationOptions, HmacAuthenticationHandler>("partner", o => Setup(o, HmacFields.Scheme, "partner"))
                       .AddScheme<HmacAuthenticationOptions, HmacAuthenticationHandler>("staff", o => Setup(o, HmacFields.Scheme, "staff"));
               }, app =>
               {
                   app.Use(async (context, next) =>
                   {
                       context.Request.Body = new NonSeekableAsyncOnlyStream(context.Request.Body);
                       await next(context);
                   });
                   app.Run(async context =>
                   {
                       var partner = await context.AuthenticateAsync("partner");
                       var staff = await context.AuthenticateAsync("staff");
                       using (var reader = new StreamReader(context.Request.Body, Encoding.UTF8))
                       {
                           var received = await reader.ReadToEndAsync();
                           await context.Response.WriteAsync($"partner:{partner.Succeeded} staff:{staff.Succeeded}|{received}");
                       }
                   });
               }))
        {
            var response = await filter.Host.GetTestClient().SendAsync(CreatePostRequest("/", HmacFields.Scheme, clientId, body));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal($"{expectedAuth}|{body}", await response.Content.ReadAsStringAsync());
        }
    }

    private static async Task EchoUserAndBodyAsync(HttpContext context)
    {
        using (var reader = new StreamReader(context.Request.Body, Encoding.UTF8))
        {
            await context.Response.WriteAsync($"{context.User.Identity.Name}:{await reader.ReadToEndAsync()}");
        }
    }

    private static HttpRequestMessage CreatePostRequest(string path, string scheme, string clientId, string body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"http://localhost{path}")
        {
            Content = new StringContent(body, Encoding.UTF8)
        };
        request.Headers.Host = "localhost";
        request.Headers.Date = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        request.Headers.TryAddWithoutValidation("Authorization", new HmacAuthorizationHeaderBuilder(scheme)
            .AddFromRequest(request)
            .AddClientId(clientId)
            .AddClientSecret(clientId)
            .AddCredentialScope("scope")
            .Build().ToString());
        return request;
    }

    private sealed class NonSeekableAsyncOnlyStream : Stream
    {
        private readonly Stream _inner;

        public NonSeekableAsyncOnlyStream(Stream inner)
        {
            _inner = inner;
        }

        public override bool CanRead => _inner.CanRead;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush() => throw new NotSupportedException();

        public override int Read(byte[] buffer, int offset, int count)
        {
            throw new InvalidOperationException("Synchronous operations are disallowed. Call ReadAsync or set AllowSynchronousIO to true instead.");
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            return _inner.ReadAsync(buffer, offset, count, cancellationToken);
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            return _inner.ReadAsync(buffer, cancellationToken);
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private static HttpRequestMessage CreateRequest(string path, string scheme, string clientId)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, $"http://localhost{path}");
        request.Headers.Host = "localhost";
        request.Headers.Date = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        request.Headers.TryAddWithoutValidation("Authorization", new HmacAuthorizationHeaderBuilder(scheme)
            .AddFromRequest(request)
            .AddClientId(clientId)
            .AddClientSecret(clientId)
            .AddCredentialScope("scope")
            .Build().ToString());
        return request;
    }

    private static void Setup(HmacAuthenticationOptions options, string scheme, params string[] clientIds)
    {
        options.AuthenticationScheme = scheme;
        options.RequireSecureConnection = false;
        options.Authenticator = (string clientId, out string clientSecret) =>
        {
            var isKnown = clientIds.Contains(clientId);
            clientSecret = isKnown ? clientId : null;
            return isKnown ? new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Name, clientId) }, scheme)) : null;
        };
    }
}
