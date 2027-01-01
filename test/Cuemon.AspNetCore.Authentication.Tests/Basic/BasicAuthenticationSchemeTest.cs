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

namespace Cuemon.AspNetCore.Authentication.Basic;
public class BasicAuthenticationSchemeTest : Test
{
    public BasicAuthenticationSchemeTest(ITestOutputHelper output) : base(output)
    {
    }

    [Theory]
    [InlineData("partner", "partner:True staff:False")]
    [InlineData("staff", "partner:False staff:True")]
    public async Task HandleAuthenticateAsync_ShouldUseOptionsOfItsOwnScheme(string userName, string expected)
    {
        using (var filter = WebHostTestFactory.Create(services =>
               {
                   services.AddAuthentication()
                       .AddScheme<BasicAuthenticationOptions, BasicAuthenticationHandler>("partner", o => Setup(o, "partner", "partner"))
                       .AddScheme<BasicAuthenticationOptions, BasicAuthenticationHandler>("staff", o => Setup(o, "staff", "staff"));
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
            var response = await filter.Host.GetTestClient().SendAsync(CreateRequest("/", userName));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(expected, await response.Content.ReadAsStringAsync());
        }
    }

    [Theory]
    [InlineData("/", "partner", HttpStatusCode.OK, null)] // the default scheme is not affected by the other
    [InlineData("/staff", "staff", HttpStatusCode.OK, null)]
    [InlineData("/staff", "partner", HttpStatusCode.Unauthorized, "Basic realm=\"staff\"")]
    public async Task HandleAuthenticateAsync_ShouldUseOptionsOfSchemeRequiredByEndpoint_WhenAnotherSchemeIsDefault(string path, string userName, HttpStatusCode expected, string expectedChallenge)
    {
        using (var filter = WebHostTestFactory.Create(services =>
               {
                   services.AddRouting();
                   services.AddAuthorization();
                   services.AddAuthentication("partner")
                       .AddScheme<BasicAuthenticationOptions, BasicAuthenticationHandler>("partner", o => Setup(o, "partner", "partner"))
                       .AddScheme<BasicAuthenticationOptions, BasicAuthenticationHandler>("staff", o => Setup(o, "staff", "staff"));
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
            var response = await filter.Host.GetTestClient().SendAsync(CreateRequest(path, userName));

            Assert.Equal(expected, response.StatusCode);
            Assert.Equal(expectedChallenge, response.Headers.WwwAuthenticate.SingleOrDefault()?.ToString());
            Assert.Equal(expected == HttpStatusCode.OK ? userName : "", await response.Content.ReadAsStringAsync());
        }
    }

    [Theory]
    [InlineData("/", "partner", HttpStatusCode.OK)] // accepted by the first middleware, which is the only one
    [InlineData("/staff", "staff", HttpStatusCode.OK)]
    [InlineData("/staff", "partner", HttpStatusCode.Unauthorized)]
    public async Task InvokeAsync_ShouldUseItsOwnOptions_WhenPrecededByAnotherMiddleware(string path, string userName, HttpStatusCode expected)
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
                   app.UseBasicAuthentication(o => Setup(o, "site", "partner", "staff"));
                   app.UseWhen(context => context.Request.Path == "/staff", branch => branch.UseBasicAuthentication(o => Setup(o, "staff", "staff")));
                   app.Run(context => context.Response.WriteAsync(context.User.Identity.Name));
               }))
        {
            var response = await filter.Host.GetTestClient().SendAsync(CreateRequest(path, userName));

            Assert.Equal(expected, response.StatusCode);
            Assert.Equal(expected == HttpStatusCode.OK ? userName : "", await response.Content.ReadAsStringAsync());
        }
    }

    private static HttpRequestMessage CreateRequest(string path, string userName)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, $"http://localhost{path}");
        request.Headers.TryAddWithoutValidation("Authorization", new BasicAuthorizationHeaderBuilder()
            .AddUserName(userName)
            .AddPassword("Test")
            .Build().ToString());
        return request;
    }

    private static void Setup(BasicAuthenticationOptions options, string realm, params string[] userNames)
    {
        options.Realm = realm;
        options.RequireSecureConnection = false;
        options.Authenticator = (userName, password) => userNames.Contains(userName) && password == "Test"
            ? new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Name, userName) }, realm))
            : null;
    }
}
