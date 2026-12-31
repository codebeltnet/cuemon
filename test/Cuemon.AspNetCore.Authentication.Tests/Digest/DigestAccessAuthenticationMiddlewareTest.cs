using System;
using System.IO;
using System.Security.Claims;
using System.Threading.Tasks;
using Cuemon.AspNetCore.Authentication.Assets;
using Cuemon.AspNetCore.Http;
using Cuemon.Collections.Generic;
using Cuemon.Extensions;
using Cuemon.Extensions.AspNetCore.Authentication;
using Codebelt.Extensions.Xunit;
using Codebelt.Extensions.Xunit.Hosting.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Xunit;

namespace Cuemon.AspNetCore.Authentication.Digest;
public class DigestAccessAuthenticationMiddlewareTest : Test
{
    public DigestAccessAuthenticationMiddlewareTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public async Task InvokeAsync_ShouldNotBeAuthenticated()
    {
        using (var middleware = WebHostTestFactory.Create(services =>
        {
            services.Configure<DigestAuthenticationOptions>(o =>
            {
                o.Authenticator = (string username, out string password) =>
                {
                    if (username == "Agent")
                    {
                        password = "Test";
                        var cp = new ClaimsPrincipal();
                        cp.AddIdentity(new ClaimsIdentity(Arguments.Yield(new Claim("Name", "Test Agent"))));
                        return cp;
                    }
                    password = null;
                    return null;
                };
                o.Realm = "unittest";
                o.RequireSecureConnection = false;
            });
            services.AddFakeHttpContextAccessor(ServiceLifetime.Singleton);
            services.AddInMemoryDigestAuthenticationNonceTracker();
        }, app =>
               {
                   app.UseExceptionMiddleware();
                   app.UseDigestAccessAuthentication();
               }))
        {
            var context = middleware.Host.Services.GetRequiredService<IHttpContextAccessor>().HttpContext;
            var options = middleware.Host.Services.GetRequiredService<IOptions<DigestAuthenticationOptions>>();
            var pipeline = middleware.Application.Build();

            var ue = await Assert.ThrowsAsync<UnauthorizedException>(async () => await pipeline(context));

            Assert.Equal(options.Value.UnauthorizedMessage, ue.Message);
            Assert.Equal(StatusCodes.Status401Unauthorized, ue.StatusCode);

            var wwwAuthenticate = context.Response.Headers[HeaderNames.WWWAuthenticate];

            TestOutput.WriteLine(wwwAuthenticate);
        }
    }

    [Fact]
    public async Task InvokeAsync_ShouldAuthenticateWhenApplyingAuthorizationHeader()
    {
        using (var middleware = WebHostTestFactory.Create(services =>
        {
            services.Configure<DigestAuthenticationOptions>(o =>
            {
                o.Authenticator = (string username, out string password) =>
               {
                   if (username == "Agent")
                   {
                       password = "Test";
                       var cp = new ClaimsPrincipal();
                       cp.AddIdentity(new ClaimsIdentity(Arguments.Yield(new Claim("Name", "Test Agent"))));
                       return cp;
                   }
                   password = null;
                   return null;
               };
                o.Realm = "unittest";
                o.RequireSecureConnection = false;
            });
            services.AddFakeHttpContextAccessor(ServiceLifetime.Singleton);
            services.AddInMemoryDigestAuthenticationNonceTracker();
        }, app =>
               {
                   app.UseDigestAccessAuthentication();
                   app.Run(context =>
                   {
                       context.Response.StatusCode = 200;
                       return Task.CompletedTask;
                   });
               }))
        {
            var context = middleware.Host.Services.GetRequiredService<IHttpContextAccessor>().HttpContext;
            var options = middleware.Host.Services.GetRequiredService<IOptions<DigestAuthenticationOptions>>();
            var pipeline = middleware.Application.Build();

            var ue = await Assert.ThrowsAsync<UnauthorizedException>(async () => await pipeline(context));

            Assert.Equal(options.Value.UnauthorizedMessage, ue.Message);
            Assert.Equal(StatusCodes.Status401Unauthorized, ue.StatusCode);

            var wwwAuthenticate = context.Response.Headers[HeaderNames.WWWAuthenticate];


            TestOutput.WriteLine(wwwAuthenticate);

            var db = new DigestAuthorizationHeaderBuilder(options.Value.DigestAlgorithm)
                .AddRealm(options.Value.Realm)
                .AddUserName("Agent")
                .AddUri("/")
                .AddNc(1)
                .AddCnonce()
                .AddQopAuthentication()
                .AddFromWwwAuthenticateHeader(context.Response.Headers);


            var ha1 = db.ComputeHash1("Test");

            TestOutput.WriteLine(ha1);

            var ha2 = db.ComputeHash2("GET");
            var response = db.ComputeResponse(ha1, ha2);

            db.AddResponse("Test", "GET");

            context.Response.Body = new MemoryStream();
            context.Request.Headers.Add(HeaderNames.Authorization, db.Build().ToString());

            await pipeline(context);

            Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        }
    }

