using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Cuemon.AspNetCore.Authentication.Assets;
using Cuemon.AspNetCore.Http;
using Cuemon.Collections.Generic;
using Cuemon.Extensions.AspNetCore.Authentication;
using Codebelt.Extensions.Xunit;
using Codebelt.Extensions.Xunit.Hosting;
using Codebelt.Extensions.Xunit.Hosting.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Xunit;

namespace Cuemon.AspNetCore.Authentication.Hmac;
public class HmacAuthenticationHandlerTest : Test
{
    private static readonly string AuthenticationScheme = "hmac-unit-test";

    public HmacAuthenticationHandlerTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public async Task HandleAuthenticateAsync_ShouldReturnContent()
    {
        using (var webApp = WebHostTestFactory.Create(services =>
               {
                   services.AddControllers().AddApplicationPart(typeof(FakeController).Assembly);
                   services
                       .AddAuthentication(AuthenticationScheme)
                       .AddHmac(o =>
                       {
                           o.Authenticator = (string clientId, out string clientSecret) =>
                           {
                               clientSecret = null;
                               if (clientId == "Agent-Api")
                               {
                                   clientSecret = "Test";
                                   var cp = new ClaimsPrincipal();
                                   cp.AddIdentity(new ClaimsIdentity(Arguments.Yield(new Claim("Name", "Test Agent")), AuthenticationScheme));
                                   return cp;
                               }
                               return null;
                           };
                           o.AuthenticationScheme = AuthenticationScheme;
                           o.RequireSecureConnection = false;
                       });
               }, app =>
               {
                   app.UseAuthentication();

                   app.UseRouting();

                   app.UseAuthorization();

                   app.UseEndpoints(routes => { routes.MapControllers(); });
               }))
        {
            var client = webApp.Host.GetTestClient();

            client.DefaultRequestHeaders.Add(HeaderNames.Date, DateTime.UtcNow.ToString("R"));
            client.DefaultRequestHeaders.Add(HeaderNames.Host, "www.cuemon.net");
            client.DefaultRequestHeaders.Add(HeaderNames.Accept, "text/plain");

            var result = await client.GetAsync("/fake?test=unit");

            var wwwAuthenticate = result.Headers.WwwAuthenticate.ToString();

            TestOutput.WriteLine("WWW-Authenticate:");
            TestOutput.WriteLine(wwwAuthenticate);

            var hb = new HmacAuthorizationHeaderBuilder(AuthenticationScheme)
                .AddFromRequest(result.RequestMessage)
                .AddClientId("Agent-Api")
                .AddClientSecret("Test")
                .AddCredentialScope("20150830/us-east-1/iam/aws4_request");

            var token = hb.Build().ToString();

            TestOutput.WriteLine(token);

            TestOutput.WriteLine("");
            TestOutput.WriteLine("--- HmacAuthorizationHeaderBuilder ---");
            TestOutput.WriteLine(hb.ToString());


            client.DefaultRequestHeaders.TryAddWithoutValidation(HeaderNames.Authorization, token);

            result = await client.GetAsync("/fake?test=unit");

            Assert.Equal("Unit Test", await result.Content.ReadAsStringAsync());
            Assert.Equal(StatusCodes.Status200OK, (int)result.StatusCode);
        }
    }

