using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Text;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit;
using Codebelt.Extensions.Xunit.Hosting.AspNetCore;
using Cuemon.AspNetCore.Http;
using Cuemon.Collections.Generic;
using Cuemon.Extensions.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using Xunit;

namespace Cuemon.AspNetCore.Authentication.Basic;

public class BasicAuthorizationHeaderTest : Test
{
    public BasicAuthorizationHeaderTest(ITestOutputHelper output) : base(output)
    {
    }

    [Theory]
    [InlineData("Agent", "Test", "Basic QWdlbnQ6VGVzdA==")]
    [InlineData("synthetic-user", "p@ssw0rd!#", "Basic c3ludGhldGljLXVzZXI6cEBzc3cwcmQhIw==")]
    public void Create_ShouldReadCredentials_WhenAscii(string username, string password, string authorizationHeader)
    {
        var built = new BasicAuthorizationHeaderBuilder()
            .AddUserName(username)
            .AddPassword(password)
            .Build();

        var header = BasicAuthorizationHeader.Create(authorizationHeader);

        Assert.NotNull(header);
        Assert.Equal(username, header.UserName);
        Assert.Equal(password, header.Password);
        Assert.Equal(authorizationHeader, built.ToString());
        Assert.Equal(authorizationHeader, new BasicAuthorizationHeader(username, password).ToString());
    }

    [Theory]
    [InlineData("test", "123\u00A3", "Basic dGVzdDoxMjPCow==")] // RFC 7617 Section 2.1 example
    [InlineData("bl\u00E5b\u00E6r", "gr\u00F8d:\u20AC", "Basic YmzDpWLDpnI6Z3LDuGQ64oKs")]
    [InlineData("\u00C6\u00D8\u00C5", "bl\u00E5b\u00E6rgr\u00F8d", "Basic w4bDmMOFOmJsw6Viw6ZyZ3LDuGQ=")]
    [InlineData("Jos\u00E9", "caf\u00E9-M\u00FCller-stra\u00DFe", "Basic Sm9zw6k6Y2Fmw6ktTcO8bGxlci1zdHJhw59l")]
    [InlineData("\u7528\u6237", "\u5BC6\u7801", "Basic 55So5oi3OuWvhueggQ==")]
    [InlineData("user\U0001F680", "pass\U0001F510", "Basic dXNlcvCfmoA6cGFzc/CflJA=")]
    public void Create_ShouldReadCredentials_WhenUtf8NonAscii(string username, string password, string authorizationHeader)
    {
        var built = new BasicAuthorizationHeaderBuilder()
            .AddUserName(username)
            .AddPassword(password)
            .Build();
        var serialized = built.ToString();

        var payloadBytes = Convert.FromBase64String(serialized.Substring(BasicAuthorizationHeader.Scheme.Length + 1));
        Assert.Equal(Encoding.UTF8.GetBytes($"{username}:{password}"), payloadBytes);
        Assert.False(payloadBytes.Take(3).SequenceEqual(Encoding.UTF8.GetPreamble()));

        var header = BasicAuthorizationHeader.Create(authorizationHeader);

        Assert.NotNull(header);
        Assert.Equal(username, header.UserName);
        Assert.Equal(password, header.Password);
        Assert.Equal(authorizationHeader, serialized);
        Assert.Equal(authorizationHeader, new BasicAuthorizationHeader(username, password).ToString());
    }

    [Theory]
    [InlineData("synthetic-user", "part1:part2")]
    [InlineData("synthetic-user", "part1:part2:part3:part4")]
    [InlineData("bl\u00E5b\u00E6r", "gr\u00F8d:\u00E6:\u00F8:\u00E5:\u20AC")]
    public void Create_ShouldPreserveColonsInPassword(string username, string password)
    {
        var serialized = new BasicAuthorizationHeader(username, password).ToString();

        var header = BasicAuthorizationHeader.Create(serialized);

        Assert.NotNull(header);
        Assert.Equal(username, header.UserName);
        Assert.Equal(password, header.Password);
    }