    [Fact]
    public async Task InvokeAsync_ShouldAuthenticateWhenApplyingAuthorizationHeaderNoPlainTextPassword()
    {
        using (var middleware = WebHostTestFactory.Create(services =>
        {
            services.Configure<DigestAuthenticationOptions>(o =>
            {
                o.UseServerSideHa1Storage = true;
                o.Authenticator = (string username, out string password) =>
               {
                   if (username == "Agent")
                   {
                       password = "a69d6da3eea4fa832dc1c0534863988e550e523f1f786c238951b7ec7abf4d57";
                       var cp = new ClaimsPrincipal();
                       cp.AddIdentity(new ClaimsIdentity(Arguments.Yield(new Claim("Name", "Test Agent"))));
                       return cp;
                   }
                   password = null;
                   return null;
               };
                o.Realm = "unittest";
                o.RequireSecureConnection = false;
            });
            services.AddFakeHttpContextAccessor(ServiceLifetime.Singleton);
            services.AddInMemoryDigestAuthenticationNonceTracker();
        }, app =>
               {
                   app.UseDigestAccessAuthentication();
                   app.Run(context =>
                   {
                       context.Response.StatusCode = 200;
                       return Task.CompletedTask;
                   });
               }))
        {
            var context = middleware.Host.Services.GetRequiredService<IHttpContextAccessor>().HttpContext;
            var options = middleware.Host.Services.GetRequiredService<IOptions<DigestAuthenticationOptions>>();
            var pipeline = middleware.Application.Build();

            var ue = await Assert.ThrowsAsync<UnauthorizedException>(async () => await pipeline(context));

            Assert.Equal(options.Value.UnauthorizedMessage, ue.Message);
            Assert.Equal(StatusCodes.Status401Unauthorized, ue.StatusCode);

            var wwwAuthenticate = context.Response.Headers[HeaderNames.WWWAuthenticate];

            TestOutput.WriteLine(wwwAuthenticate);

            var db = new DigestAuthorizationHeaderBuilder(options.Value.DigestAlgorithm)
                .AddRealm(options.Value.Realm)
                .AddUserName("Agent")
                .AddUri("/")
                .AddNc(1)
                .AddCnonce()
                .AddQopAuthentication()
                .AddFromWwwAuthenticateHeader(context.Response.Headers);


            var ha1 = db.ComputeHash1("Test");

            TestOutput.WriteLine(ha1);

            var ha2 = db.ComputeHash2("GET");
            var response = db.ComputeResponse(ha1, ha2);

            db.AddResponse("Test", "GET");

            context.Response.Body = new MemoryStream();
            context.Request.Headers.Add(HeaderNames.Authorization, db.Build().ToString());

            await pipeline(context);

            Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        }
    }