    [Fact]
    public async Task HandleAuthenticateAsync_ShouldReturn401WithUnauthorizedMessage_WhenAuthenticatorIsNotProbablySetup()
    {
        using (var webApp = WebHostTestFactory.Create(services =>
               {
                   services.AddAuthorizationResponseHandler();
                   services.AddControllers().AddApplicationPart(typeof(FakeController).Assembly);
                   services
                       .AddAuthentication(AuthenticationScheme)
                       .AddHmac(o =>
                       {
                           o.Authenticator = (string clientId, out string clientSecret) =>
                           {
                               clientSecret = null;
                               return ClaimsPrincipal.Current;
                           };
                           o.AuthenticationScheme = AuthenticationScheme;
                       });
               }, app =>
               {
                   app.UseAuthentication();

                   app.UseRouting();

                   app.UseAuthorization();

                   app.UseEndpoints(routes => { routes.MapControllers(); });
               }))
        {
            var options = webApp.Host.Services.GetRequiredScopedService<IOptionsSnapshot<HmacAuthenticationOptions>>().Get(AuthenticationScheme);
            var client = webApp.Host.GetTestClient();

            client.DefaultRequestHeaders.Add(HeaderNames.Date, DateTime.UtcNow.ToString("R"));
            client.DefaultRequestHeaders.Add(HeaderNames.Host, "www.cuemon.net");

            var result = await client.GetAsync("/fake");

            Assert.Equal(options.UnauthorizedMessage, await result.Content.ReadAsStringAsync());
            Assert.Equal(StatusCodes.Status401Unauthorized, (int)result.StatusCode);

            var wwwAuthenticate = result.Headers.WwwAuthenticate;

            TestOutput.WriteLine(wwwAuthenticate.ToString());

            var hb = new HmacAuthorizationHeaderBuilder(AuthenticationScheme)
                .AddFromRequest(result.RequestMessage)
                .AddClientId("Agent-Api")
                .AddClientSecret("Test")
                .AddCredentialScope("20150830/us-east-1/iam/aws4_request");

            client.DefaultRequestHeaders.TryAddWithoutValidation(HeaderNames.Authorization, hb.Build().ToString());

            result = await client.GetAsync("/fake");

            Assert.Equal(options.UnauthorizedMessage, await result.Content.ReadAsStringAsync());
            Assert.Equal(StatusCodes.Status401Unauthorized, (int)result.StatusCode);
        }
    }

    [Fact]
    public async Task HandleAuthenticateAsync_EnsureAnonymousIsWorking()
    {
        using (var webApp = WebHostTestFactory.Create(services =>
               {
                   services.AddControllers().AddApplicationPart(typeof(FakeController).Assembly);
                   services
                       .AddAuthentication(AuthenticationScheme)
                       .AddHmac(o =>
                       {
                           o.Authenticator = (string clientId, out string clientSecret) =>
                           {
                               clientSecret = null;
                               return ClaimsPrincipal.Current;
                           };
                       });
               }, app =>
               {
                   app.UseAuthentication();

                   app.UseRouting();

                   app.UseAuthorization();

                   app.UseEndpoints(routes => { routes.MapControllers(); });
               }))
        {
            var client = webApp.Host.GetTestClient();

            var result = await client.GetAsync("/fake/anonymous");

            Assert.Equal("Unit Test", await result.Content.ReadAsStringAsync());
            Assert.Equal(StatusCodes.Status200OK, (int)result.StatusCode);
        }
    }

