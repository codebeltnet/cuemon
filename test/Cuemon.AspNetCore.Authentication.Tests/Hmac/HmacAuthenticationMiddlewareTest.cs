using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Cuemon.AspNetCore.Authentication.Assets;
using Cuemon.AspNetCore.Http;
using Cuemon.Collections.Generic;
using Cuemon.Extensions.AspNetCore.Authentication;
using Codebelt.Extensions.Xunit;
using Codebelt.Extensions.Xunit.Hosting.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Xunit;

namespace Cuemon.AspNetCore.Authentication.Hmac;
public class HmacAuthenticationMiddlewareTest : Test
{
    public HmacAuthenticationMiddlewareTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public async Task InvokeAsync_ShouldAuthenticateWhenApplyingAuthorizationHeader()
    {
        using (var middleware = WebHostTestFactory.Create(services =>
        {
            services.Configure<HmacAuthenticationOptions>(o =>
            {
                o.Authenticator = (string clientId, out string clientSecret) =>
                {
                    clientSecret = null;
                    if (clientId == "Agent-Api")
                    {
                        clientSecret = "Test";
                        var cp = new ClaimsPrincipal();
                        cp.AddIdentity(new ClaimsIdentity(Arguments.Yield(new Claim("Name", "Test Agent"))));
                        return cp;
                    }
                    return null;
                };
                o.RequireSecureConnection = false;
            });
        }, app =>
               {
                   app.UseHmacAuthentication();
                   app.Run(context =>
                   {
                       context.Response.StatusCode = 200;
                       return Task.CompletedTask;
                   });
               }))
        {
            var context = middleware.Host.Services.GetRequiredService<IHttpContextAccessor>().HttpContext;
            var options = middleware.Host.Services.GetRequiredService<IOptions<HmacAuthenticationOptions>>();
            var pipeline = middleware.Application.Build();

            var ue = await Assert.ThrowsAsync<UnauthorizedException>(async () => await pipeline(context));

            Assert.Equal(options.Value.UnauthorizedMessage, ue.Message);
            Assert.Equal(StatusCodes.Status401Unauthorized, ue.StatusCode);

            var wwwAuthenticate = context.Response.Headers[HeaderNames.WWWAuthenticate];


            TestOutput.WriteLine(wwwAuthenticate);

            context.Request.Host = new HostString("www.cuemon.net");
            context.Request.Headers.Add(HeaderNames.Date, context.Response.Headers[HeaderNames.Date]);

            var hb = new HmacAuthorizationHeaderBuilder()
                .AddFromRequest(context.Request)
                .AddClientId("Agent-Api")
                .AddClientSecret("Test")
                .AddCredentialScope("20150830/us-east-1/iam/aws4_request");

            var hmacHeader = hb.Build();

            TestOutput.WriteLine(hmacHeader.ToString());
            TestOutput.WriteLine("");
            TestOutput.WriteLine("--- HmacAuthorizationHeaderBuilder ---");
            TestOutput.WriteLine(hb.ToString());

            context.Request.Headers.Add(HeaderNames.Authorization, hmacHeader.ToString());

            await pipeline(context);

            Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        }
    }