    [Fact]
    public async Task InvokeAsync_ShouldAuthenticateWhenApplyingAuthorizationHeaderWithQopIntegrity()
    {
        using (var middleware = WebHostTestFactory.Create(services =>
        {
            services.Configure<DigestAuthenticationOptions>(o =>
            {
                o.Authenticator = (string username, out string password) =>
               {
                   if (username == "Agent")
                   {
                       password = "Test";
                       var cp = new ClaimsPrincipal();
                       cp.AddIdentity(new ClaimsIdentity(Arguments.Yield(new Claim("Name", "Test Agent"))));
                       return cp;
                   }
                   password = null;
                   return null;
               };
                o.Realm = "unittest";
                o.RequireSecureConnection = false;
            });
            services.AddFakeHttpContextAccessor(ServiceLifetime.Singleton);
            services.AddInMemoryDigestAuthenticationNonceTracker();
        }, app =>
               {
                   app.UseDigestAccessAuthentication();
                   app.Run(context =>
                   {
                       context.Response.StatusCode = 200;
                       return Task.CompletedTask;
                   });
               }))
        {
            var context = middleware.Host.Services.GetRequiredService<IHttpContextAccessor>().HttpContext;
            var options = middleware.Host.Services.GetRequiredService<IOptions<DigestAuthenticationOptions>>();
            var pipeline = middleware.Application.Build();

            var ue = await Assert.ThrowsAsync<UnauthorizedException>(async () => await pipeline(context));

            Assert.Equal(options.Value.UnauthorizedMessage, ue.Message);
            Assert.Equal(StatusCodes.Status401Unauthorized, ue.StatusCode);

            var wwwAuthenticate = context.Response.Headers[HeaderNames.WWWAuthenticate];

            TestOutput.WriteLine(wwwAuthenticate);

            var db = new DigestAuthorizationHeaderBuilder(options.Value.DigestAlgorithm)
                .AddRealm(options.Value.Realm)
                .AddUserName("Agent")
                .AddUri("/")
                .AddNc(1)
                .AddCnonce()
                .AddQopAuthenticationIntegrity()
                .AddFromWwwAuthenticateHeader(context.Response.Headers);

            TestOutput.WriteLine("Body:");

            var entityBody = "test of entityBody in request";

            var ha1 = db.ComputeHash1("Test");

            TestOutput.WriteLine("HA1:");
            TestOutput.WriteLine(ha1);

            var ha2 = db.ComputeHash2("POST", entityBody);
            var response = db.ComputeResponse(ha1, ha2);

            TestOutput.WriteLine("HA2:");
            TestOutput.WriteLine(ha2);

            db.AddResponse("Test", "POST", entityBody);

            context.Request.Method = "POST";
            context.Request.Body = new MemoryStream(entityBody.ToByteArray());
            context.Request.Headers.Add(HeaderNames.Authorization, db.Build().ToString());

            await pipeline(context);

            Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        }
    }

    [Theory]
    [InlineData(Tampering.None, true)]
    [InlineData(Tampering.UpperCase, true)] // hexadecimal digits of a response are not case-sensitive
    [InlineData(Tampering.FirstCharacter, false)]
    [InlineData(Tampering.LastCharacter, false)]
    [InlineData(Tampering.Truncated, false)]
    [InlineData(Tampering.Extended, false)]
    [InlineData(Tampering.NonAscii, false)]
    public async Task InvokeAsync_ShouldOnlyAuthenticate_WhenResponseIsIdentical(Tampering tampering, bool expected)
    {
        await AssertResponseAsync(header => header.ToString().Replace(header.Response, TamperingFactory.Create(header.Response, tampering)), expected);
    }

    [Theory]
    [InlineData(" response=\"\",")]
    [InlineData("")]
    public async Task InvokeAsync_ShouldNotAuthenticate_WhenResponseIsMissing(string replacement)
    {
        await AssertResponseAsync(header => header.ToString().Replace($" response=\"{header.Response}\",", replacement), false);
    }