    [Theory]
    [InlineData(Tampering.None, StatusCodes.Status200OK)]
    [InlineData(Tampering.FirstCharacter, StatusCodes.Status401Unauthorized)]
    [InlineData(Tampering.LastCharacter, StatusCodes.Status401Unauthorized)]
    [InlineData(Tampering.UpperCase, StatusCodes.Status401Unauthorized)] // a signature is case-sensitive
    public async Task HandleAuthenticateAsync_ShouldOnlyAuthenticate_WhenSignatureIsIdentical(Tampering tampering, int expected)
    {
        using (var webApp = WebHostTestFactory.Create(services =>
               {
                   services.AddControllers().AddApplicationPart(typeof(FakeController).Assembly);
                   services
                       .AddAuthentication(AuthenticationScheme)
                       .AddHmac(o =>
                       {
                           o.Authenticator = (string clientId, out string clientSecret) =>
                           {
                               clientSecret = "Test";
                               return new ClaimsPrincipal(new ClaimsIdentity(Arguments.Yield(new Claim("Name", "Test Agent")), AuthenticationScheme));
                           };
                           o.AuthenticationScheme = AuthenticationScheme;
                           o.RequireSecureConnection = false;
                       });
               }, app =>
               {
                   app.UseAuthentication();

                   app.UseRouting();

                   app.UseAuthorization();

                   app.UseEndpoints(routes => { routes.MapControllers(); });
               }))
        {
            var client = webApp.Host.GetTestClient();

            client.DefaultRequestHeaders.Add(HeaderNames.Date, DateTime.UtcNow.ToString("R"));
            client.DefaultRequestHeaders.Add(HeaderNames.Host, "www.cuemon.net");
            client.DefaultRequestHeaders.Add(HeaderNames.Accept, "text/plain");

            var result = await client.GetAsync("/fake?test=unit");

            var header = (HmacAuthorizationHeader)new HmacAuthorizationHeaderBuilder(AuthenticationScheme)
                .AddFromRequest(result.RequestMessage)
                .AddClientId("Agent-Api")
                .AddClientSecret("Test")
                .AddCredentialScope("20150830/us-east-1/iam/aws4_request")
                .Build();

            client.DefaultRequestHeaders.TryAddWithoutValidation(HeaderNames.Authorization, header.ToString().Replace(header.Signature, TamperingFactory.Create(header.Signature, tampering)));

            result = await client.GetAsync("/fake?test=unit");

            Assert.Equal(expected, (int)result.StatusCode);
        }
    }

