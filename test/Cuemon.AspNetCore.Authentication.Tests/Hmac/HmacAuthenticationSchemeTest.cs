using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Claims;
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