    private async Task AssertResponseAsync(Func<DigestAuthorizationHeader, string> tamper, bool expected)
    {
        using (var middleware = WebHostTestFactory.Create(services =>
        {
            services.Configure<DigestAuthenticationOptions>(o =>
            {
                o.Authenticator = (string username, out string password) =>
                {
                    password = "Test";
                    return new ClaimsPrincipal(new ClaimsIdentity(Arguments.Yield(new Claim("Name", "Test Agent"))));
                };
                o.RequireSecureConnection = false;
            });
            services.AddFakeHttpContextAccessor(ServiceLifetime.Singleton);
            services.AddInMemoryDigestAuthenticationNonceTracker();
        }, app =>
               {
                   app.UseDigestAccessAuthentication();
                   app.Run(context =>
                   {
                       context.Response.StatusCode = StatusCodes.Status202Accepted;
                       return Task.CompletedTask;
                   });
               }))
        {
            var context = middleware.Host.Services.GetRequiredService<IHttpContextAccessor>().HttpContext;
            var options = middleware.Host.Services.GetRequiredService<IOptions<DigestAuthenticationOptions>>();
            var pipeline = middleware.Application.Build();

            await Assert.ThrowsAsync<UnauthorizedException>(async () => await pipeline(context));

            var header = (DigestAuthorizationHeader)new DigestAuthorizationHeaderBuilder(options.Value.DigestAlgorithm)
                .AddRealm(options.Value.Realm)
                .AddUserName("Agent")
                .AddUri("/")
                .AddNc(1)
                .AddCnonce()
                .AddQopAuthentication()
                .AddFromWwwAuthenticateHeader(context.Response.Headers)
                .AddResponse("Test", "GET")
                .Build();
            var authorization = tamper(header);

            TestOutput.WriteLine(authorization);

            context.Response.Body = new MemoryStream();
            context.Request.Headers.Append(HeaderNames.Authorization, authorization);

            if (expected)
            {
                await pipeline(context);
                Assert.Equal(StatusCodes.Status202Accepted, context.Response.StatusCode);
                Assert.Equal("Test Agent", context.User.FindFirst("Name")!.Value);
            }
            else
            {
                var ue = await Assert.ThrowsAsync<UnauthorizedException>(async () => await pipeline(context));
                Assert.Equal(StatusCodes.Status401Unauthorized, ue.StatusCode);
                Assert.Contains("Unable to authenticate Agent.", ue.ToString());
            }
        }
    }

    [Fact]
    public async Task InvokeAsync_ShouldAcceptEveryNonceCountOnlyOnce()
    {
        using (var middleware = WebHostTestFactory.Create(services =>
        {
            services.Configure<DigestAuthenticationOptions>(o =>
            {
                o.Authenticator = (string username, out string password) =>
                {
                    password = "Test";
                    return new ClaimsPrincipal(new ClaimsIdentity(Arguments.Yield(new Claim("Name", username))));
                };
                o.Realm = "unittest";
                o.RequireSecureConnection = false;
            });
            services.AddFakeHttpContextAccessor(ServiceLifetime.Singleton);
            services.AddInMemoryDigestAuthenticationNonceTracker();
        }, app =>
               {
                   app.UseDigestAccessAuthentication();
                   app.Run(_ => Task.CompletedTask);
               }))
        {
            var context = middleware.Host.Services.GetRequiredService<IHttpContextAccessor>().HttpContext;
            var options = middleware.Host.Services.GetRequiredService<IOptions<DigestAuthenticationOptions>>();
            var pipeline = middleware.Application.Build();
            await Assert.ThrowsAsync<UnauthorizedException>(() => pipeline(context));
            var challenge = new HeaderDictionary { { HeaderNames.WWWAuthenticate, context.Response.Headers[HeaderNames.WWWAuthenticate] } };

            Task SendAsync(int nonceCount)
            {
                var header = new DigestAuthorizationHeaderBuilder(options.Value.DigestAlgorithm)
                    .AddRealm(options.Value.Realm)
                    .AddUserName("Agent")
                    .AddUri("/")
                    .AddNc(nonceCount)
                    .AddCnonce()
                    .AddQopAuthentication()
                    .AddFromWwwAuthenticateHeader(challenge)
                    .AddResponse("Test", "GET")
                    .Build();
                context.Items.Clear();
                context.Request.Body = new MemoryStream();
                context.Request.Headers[HeaderNames.Authorization] = header.ToString();
                return pipeline(context);
            }

            await SendAsync(1);
            await SendAsync(3);
            await SendAsync(2); // concurrent requests can arrive in any order

            await Assert.ThrowsAsync<UnauthorizedException>(() => SendAsync(1));
            await Assert.ThrowsAsync<UnauthorizedException>(() => SendAsync(2));
            await Assert.ThrowsAsync<UnauthorizedException>(() => SendAsync(3));
        }
    }