    [Fact]
    public void Create_ShouldPreserveLeadingUfeffInUserName_AndNotAliasToUnprefixedUserName()
    {
        var unprefixed = new BasicAuthorizationHeaderBuilder()
            .AddUserName("Michael")
            .AddPassword("secret")
            .Build();
        var prefixed = new BasicAuthorizationHeaderBuilder()
            .AddUserName("\uFEFFMichael")
            .AddPassword("secret")
            .Build();

        var manualBomPayload = new byte[] { 0xEF, 0xBB, 0xBF }
            .Concat(Encoding.UTF8.GetBytes("Michael:secret"))
            .ToArray();
        var manualBomHeader = $"Basic {Convert.ToBase64String(manualBomPayload)}";

        Assert.Equal("Basic TWljaGFlbDpzZWNyZXQ=", unprefixed.ToString());
        Assert.Equal("Basic 77u/TWljaGFlbDpzZWNyZXQ=", prefixed.ToString());
        Assert.Equal(prefixed.ToString(), manualBomHeader);
        Assert.NotEqual(unprefixed.ToString(), prefixed.ToString());

        var parsedUnprefixed = BasicAuthorizationHeader.Create(unprefixed.ToString());
        var parsedPrefixed = BasicAuthorizationHeader.Create(prefixed.ToString());
        var parsedManualBom = BasicAuthorizationHeader.Create(manualBomHeader);

        Assert.NotNull(parsedUnprefixed);
        Assert.NotNull(parsedPrefixed);
        Assert.NotNull(parsedManualBom);

        Assert.Equal("Michael", parsedUnprefixed.UserName);
        Assert.Equal("\uFEFFMichael", parsedPrefixed.UserName);
        Assert.Equal("\uFEFFMichael", parsedManualBom.UserName);
        Assert.False(string.Equals(parsedUnprefixed.UserName, parsedPrefixed.UserName, StringComparison.Ordinal));
        Assert.Equal("secret", parsedPrefixed.Password);
    }

    [Theory]
    [InlineData("\uFEFF", "secret")]
    [InlineData("\uFEFFMichael", "secret")]
    [InlineData("Mic\uFEFFhael", "secret")]
    [InlineData("Michael", "\uFEFFsecret")]
    [InlineData("Michael", "sec\uFEFFret")]
    public void Create_ShouldPreserveUfeffAcrossCredentialPositions(string username, string password)
    {
        var serialized = new BasicAuthorizationHeaderBuilder()
            .AddUserName(username)
            .AddPassword(password)
            .Build()
            .ToString();

        var header = BasicAuthorizationHeader.Create(serialized);

        Assert.NotNull(header);
        Assert.True(string.Equals(username, header.UserName, StringComparison.Ordinal));
        Assert.True(string.Equals(password, header.Password, StringComparison.Ordinal));
    }

    [Fact]
    public void Create_ShouldReturnNull_WhenPayloadContainsOnlyUfeffWithoutColon()
    {
        var authorizationHeader = $"Basic {Convert.ToBase64String(new byte[] { 0xEF, 0xBB, 0xBF })}";

        var header = BasicAuthorizationHeader.Create(authorizationHeader);

        Assert.Null(header);
    }

    [Theory]
    [InlineData("synthetic-user:")]
    [InlineData(":synthetic-pass")]
    [InlineData(":")]
    [InlineData("   :synthetic-pass")]
    [InlineData("synthetic-user:   ")]
    public void Create_ShouldReturnNull_WhenUserNameOrPasswordIsEmptyOrWhitespace(string plainCredentials)
    {
        var authorizationHeader = $"Basic {Convert.ToBase64String(Encoding.UTF8.GetBytes(plainCredentials))}";

        var header = BasicAuthorizationHeader.Create(authorizationHeader);

        Assert.Null(header);
    }

    [Theory]
    [InlineData("synthetic-user-without-colon")]
    [InlineData("bl\u00E5b\u00E6r")]
    [InlineData("   ")]
    public void Create_ShouldReturnNull_WhenColonSeparatorIsMissing(string plainCredentials)
    {
        var authorizationHeader = $"Basic {Convert.ToBase64String(Encoding.UTF8.GetBytes(plainCredentials))}";

        var header = BasicAuthorizationHeader.Create(authorizationHeader);

        Assert.Null(header);
    }

    [Theory]
    [InlineData("Basic !!!not-base64!!!")]
    [InlineData("Basic abc")]
    [InlineData("Basic ")]
    public void Create_ShouldReturnNull_WhenCredentialsAreNotValidBase64(string authorizationHeader)
    {
        var header = BasicAuthorizationHeader.Create(authorizationHeader);

        Assert.Null(header);
    }