    [Theory]
    [InlineData(Tampering.None, true)]
    [InlineData(Tampering.FirstCharacter, false)]
    [InlineData(Tampering.LastCharacter, false)]
    [InlineData(Tampering.Truncated, false)]
    [InlineData(Tampering.Extended, false)]
    [InlineData(Tampering.UpperCase, false)] // a signature is case-sensitive
    [InlineData(Tampering.NonAscii, false)]
    public async Task InvokeAsync_ShouldOnlyAuthenticate_WhenSignatureIsIdentical(Tampering tampering, bool expected)
    {
        using (var middleware = WebHostTestFactory.Create(services =>
        {
            services.Configure<HmacAuthenticationOptions>(o =>
            {
                o.Authenticator = (string clientId, out string clientSecret) =>
                {
                    clientSecret = "Test";
                    return new ClaimsPrincipal(new ClaimsIdentity(Arguments.Yield(new Claim("Name", "Test Agent"))));
                };
                o.RequireSecureConnection = false;
            });
        }, app =>
               {
                   app.UseHmacAuthentication();
                   app.Run(context =>
                   {
                       context.Response.StatusCode = StatusCodes.Status202Accepted;
                       return Task.CompletedTask;
                   });
               }))
        {
            var context = middleware.Host.Services.GetRequiredService<IHttpContextAccessor>().HttpContext;
            var pipeline = middleware.Application.Build();

            context.Request.Host = new HostString("www.cuemon.net");
            context.Request.Headers.Append(HeaderNames.Date, DateTime.UtcNow.ToString("R"));

            var header = (HmacAuthorizationHeader)new HmacAuthorizationHeaderBuilder()
                .AddFromRequest(context.Request)
                .AddClientId("Agent-Api")
                .AddClientSecret("Test")
                .AddCredentialScope("20150830/us-east-1/iam/aws4_request")
                .Build();

            context.Request.Headers.Append(HeaderNames.Authorization, header.ToString().Replace(header.Signature, TamperingFactory.Create(header.Signature, tampering)));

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
                Assert.Contains("Unable to authenticate Agent-Api.", ue.ToString());
            }
        }
    }

    [Fact]
    public async Task InvokeAsync_ShouldLeaveBodyToApplication_WhenAllowSynchronousIoIsDisabled()
    {
        const string body = "{\"text\":\"bl\u00E5b\u00E6r\"}";
        using (var filter = CreateBodyHost(requireSecureConnection: false, out _))
        {
            var response = await filter.Host.GetTestClient().SendAsync(CreateSignedPostRequest(body));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(body, await response.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task InvokeAsync_ShouldRejectAlteredBody_AndRewindBody()
    {
        const string body = "{\"text\":\"bl\u00E5b\u00E6r\"}";
        var altered = body.Replace("text", "test");
        long? observedPosition = null;
        string observedBody = null;

        using (var filter = CreateBodyHost(requireSecureConnection: false, out _, async context =>
               {
                   observedPosition = context.Request.Body.CanSeek ? context.Request.Body.Position : -1;
                   using (var reader = new StreamReader(context.Request.Body, Encoding.UTF8, leaveOpen: true))
                   {
                       observedBody = await reader.ReadToEndAsync();
                   }
               }))
        {
            var request = CreateSignedPostRequest(body);
            request.Content = new StringContent(altered, Encoding.UTF8);

            var response = await filter.Host.GetTestClient().SendAsync(request);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal(0L, observedPosition);
            Assert.Equal(altered, observedBody);
        }
    }

    [Theory]
    [InlineData("hex-lower", true)]
    [InlineData("hex-upper", true)]
    [InlineData("base64", true)]
    [InlineData("base64-padded", true)]
    [InlineData("base64-wrong-case", false)]
    [InlineData("base64-mismatch", false)]
    [InlineData("malformed", false)]
    [InlineData("duplicate-conflicting", false)]
    public async Task InvokeAsync_ShouldSupportContentMd5_InHexAndBase64Formats(string format, bool expectedValid)
    {
        const string body = "{\"text\":\"bl\u00E5b\u00E6r\"}";
        var hash = MD5.HashData(Encoding.UTF8.GetBytes(body));
        long? failedPosition = null;

        using (var filter = CreateBodyHost(requireSecureConnection: false, out _, context =>
               {
                   failedPosition = context.Request.Body.CanSeek ? context.Request.Body.Position : -1;
                   return Task.CompletedTask;
               }))
        {
            var request = CreateSignedPostRequest(body);
            switch (format)
            {
                case "hex-lower":
                    request.Content.Headers.TryAddWithoutValidation(HeaderNames.ContentMD5, Convert.ToHexString(hash).ToLowerInvariant());
                    break;
                case "hex-upper":
                    request.Content.Headers.TryAddWithoutValidation(HeaderNames.ContentMD5, Convert.ToHexString(hash));
                    break;
                case "base64":
                    request.Content.Headers.TryAddWithoutValidation(HeaderNames.ContentMD5, Convert.ToBase64String(hash));
                    break;
                case "base64-padded":
                    request.Content.Headers.TryAddWithoutValidation(HeaderNames.ContentMD5, $" {Convert.ToBase64String(hash)} ");
                    break;
                case "base64-wrong-case":
                    request.Content.Headers.TryAddWithoutValidation(HeaderNames.ContentMD5, Convert.ToBase64String(hash).ToLowerInvariant());
                    break;
                case "base64-mismatch":
                    request.Content.Headers.TryAddWithoutValidation(HeaderNames.ContentMD5, Convert.ToBase64String(MD5.HashData(new byte[1])));
                    break;
                case "malformed":
                    request.Content.Headers.TryAddWithoutValidation(HeaderNames.ContentMD5, "not-a-valid-md5");
                    break;
                case "duplicate-conflicting":
                    request.Content.Headers.TryAddWithoutValidation(HeaderNames.ContentMD5, new[] { Convert.ToBase64String(hash), Convert.ToBase64String(MD5.HashData(new byte[1])) });
                    break;
            }

            var response = await filter.Host.GetTestClient().SendAsync(request);

            if (expectedValid)
            {
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                Assert.Equal(body, await response.Content.ReadAsStringAsync());
            }
            else
            {
                Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
                Assert.Equal(0L, failedPosition);
            }
        }
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("Basic dXNlcjpwYXNz", false)]
    [InlineData("HMAC2 Credential=unit/scope, SignedHeaders=host;date, Signature=abc", false)]
    [InlineData("HMAC", false)]
    [InlineData("HMAC Credential=unit/scope, SignedHeaders=host;date, Signature=abc", true)]
    public async Task InvokeAsync_ShouldNotBufferBody_WhenRequestDoesNotMatchAuthenticationRequirements(string authorizationHeader, bool requireSecureConnection)
    {
        bool? canSeekAfterAuth = null;

        using (var filter = CreateBodyHost(requireSecureConnection: requireSecureConnection, out var streamState, context =>
               {
                   canSeekAfterAuth = context.Request.Body.CanSeek;
                   return Task.CompletedTask;
               }))
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "http://localhost/echo")
            {
                Content = new StringContent("{\"text\":\"untouched\"}", Encoding.UTF8)
            };
            request.Headers.Host = "localhost";
            request.Headers.Date = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
            if (authorizationHeader != null)
            {
                request.Headers.TryAddWithoutValidation(HeaderNames.Authorization, authorizationHeader);
            }

            var response = await filter.Host.GetTestClient().SendAsync(request);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.False(canSeekAfterAuth);
            Assert.False(streamState.SyncReadCalled);
            Assert.False(streamState.AsyncReadCalled);
        }
    }

    [Fact]
    public async Task InvokeAsync_ShouldAcceptDate_WhenClientHasFractionsOfSecond()
    {
        const string body = "{\"text\":\"bl\u00E5b\u00E6r\"}";
        using (var filter = CreateBodyHost(requireSecureConnection: false, out _))
        {
            var date = new DateTimeOffset(2026, 1, 2, 3, 4, 5, 678, TimeSpan.Zero);
            var response = await filter.Host.GetTestClient().SendAsync(CreateSignedPostRequest(body, date: date));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(body, await response.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task InvokeAsync_ShouldNotStoreOptionsInHttpContextItems()
    {
        const string body = "{\"text\":\"bl\u00E5b\u00E6r\"}";
        bool? hasOptionsItem = null;

        using (var filter = WebHostTestFactory.Create(_ => { }, app =>
               {
                   app.UseHmacAuthentication(o =>
                   {
                       o.RequireSecureConnection = false;
                       o.Authenticator = (string clientId, out string clientSecret) =>
                       {
                           clientSecret = "secret";
                           return new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("name", clientId) }, HmacFields.Scheme));
                       };
                   });
                   app.Run(async context =>
                   {
                       hasOptionsItem = context.Items.ContainsKey(nameof(HmacAuthenticationOptions));
                       using (var reader = new StreamReader(context.Request.Body))
                       {
                           await context.Response.WriteAsync(await reader.ReadToEndAsync());
                       }
                   });
               }))
        {
            var response = await filter.Host.GetTestClient().SendAsync(CreateSignedPostRequest(body));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.False(hasOptionsItem);
        }
    }

    private static HttpRequestMessage CreateSignedPostRequest(string body, DateTimeOffset? date = null, string query = "?a=1")
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "http://localhost/echo" + query)
        {
            Content = new StringContent(body, Encoding.UTF8)
        };
        request.Headers.Host = "localhost";
        request.Headers.Date = date ?? new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var header = new HmacAuthorizationHeaderBuilder()
            .AddFromRequest(request)
            .AddClientId("unit")
            .AddClientSecret("secret")
            .AddCredentialScope("scope")
            .Build();
        request.Headers.TryAddWithoutValidation(HeaderNames.Authorization, header.ToString());
        return request;
    }

    private static IWebHostTest CreateBodyHost(bool requireSecureConnection, out AsyncOnlyStreamState streamState, Func<HttpContext, Task> onUnauthorized = null)
    {
        var state = new AsyncOnlyStreamState();
        streamState = state;
        return WebHostTestFactory.Create(_ => { }, app =>
        {
            app.Use(async (context, next) =>
            {
                context.Request.Body = new NonSeekableAsyncOnlyStream(context.Request.Body, state);
                try
                {
                    await next(context);
                }
                catch (UnauthorizedException ex)
                {
                    if (onUnauthorized != null) { await onUnauthorized(context); }
                    context.Response.StatusCode = ex.StatusCode;
                }
            });
            app.UseHmacAuthentication(o =>
            {
                o.RequireSecureConnection = requireSecureConnection;
                o.Authenticator = (string clientId, out string clientSecret) =>
                {
                    clientSecret = "secret";
                    return new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("name", clientId) }, HmacFields.Scheme));
                };
            });
            app.Run(async context =>
            {
                using (var reader = new StreamReader(context.Request.Body, Encoding.UTF8))
                {
                    await context.Response.WriteAsync(await reader.ReadToEndAsync());
                }
            });
        });
    }

    private sealed class AsyncOnlyStreamState
    {
        public bool SyncReadCalled { get; set; }
        public bool AsyncReadCalled { get; set; }
    }

    private sealed class NonSeekableAsyncOnlyStream : Stream
    {
        private readonly Stream _inner;
        private readonly AsyncOnlyStreamState _state;

        public NonSeekableAsyncOnlyStream(Stream inner, AsyncOnlyStreamState state)
        {
            _inner = inner;
            _state = state;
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
            _state.SyncReadCalled = true;
            throw new InvalidOperationException("Synchronous operations are disallowed. Call ReadAsync or set AllowSynchronousIO to true instead.");
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            _state.AsyncReadCalled = true;
            return _inner.ReadAsync(buffer, offset, count, cancellationToken);
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            _state.AsyncReadCalled = true;
            return _inner.ReadAsync(buffer, cancellationToken);
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