    [Fact]
    public async Task InvokeAsync_ShouldThrowBadRequestException_WhenUriIsNotTheOneRequested()
    {
        var (sut, authorization) = await CreateAsync();

        var bre = await Assert.ThrowsAsync<BadRequestException>(() => sut.InvokeAsync(CreateContext("/other", authorization), null));
        Assert.Equal(StatusCodes.Status400BadRequest, bre.StatusCode);

        await sut.InvokeAsync(CreateContext("/", authorization), null); // the nonce count was not used
    }

    [Theory]
    [InlineData("http:///")]
    [InlineData("http://example.com/")]
    public async Task InvokeAsync_ShouldThrowBadRequestException_WhenUriIsAbsoluteAndRequestHasNoHost(string uri) // HTTP/1.0 does not require a host
    {
        var (sut, authorization) = await CreateAsync();
        Assert.Contains("uri=\"/\"", authorization);
        var context = CreateContext("/", authorization.Replace("uri=\"/\"", $"uri=\"{uri}\""));
        context.Request.Scheme = "http";

        await Assert.ThrowsAsync<BadRequestException>(() => sut.InvokeAsync(context, null));
    }

    [Fact]
    public async Task InvokeAsync_ShouldThrowUnauthorizedException_WhenRepeatedWithoutNonceTracker()
    {
        var (sut, authorization) = await CreateAsync();
        var context = CreateContext("/", authorization);

        await sut.InvokeAsync(context, null);
        Assert.Equal("Agent", context.User.FindFirst("Name")!.Value);

        var ue = await Assert.ThrowsAsync<UnauthorizedException>(() => sut.InvokeAsync(CreateContext("/", authorization), null));
        Assert.Contains("Nonce replay detected.", ue.ToString());
    }

    private static async Task<(DigestAuthenticationMiddleware Middleware, string Authorization)> CreateAsync()
    {
        var middleware = new DigestAuthenticationMiddleware(_ => Task.CompletedTask, o =>
        {
            o.Authenticator = (string username, out string password) =>
            {
                password = "Test";
                return new ClaimsPrincipal(new ClaimsIdentity(Arguments.Yield(new Claim("Name", username))));
            };
            o.RequireSecureConnection = false;
        });
        var challenge = CreateContext("/", null);
        await Assert.ThrowsAsync<UnauthorizedException>(() => middleware.InvokeAsync(challenge, null));
        return (middleware, new DigestAuthorizationHeaderBuilder(middleware.Options.DigestAlgorithm)
            .AddRealm(middleware.Options.Realm)
            .AddUserName("Agent")
            .AddUri("/")
            .AddNc(1)
            .AddCnonce()
            .AddQopAuthentication()
            .AddFromWwwAuthenticateHeader(challenge.Response.Headers)
            .AddResponse("Test", "GET")
            .Build()
            .ToString());
    }

    private static DefaultHttpContext CreateContext(string path, string authorization)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Get;
        context.Request.Path = path;
        if (authorization != null) { context.Request.Headers[HeaderNames.Authorization] = authorization; }
        return context;
    }
}