    [Fact]
    public void Create_ShouldThrowArgumentNullException_WhenAuthorizationHeaderIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => BasicAuthorizationHeader.Create(null));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Bearer dGVzdDoxMjM=")]
    public void Create_ShouldThrowArgumentException_WhenAuthorizationHeaderIsBlankOrWrongScheme(string authorizationHeader)
    {
        Assert.Throws<ArgumentException>(() => BasicAuthorizationHeader.Create(authorizationHeader));
    }

    [Fact]
    public void Constructor_ShouldThrow_WhenUserNameOrPasswordViolatesContract()
    {
        Assert.Throws<ArgumentNullException>(() => new BasicAuthorizationHeader(null, "synthetic-pass"));
        Assert.Throws<ArgumentNullException>(() => new BasicAuthorizationHeader("synthetic-user", null));
        Assert.Throws<ArgumentException>(() => new BasicAuthorizationHeader("", "synthetic-pass"));
        Assert.Throws<ArgumentException>(() => new BasicAuthorizationHeader("   ", "synthetic-pass"));
        Assert.Throws<ArgumentException>(() => new BasicAuthorizationHeader("synthetic-user", ""));
        Assert.Throws<ArgumentException>(() => new BasicAuthorizationHeader("synthetic-user", "   "));
        Assert.Throws<ArgumentException>(() => new BasicAuthorizationHeader("user:name", "synthetic-pass"));
    }

    public static IEnumerable<object[]> InvalidUtf8Payloads()
    {
        // Legacy ISO-8859-1 "user:å" (0xE5)
        yield return new object[] { new byte[] { 0x75, 0x73, 0x65, 0x72, 0x3A, 0xE5 } };
        // Legacy ISO-8859-1 "user:ø" (0xF8)
        yield return new object[] { new byte[] { 0x75, 0x73, 0x65, 0x72, 0x3A, 0xF8 } };
        // Legacy ISO-8859-1 "blåbær:grød"
        yield return new object[] { new byte[] { 0x62, 0x6C, 0xE5, 0x62, 0xE6, 0x72, 0x3A, 0x67, 0x72, 0xF8, 0x64 } };
        // Truncated 2-byte UTF-8 sequence
        yield return new object[] { new byte[] { 0x75, 0x3A, 0xC3 } };
        // Overlong encoding of '/'
        yield return new object[] { new byte[] { 0x75, 0x3A, 0xC0, 0xAF } };
        // Lone continuation byte
        yield return new object[] { new byte[] { 0x75, 0x3A, 0x80 } };
        // UTF-8 encoded UTF-16 surrogate code point (U+D800)
        yield return new object[] { new byte[] { 0x75, 0x3A, 0xED, 0xA0, 0x80 } };
        // Valid UTF-8 BOM followed by invalid UTF-8 byte
        yield return new object[] { new byte[] { 0xEF, 0xBB, 0xBF, 0x75, 0x3A, 0xE5 } };
        // UTF-16 LE BOM + UTF-16 "u:p" (must not trigger BOM-based encoding switch)
        yield return new object[] { new byte[] { 0xFF, 0xFE, 0x75, 0x00, 0x3A, 0x00, 0x70, 0x00 } };
        // UTF-16 BE BOM + UTF-16 "u:p" (must not trigger BOM-based encoding switch)
        yield return new object[] { new byte[] { 0xFE, 0xFF, 0x00, 0x75, 0x00, 0x3A, 0x00, 0x70 } };
    }

    [Theory]
    [MemberData(nameof(InvalidUtf8Payloads))]
    public void Create_ShouldReturnNull_WhenCredentialsContainInvalidUtf8Bytes(byte[] invalidPayload)
    {
        var authorizationHeader = $"Basic {Convert.ToBase64String(invalidPayload)}";

        var header = BasicAuthorizationHeader.Create(authorizationHeader);

        Assert.Null(header);
    }

    [Fact]
    public void Create_ShouldNotAliasInvalidUtf8BytesToLiteralReplacementCharacter()
    {
        var literalReplacementHeader = $"Basic {Convert.ToBase64String(Encoding.UTF8.GetBytes("user:\uFFFD"))}";
        var iso88591AringHeader = $"Basic {Convert.ToBase64String(new byte[] { 0x75, 0x73, 0x65, 0x72, 0x3A, 0xE5 })}";
        var iso88591OslashHeader = $"Basic {Convert.ToBase64String(new byte[] { 0x75, 0x73, 0x65, 0x72, 0x3A, 0xF8 })}";

        var literalHeader = BasicAuthorizationHeader.Create(literalReplacementHeader);
        var aringHeader = BasicAuthorizationHeader.Create(iso88591AringHeader);
        var oslashHeader = BasicAuthorizationHeader.Create(iso88591OslashHeader);

        Assert.NotNull(literalHeader);
        Assert.Equal("user", literalHeader.UserName);
        Assert.Equal("\uFFFD", literalHeader.Password);
        Assert.Null(aringHeader);
        Assert.Null(oslashHeader);
    }

    [Theory]
    [InlineData("Agent", "Test")]
    [InlineData("bl\u00E5b\u00E6r", "gr\u00F8d:\u20AC")]
    [InlineData("Jos\u00E9", "caf\u00E9")]
    [InlineData("\u7528\u6237", "\u5BC6\u7801")]
    [InlineData("user\U0001F680", "pass\U0001F510")]
    public async Task Middleware_ShouldAuthenticate_WhenBuilderProducesUtf8Credentials(string username, string password)
    {
        string receivedUserName = null;
        string receivedPassword = null;

        using (var middleware = WebHostTestFactory.Create(services =>
               {
                   services.Configure<BasicAuthenticationOptions>(o =>
                   {
                       o.Authenticator = (u, p) =>
                       {
                           receivedUserName = u;
                           receivedPassword = p;
                           if (u == username && p == password)
                           {
                               var cp = new ClaimsPrincipal();
                               cp.AddIdentity(new ClaimsIdentity(Arguments.Yield(new Claim("Name", u)), BasicAuthorizationHeader.Scheme));
                               return cp;
                           }
                           return null;
                       };
                       o.RequireSecureConnection = false;
                   });
               }, app =>
               {
                   app.UseBasicAuthentication();
                   app.Run(context =>
                   {
                       context.Response.StatusCode = StatusCodes.Status200OK;
                       return Task.CompletedTask;
                   });
               }))
        {
            var context = middleware.Host.Services.GetRequiredService<IHttpContextAccessor>().HttpContext;
            var pipeline = middleware.Application.Build();

            var authorizationHeader = new BasicAuthorizationHeaderBuilder()
                .AddUserName(username)
                .AddPassword(password)
                .Build()
                .ToString();

            context.Request.Headers.Add(HeaderNames.Authorization, authorizationHeader);

            await pipeline(context);

            Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
            Assert.Equal(username, receivedUserName);
            Assert.Equal(password, receivedPassword);
        }
    }

    [Fact]
    public async Task Middleware_ShouldRejectWith401WithoutInvokingAuthenticator_WhenCredentialsContainInvalidUtf8()
    {
        var authenticatorInvoked = false;

        using (var middleware = WebHostTestFactory.Create(services =>
               {
                   services.Configure<BasicAuthenticationOptions>(o =>
                   {
                       o.Authenticator = (u, p) =>
                       {
                           authenticatorInvoked = true;
                           return null;
                       };
                       o.RequireSecureConnection = false;
                   });
               }, app =>
               {
                   app.UseBasicAuthentication();
                   app.Run(context =>
                   {
                       context.Response.StatusCode = StatusCodes.Status200OK;
                       return Task.CompletedTask;
                   });
               }))
        {
            var context = middleware.Host.Services.GetRequiredService<IHttpContextAccessor>().HttpContext;
            var pipeline = middleware.Application.Build();

            var invalidUtf8Header = $"Basic {Convert.ToBase64String(new byte[] { 0x62, 0x6C, 0xE5, 0x62, 0xE6, 0x72, 0x3A, 0x67, 0x72, 0xF8, 0x64 })}";
            context.Request.Headers.Add(HeaderNames.Authorization, invalidUtf8Header);

            var ue = await Assert.ThrowsAsync<UnauthorizedException>(async () => await pipeline(context));

            Assert.Equal(StatusCodes.Status401Unauthorized, ue.StatusCode);
            Assert.False(authenticatorInvoked);
        }
    }

    [Fact]
    public async Task Middleware_ShouldNotAuthenticateLeadingUfeffPayloadAsUnprefixedUser()
    {
        string receivedUserName = null;

        using (var middleware = WebHostTestFactory.Create(services =>
               {
                   services.Configure<BasicAuthenticationOptions>(o =>
                   {
                       o.Authenticator = (u, p) =>
                       {
                           receivedUserName = u;
                           if (string.Equals(u, "Michael", StringComparison.Ordinal) &&
                               string.Equals(p, "secret", StringComparison.Ordinal))
                           {
                               var cp = new ClaimsPrincipal();
                               cp.AddIdentity(new ClaimsIdentity(Arguments.Yield(new Claim("Name", u)), BasicAuthorizationHeader.Scheme));
                               return cp;
                           }
                           return null;
                       };
                       o.RequireSecureConnection = false;
                   });
               }, app =>
               {
                   app.UseBasicAuthentication();
                   app.Run(context =>
                   {
                       context.Response.StatusCode = StatusCodes.Status200OK;
                       return Task.CompletedTask;
                   });
               }))
        {
            var context = middleware.Host.Services.GetRequiredService<IHttpContextAccessor>().HttpContext;
            var pipeline = middleware.Application.Build();

            var manualBomPayload = new byte[] { 0xEF, 0xBB, 0xBF }
                .Concat(Encoding.UTF8.GetBytes("Michael:secret"))
                .ToArray();
            context.Request.Headers.Add(HeaderNames.Authorization, $"Basic {Convert.ToBase64String(manualBomPayload)}");

            var ue = await Assert.ThrowsAsync<UnauthorizedException>(async () => await pipeline(context));

            Assert.Equal(StatusCodes.Status401Unauthorized, ue.StatusCode);
            Assert.True(string.Equals("\uFEFFMichael", receivedUserName, StringComparison.Ordinal));
        }
    }
}