    [Fact]
    public async Task HandleAuthenticateAsync_ShouldLeaveBodyToApplication_WhenAllowSynchronousIoIsDisabled()
    {
        const string body = "{\"text\":\"bl\u00E5b\u00E6r\"}";
        using (var filter = CreateBodyHost(enableBufferingBeforeAuth: false, requireSecureConnection: false, out _))
        {
            var response = await filter.Host.GetTestClient().SendAsync(HmacRequestFactory.CreateSignedPostRequest(body));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(body, await response.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task HandleAuthenticateAsync_ShouldBufferAndAuthenticate_WhenEnableBufferingWasCalledWithoutDraining()
    {
        const string body = "{\"text\":\"bl\u00E5b\u00E6r\"}";
        using (var filter = CreateBodyHost(enableBufferingBeforeAuth: true, requireSecureConnection: false, out _))
        {
            var response = await filter.Host.GetTestClient().SendAsync(HmacRequestFactory.CreateSignedPostRequest(body));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(body, await response.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task HandleAuthenticateAsync_ShouldRejectAlteredBody_AndRewindBody()
    {
        const string body = "{\"text\":\"bl\u00E5b\u00E6r\"}";
        var altered = body.Replace("text", "test");
        long? observedPosition = null;
        string observedBody = null;

        using (var filter = CreateBodyHost(enableBufferingBeforeAuth: false, requireSecureConnection: false, out _, async context =>
               {
                   observedPosition = context.Request.Body.CanSeek ? context.Request.Body.Position : -1;
                   using (var reader = new StreamReader(context.Request.Body, Encoding.UTF8, leaveOpen: true))
                   {
                       observedBody = await reader.ReadToEndAsync();
                   }
               }))
        {
            var request = HmacRequestFactory.CreateSignedPostRequest(body);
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
    [InlineData("empty-base64", true)]
    [InlineData("base64-wrong-case", false)]
    [InlineData("base64-mismatch", false)]
    [InlineData("malformed", false)]
    [InlineData("duplicate-conflicting", false)]
    public async Task HandleAuthenticateAsync_ShouldSupportContentMd5_InHexAndBase64Formats(string format, bool expectedValid)
    {
        var body = format == "empty-base64" ? "" : "{\"text\":\"bl\u00E5b\u00E6r\"}";
        var hash = MD5.HashData(Encoding.UTF8.GetBytes(body));
        long? failedPosition = null;

        using (var filter = CreateBodyHost(enableBufferingBeforeAuth: false, requireSecureConnection: false, out _, context =>
               {
                   failedPosition = context.Request.Body.CanSeek ? context.Request.Body.Position : -1;
                   return Task.CompletedTask;
               }))
        {
            var request = HmacRequestFactory.CreateSignedPostRequest(body);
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
                case "empty-base64":
                    request.Content.Headers.TryAddWithoutValidation(HeaderNames.ContentMD5, Convert.ToBase64String(hash));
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
    [InlineData("HMAC malformed-header", false)]
    [InlineData("HMAC Credential=retired/scope, SignedHeaders=host;date, Signature=abc", false)]
    [InlineData("HMAC Credential=unit/scope, SignedHeaders=host;date, Signature=abc", true)]
    public async Task HandleAuthenticateAsync_ShouldNotBufferBody_WhenRequestDoesNotMatchAuthenticationRequirements(string authorizationHeader, bool requireSecureConnection)
    {
        bool? canSeekAfterAuth = null;

        using (var filter = CreateBodyHost(enableBufferingBeforeAuth: false, requireSecureConnection: requireSecureConnection, out var streamState, context =>
               {
                   canSeekAfterAuth = context.Request.Body.CanSeek;
                   return Task.CompletedTask;
               }, acceptClientId: clientId => clientId == "unit"))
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

    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(OperationCanceledException))]
    public async Task HandleAuthenticateAsync_ShouldReturnFailAndRewindBufferedBytes_WhenBodyDrainThrows(Type exceptionType)
    {
        const string partialBody = "{\"part\":1";
        var partialBytes = Encoding.UTF8.GetBytes(partialBody);
        AuthenticateResult observedResult = null;
        long? observedPosition = null;
        string observedBufferedPrefix = null;

        using (var filter = WebHostTestFactory.Create(services =>
               {
                   services.AddAuthentication(HmacFields.Scheme).AddHmac(o =>
                   {
                       o.RequireSecureConnection = false;
                       o.Authenticator = (string clientId, out string clientSecret) =>
                       {
                           clientSecret = "secret";
                           return new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("name", clientId) }, HmacFields.Scheme));
                       };
                   });
               }, app =>
               {
                   app.Run(async context =>
                   {
                       context.Request.Body = new NonSeekableAsyncOnlyStream(
                           new MemoryStream(partialBytes),
                           failOnAsyncRead: readCount => readCount == 2
                               ? (Exception)Activator.CreateInstance(exceptionType, "Simulated drain failure.")
                               : null);

                       observedResult = await context.AuthenticateAsync();
                       observedPosition = context.Request.Body.CanSeek ? context.Request.Body.Position : -1;
                       var buffer = new byte[partialBytes.Length];
                       var read = await context.Request.Body.ReadAsync(buffer, 0, buffer.Length);
                       observedBufferedPrefix = Encoding.UTF8.GetString(buffer, 0, read);
                       context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                   });
               }))
        {
            var response = await filter.Host.GetTestClient().SendAsync(HmacRequestFactory.CreateSignedPostRequest(partialBody));

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.NotNull(observedResult);
            Assert.False(observedResult.Succeeded);
            var unauthorized = Assert.IsType<UnauthorizedException>(observedResult.Failure);
            Assert.IsType(exceptionType, unauthorized.InnerException);
            Assert.Equal(0L, observedPosition);
            Assert.Equal(partialBody, observedBufferedPrefix);
        }
    }

    [Fact]
    public async Task HandleAuthenticateAsync_ShouldPropagateBadHttpRequestExceptionAndRewindBufferedBytes_WhenBodyExceedsMaxRequestBodySize()
    {
        const string partialBody = "{\"part\":1";
        var partialBytes = Encoding.UTF8.GetBytes(partialBody);
        BadHttpRequestException observedException = null;
        long? observedPosition = null;
        string observedBufferedPrefix = null;

        using (var filter = WebHostTestFactory.Create(services =>
               {
                   services.AddAuthentication(HmacFields.Scheme).AddHmac(o =>
                   {
                       o.RequireSecureConnection = false;
                       o.Authenticator = (string clientId, out string clientSecret) =>
                       {
                           clientSecret = "secret";
                           return new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("name", clientId) }, HmacFields.Scheme));
                       };
                   });
               }, app =>
               {
                   app.Run(async context =>
                   {
                       context.Request.Body = new NonSeekableAsyncOnlyStream(
                           new MemoryStream(partialBytes),
                           failOnAsyncRead: readCount => readCount == 2
                               ? new BadHttpRequestException("Request body too large.", StatusCodes.Status413PayloadTooLarge)
                               : null);

                       observedException = await Assert.ThrowsAsync<BadHttpRequestException>(() => context.AuthenticateAsync());
                       observedPosition = context.Request.Body.CanSeek ? context.Request.Body.Position : -1;
                       var buffer = new byte[partialBytes.Length];
                       var read = await context.Request.Body.ReadAsync(buffer, 0, buffer.Length);
                       observedBufferedPrefix = Encoding.UTF8.GetString(buffer, 0, read);
                       context.Response.StatusCode = observedException.StatusCode;
                   });
               }))
        {
            var response = await filter.Host.GetTestClient().SendAsync(HmacRequestFactory.CreateSignedPostRequest(partialBody));

            Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
            Assert.NotNull(observedException);
            Assert.Equal(StatusCodes.Status413PayloadTooLarge, observedException.StatusCode);
            Assert.Equal(0L, observedPosition);
            Assert.Equal(partialBody, observedBufferedPrefix);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HandleAuthenticateAsync_ShouldPreserveSeekableBodyPosition_WhenCallerAlreadyReadPrefix(bool validSignature)
    {
        const string body = "{\"text\":\"bl\u00E5b\u00E6r\"}";
        var bodyBytes = Encoding.UTF8.GetBytes(body);
        const int prefixLength = 4;
        long? positionAfterAuth = null;
        string remainingBody = null;

        using (var filter = WebHostTestFactory.Create(services =>
               {
                   services.AddAuthentication(HmacFields.Scheme).AddHmac(o =>
                   {
                       o.RequireSecureConnection = false;
                       o.Authenticator = (string clientId, out string clientSecret) =>
                       {
                           clientSecret = "secret";
                           return new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("name", clientId) }, HmacFields.Scheme));
                       };
                   });
               }, app =>
               {
                   app.Run(async context =>
                   {
                       context.Request.Body = new MemoryStream(bodyBytes);
                       var prefix = new byte[prefixLength];
                       var prefixRead = await context.Request.Body.ReadAsync(prefix, 0, prefix.Length);
                       Assert.Equal(prefixLength, prefixRead);

                       var result = await context.AuthenticateAsync();
                       positionAfterAuth = context.Request.Body.Position;
                       using (var reader = new StreamReader(context.Request.Body, Encoding.UTF8, leaveOpen: true))
                       {
                           remainingBody = await reader.ReadToEndAsync();
                       }

                       context.Response.StatusCode = result.Succeeded ? StatusCodes.Status200OK : StatusCodes.Status401Unauthorized;
                   });
               }))
        {
            var request = HmacRequestFactory.CreateSignedPostRequest(validSignature ? body : "{\"text\":\"different\"}");
            var response = await filter.Host.GetTestClient().SendAsync(request);

            Assert.Equal(validSignature ? HttpStatusCode.OK : HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal(prefixLength, positionAfterAuth);
            Assert.Equal(Encoding.UTF8.GetString(bodyBytes, prefixLength, bodyBytes.Length - prefixLength), remainingBody);
        }
    }

    [Theory]
    [InlineData(678, 0)]
    [InlineData(999, 2)]
    public async Task HandleAuthenticateAsync_ShouldAcceptDate_WhenClientHasFractionsOfSecond(int milliseconds, int offsetHours)
    {
        const string body = "{\"text\":\"bl\u00E5b\u00E6r\"}";
        using (var filter = CreateBodyHost(enableBufferingBeforeAuth: false, requireSecureConnection: false, out _))
        {
            var date = new DateTimeOffset(2026, 1, 2, 3, 4, 5, milliseconds, TimeSpan.FromHours(offsetHours));
            var response = await filter.Host.GetTestClient().SendAsync(HmacRequestFactory.CreateSignedPostRequest(body, date: date));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(body, await response.Content.ReadAsStringAsync());
        }
    }

    [Theory]
    [InlineData("?preview")]
    [InlineData("?preview&b=2&all")]
    [InlineData("?b=2&&a=1")]
    [InlineData("?preview&preview")]
    [InlineData("?preview&preview=1")]
    public async Task HandleAuthenticateAsync_ShouldAcceptQuery_WhenNameHasNoValue(string query)
    {
        const string body = "{\"text\":\"bl\u00E5b\u00E6r\"}";
        using (var filter = CreateBodyHost(enableBufferingBeforeAuth: false, requireSecureConnection: false, out _))
        {
            var response = await filter.Host.GetTestClient().SendAsync(HmacRequestFactory.CreateSignedPostRequest(body, query: query));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(body, await response.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task HandleAuthenticateAsync_ShouldNotStoreOptionsInHttpContextItems()
    {
        const string body = "{\"text\":\"bl\u00E5b\u00E6r\"}";
        bool? hasOptionsItem = null;

        using (var filter = WebHostTestFactory.Create(services =>
               {
                   services.AddAuthentication(HmacFields.Scheme).AddHmac(o =>
                   {
                       o.RequireSecureConnection = false;
                       o.Authenticator = (string clientId, out string clientSecret) =>
                       {
                           clientSecret = "secret";
                           return new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("name", clientId) }, HmacFields.Scheme));
                       };
                   });
               }, app =>
               {
                   app.Use(async (context, next) =>
                   {
                       var result = await context.AuthenticateAsync();
                       hasOptionsItem = context.Items.ContainsKey(nameof(HmacAuthenticationOptions));
                       if (result.Succeeded) { await next(); } else { context.Response.StatusCode = StatusCodes.Status401Unauthorized; }
                   });
                   app.Run(async context =>
                   {
                       using (var reader = new StreamReader(context.Request.Body))
                       {
                           await context.Response.WriteAsync(await reader.ReadToEndAsync());
                       }
                   });
               }))
        {
            var response = await filter.Host.GetTestClient().SendAsync(HmacRequestFactory.CreateSignedPostRequest(body));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.False(hasOptionsItem);
        }
    }

    private static IWebHostTest CreateBodyHost(bool enableBufferingBeforeAuth, bool requireSecureConnection, out AsyncOnlyStreamState streamState, Func<HttpContext, Task> onFailedAuth = null, Func<string, bool> acceptClientId = null)
    {
        var state = new AsyncOnlyStreamState();
        streamState = state;
        return WebHostTestFactory.Create(services =>
        {
            services.AddAuthentication(HmacFields.Scheme).AddHmac(o =>
            {
                o.RequireSecureConnection = requireSecureConnection;
                o.Authenticator = (string clientId, out string clientSecret) =>
                {
                    if (acceptClientId != null && !acceptClientId(clientId))
                    {
                        clientSecret = null;
                        return null;
                    }
                    clientSecret = "secret";
                    return new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("name", clientId) }, HmacFields.Scheme));
                };
            });
        }, app =>
        {
            app.Use(async (context, next) =>
            {
                context.Request.Body = new NonSeekableAsyncOnlyStream(context.Request.Body, state);
                if (enableBufferingBeforeAuth)
                {
                    context.Request.EnableBuffering();
                }

                var result = await context.AuthenticateAsync();
                if (result.Succeeded)
                {
                    await next();
                }
                else
                {
                    if (onFailedAuth != null) { await onFailedAuth(context); }
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                }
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
}
