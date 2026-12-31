using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit;
using Codebelt.Extensions.Xunit.Hosting.AspNetCore;
using Cuemon.Extensions.AspNetCore.Authentication;
using Cuemon.Extensions.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Cuemon.AspNetCore.Authentication.Digest;
/// <summary>
/// Tests the server-side guarantees of RFC 7616 by means of a client that does not rely on <see cref="DigestAuthorizationHeaderBuilder"/>.
/// </summary>
public class DigestAccessAuthenticationConformanceTest : Test
{
    public DigestAccessAuthenticationConformanceTest(ITestOutputHelper output) : base(output)
    {
    }

    [Theory]
    [InlineData(DigestCryptoAlgorithm.Md5, "MD5", "8ca523f5e9506fed4657c9700eebdbec")]
    [InlineData(DigestCryptoAlgorithm.Sha256, "SHA-256", "753927fa0e85d155564e2e272a28d1802ca10daf4496794697cf8db5856cb6c1")]
    public void ComputeResponse_ShouldMatchExampleOfRfc7616(DigestCryptoAlgorithm algorithm, string name, string expected) // https://www.rfc-editor.org/rfc/rfc7616#section-3.9.1
    {
        var sut = new DigestAuthorizationHeaderBuilder(algorithm)
            .AddUserName("Mufasa")
            .AddRealm("http-auth@example.org")
            .AddUri("/dir/index.html")
            .AddNc(1)
            .AddCnonce("f2/wE4q74E6zIJEtWaHKaf5wv/H5QzzpXusqGemxURZJ")
            .AddQopAuthentication()
            .AddOrUpdate(DigestFields.Nonce, "7ypf/xlj9XXwfDPEoM4URrv/xwf94BcCAzFZH4GiTo0v")
            .AddOrUpdate(DigestFields.Opaque, "FQhe/qaU925kfnzjCev0ciny7QMkPqMAFRtzCUYo5tdS")
            .AddOrUpdate(DigestFields.Algorithm, name)
            .AddResponse("Circle of Life", "GET")
            .Build();

        Assert.Equal(expected, sut.Response);
        Assert.Equal(expected, new Credentials(DigestAuthorizationHeader.Create(sut.ToString())) { Password = "Circle of Life" }.ComputeResponse("GET", null));
    }

    [Theory]
    [InlineData(DigestCryptoAlgorithm.Md5, "auth")]
    [InlineData(DigestCryptoAlgorithm.Md5, "auth-int")]
    [InlineData(DigestCryptoAlgorithm.Md5Session, "auth")]
    [InlineData(DigestCryptoAlgorithm.Sha256, "auth")]
    [InlineData(DigestCryptoAlgorithm.Sha256, "auth-int")]
    [InlineData(DigestCryptoAlgorithm.Sha256Session, "auth")]
    [InlineData(DigestCryptoAlgorithm.Sha256Session, "auth-int")]
    public async Task Request_ShouldBeAuthenticated_WhenCredentialsAreValid(DigestCryptoAlgorithm algorithm, string qop)
    {
        using (var server = CreateServer(o => o.DigestAlgorithm = algorithm))
        {
            var credentials = await server.ChallengeAsync("/fake/path%20one?a=1&b=%C3%A6");
            credentials.Qop = qop;

            Assert.Equal(HttpStatusCode.OK, await server.SendAsync(credentials));
        }
    }

    [Theory]
    [InlineData(DigestCryptoAlgorithm.Md5)]
    [InlineData(DigestCryptoAlgorithm.Md5Session)]
    [InlineData(DigestCryptoAlgorithm.Sha256)]
    [InlineData(DigestCryptoAlgorithm.Sha256Session)]
    public async Task HttpClient_ShouldBeAuthenticated_WhenCredentialsAreValid(DigestCryptoAlgorithm algorithm)
    {
        using (var host = new HostBuilder().ConfigureWebHost(builder => Configure(builder.UseKestrelCore().UseUrls("http://127.0.0.1:0"), o => o.DigestAlgorithm = algorithm)).Build())
        {
            await host.StartAsync(TestContext.Current.CancellationToken);
            var address = new Uri(host.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>().Addresses.Single());
            using (var handler = new SocketsHttpHandler { Credentials = new CredentialCache { { address, "Digest", new NetworkCredential("Agent", "Test") } } })
            using (var client = new HttpClient(handler) { BaseAddress = address })
            {
                var body = new byte[] { 0, 255, 10, 200 };

                for (var i = 0; i < 3; i++)
                {
                    Assert.Equal("Agent:0", await client.GetStringAsync("/fake?a=1&b=2", TestContext.Current.CancellationToken));
                    using (var response = await client.PostAsync("/fake", new ByteArrayContent(body), TestContext.Current.CancellationToken))
                    {
                        Assert.Equal("Agent:4", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
                    }
                }
                await host.StopAsync(TestContext.Current.CancellationToken);
            }
        }
    }

    [Fact]
    public async Task Request_ShouldBeRejected_WhenNonceWasNotIssuedByServer()
    {
        using (var server = CreateServer())
        {
            var credentials = await server.ChallengeAsync("/fake");
            var issued = credentials.Nonce;
            var encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{DateTime.UtcNow:u}:{new string('a', 64)}"));

            foreach (var nonce in new[]
                     {
                         encoded,
                         Convert.ToBase64String(Encoding.UTF8.GetBytes($"{DateTime.UtcNow.AddYears(50):u}:{new string('a', 64)}")),
                         new DigestAuthenticationOptions().NonceGenerator(DateTime.UtcNow, "no-entity-tag", new byte[32]),
                         "not base64",
                         "a",
                         encoded + issued.Substring(issued.Length / 2),
                         issued.Substring(0, issued.Length - 1) + (issued[issued.Length - 1] == '0' ? '1' : '0'),
                         issued.ToUpperInvariant()
                     })
            {
                credentials.Nonce = nonce;
                credentials.NonceCount++;
                Assert.Equal(HttpStatusCode.Unauthorized, await server.SendAsync(credentials));
            }

            credentials.Nonce = issued;
            Assert.Equal(HttpStatusCode.OK, await server.SendAsync(credentials));
        }
    }

    [Fact]
    public async Task Request_ShouldBeRejected_WhenNonceWasIssuedForAnotherRealmOrSecret()
    {
        var secret = RandomNumberGenerator.GetBytes(32);
        using (var origin = CreateServer(o => o.NonceSecret = () => secret))
        using (var sameSecret = CreateServer(o => o.NonceSecret = () => secret))
        using (var otherSecret = CreateServer(o => o.NonceSecret = () => new byte[32]))
        using (var otherRealm = CreateServer(o =>
        {
            o.NonceSecret = () => secret;
            o.Realm = "other";
        }))
        {
            var credentials = await origin.ChallengeAsync("/fake");

            Assert.Equal(HttpStatusCode.OK, await sameSecret.SendAsync(credentials)); // instances that share a secret accept the nonce of each other
            Assert.Equal(HttpStatusCode.Unauthorized, await otherSecret.SendAsync(credentials));
            credentials.Realm = "other";
            Assert.Equal(HttpStatusCode.Unauthorized, await otherRealm.SendAsync(credentials));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Request_ShouldBeRejectedAsStale_WhenNonceHasExpired(bool useCustomNonce)
    {
        using (var server = CreateServer(o =>
        {
            var generator = o.NonceGenerator;
            o.NonceGenerator = (_, entityTag, secret) => useCustomNonce ? $"custom {Guid.NewGuid():N}" : generator(DateTime.UtcNow.AddMinutes(-1), entityTag, secret);
            if (useCustomNonce) { o.NonceExpiredParser = (nonce, _) => nonce.StartsWith("custom", StringComparison.Ordinal); }
        }))
        {
            var credentials = await server.ChallengeAsync("/fake");

            Assert.Equal(HttpStatusCode.Unauthorized, await server.SendAsync(credentials));
            Assert.Contains("stale=true", server.LastChallenge);
        }
    }

    [Theory]
    [InlineData(false)] // not Base64; the default parser cannot read it and leaves it to others to decide
    [InlineData(true)]
    public async Task Request_ShouldBeAuthenticated_WhenNonceGeneratorIsCustomized(bool useCustomParser)
    {
        var nonce = Guid.NewGuid().ToString("D");
        using (var server = CreateServer(o =>
        {
            o.NonceGenerator = (_, _, _) => nonce;
            o.NonceSecret = () => null; // of no concern to a generator that does not use it
            if (useCustomParser) { o.NonceExpiredParser = (value, _) => value != nonce; }
        }))
        {
            var credentials = await server.ChallengeAsync("/fake");

            Assert.Equal(nonce, credentials.Nonce);
            Assert.Equal(HttpStatusCode.OK, await server.SendAsync(credentials));
            Assert.Equal(HttpStatusCode.Unauthorized, await server.SendAsync(credentials));
        }
    }

    [Theory]
    [InlineData(-30, true)] // the clock of the server that issued the nonce is ahead
    [InlineData(-90, false)]
    [InlineData(25, true)]
    [InlineData(35, false)]
    public async Task Request_ShouldOnlyBeAuthenticated_WhenTimestampOfCustomNonceIsValid(int ageInSeconds, bool expected)
    {
        var clock = new ManualTimeProvider();
        using (var server = CreateServer(o =>
        {
            var generator = o.NonceGenerator;
            o.TimeProvider = clock;
            o.NonceGenerator = (timestamp, entityTag, secret) => generator(timestamp, entityTag, secret);
        }))
        {
            var credentials = await server.ChallengeAsync("/fake");
            clock.Advance(TimeSpan.FromSeconds(ageInSeconds));

            Assert.Equal(expected ? HttpStatusCode.OK : HttpStatusCode.Unauthorized, await server.SendAsync(credentials));
        }
    }

    [Theory]
    [InlineData("SHA-256", "MD5")]
    [InlineData("SHA-256", "SHA-256-sess")]
    [InlineData("SHA-256", null)] // equivalent to MD5
    [InlineData("SHA-256-sess", "SHA-256")]
    public async Task Request_ShouldBeRejected_WhenAlgorithmIsNotTheOneOfTheChallenge(string challenged, string algorithm)
    {
        using (var server = CreateServer(o => o.DigestAlgorithm = challenged == "SHA-256" ? DigestCryptoAlgorithm.Sha256 : DigestCryptoAlgorithm.Sha256Session))
        {
            var credentials = await server.ChallengeAsync("/fake");
            Assert.Equal(challenged, credentials.Algorithm);
            credentials.Algorithm = algorithm;

            Assert.Equal(HttpStatusCode.Unauthorized, await server.SendAsync(credentials));
        }
    }

    [Fact]
    public async Task Request_ShouldBeAuthenticated_WhenAlgorithmIsMissingAndChallengeIsMd5()
    {
        using (var server = CreateServer(o => o.DigestAlgorithm = DigestCryptoAlgorithm.Md5))
        {
            var credentials = await server.ChallengeAsync("/fake");
            credentials.Algorithm = null;

            Assert.Equal(HttpStatusCode.OK, await server.SendAsync(credentials));
        }
    }

    [Theory]
    [InlineData("/fake", "/fake", HttpStatusCode.OK)]
    [InlineData("/fake", "/other", HttpStatusCode.BadRequest)]
    [InlineData("/fake", "/FAKE", HttpStatusCode.BadRequest)]
    [InlineData("/", "/fake", HttpStatusCode.BadRequest)]
    [InlineData("fake", "/fake", HttpStatusCode.BadRequest)]
    [InlineData("", "/", HttpStatusCode.Unauthorized)] // missing, not mismatching; a new challenge can help the client
    [InlineData("/fake?id=1", "/fake?id=2", HttpStatusCode.BadRequest)]
    [InlineData("/fake?id=1", "/fake", HttpStatusCode.BadRequest)]
    [InlineData("/fake", "/fake?id=1", HttpStatusCode.BadRequest)]
    [InlineData("http://localhost/fake?id=1", "/fake?id=1", HttpStatusCode.OK)]
    [InlineData("http://localhost", "/", HttpStatusCode.OK)]
    [InlineData("http://localhost?id=1", "/?id=1", HttpStatusCode.OK)]
    [InlineData("http://localhost?id=1", "/", HttpStatusCode.BadRequest)]
    [InlineData("http://localhost/other", "/fake", HttpStatusCode.BadRequest)]
    [InlineData("/base/fake?id=1", "/base/fake?id=1", HttpStatusCode.OK)]
    [InlineData("/base/fake", "/fake", HttpStatusCode.BadRequest)] // a prefix that was removed without being part of PathBase
    [InlineData("/a%28b%29", "/a(b)", HttpStatusCode.OK)] // the same resource; a proxy can change the encoding
    [InlineData("/%7Euser", "/~user", HttpStatusCode.OK)]
    [InlineData("/%c3%a6", "/%C3%A6", HttpStatusCode.OK)]
    [InlineData("/a%2Fb", "/a/b", HttpStatusCode.BadRequest)] // not the same resource
    [InlineData("/fake%3Fid=1", "/fake?id=1", HttpStatusCode.BadRequest)]
    public async Task Request_ShouldOnlyBeAuthenticated_WhenUriIsTheOneRequested(string uri, string requested, HttpStatusCode expected) // https://www.rfc-editor.org/rfc/rfc7616#section-3.4.6
    {
        using (var server = CreateServer())
        {
            var credentials = await server.ChallengeAsync("/fake");
            credentials.Uri = uri;

            Assert.Equal(expected, await server.SendAsync(credentials, requested));
        }
    }

    [Theory]
    [InlineData("http://example.com/fake", "http://example.com/fake", HttpStatusCode.OK)]
    [InlineData("http://EXAMPLE.com:80/fake", "http://example.com/fake", HttpStatusCode.OK)] // equivalent; https://www.rfc-editor.org/rfc/rfc9110#section-4.2.3
    [InlineData("HTTP://example.com:/fake", "http://example.com/fake", HttpStatusCode.OK)]
    [InlineData("https://example.com:443/fake", "https://example.com/fake", HttpStatusCode.OK)]
    [InlineData("http://example.com:8080/fake", "http://example.com:8080/fake", HttpStatusCode.OK)]
    [InlineData("http://[::1]:8080/fake", "http://[::1]:8080/fake", HttpStatusCode.OK)]
    [InlineData("http://xn--bcher-kva.example/fake", "http://b\u00FCcher.example/fake", HttpStatusCode.OK)]
    [InlineData("/fake", "http://example.com/fake", HttpStatusCode.OK)] // relative to the origin of the request
    [InlineData("http://other.example/fake", "http://example.com/fake", HttpStatusCode.BadRequest)]
    [InlineData("http://example.com.other.example/fake", "http://example.com/fake", HttpStatusCode.BadRequest)]
    [InlineData("http://example.com@other.example/fake", "http://example.com/fake", HttpStatusCode.BadRequest)]
    [InlineData("http://other.example@example.com/fake", "http://example.com/fake", HttpStatusCode.BadRequest)] // https://www.rfc-editor.org/rfc/rfc9110#section-4.2.4
    [InlineData("http://example.com:8080/fake", "http://example.com/fake", HttpStatusCode.BadRequest)]
    [InlineData("http://example.com/fake", "http://example.com:8080/fake", HttpStatusCode.BadRequest)]
    [InlineData("http://example.com:443/fake", "http://example.com/fake", HttpStatusCode.BadRequest)] // the default port of another scheme
    [InlineData("https://example.com/fake", "http://example.com/fake", HttpStatusCode.BadRequest)] // no shared identity; https://www.rfc-editor.org/rfc/rfc9110#section-4.2.2
    [InlineData("http://example.com/fake", "https://example.com/fake", HttpStatusCode.BadRequest)]
    [InlineData("http:///fake", "http://example.com/fake", HttpStatusCode.BadRequest)]
    public async Task Request_ShouldOnlyBeAuthenticated_WhenAbsoluteUriHasOriginOfRequest(string uri, string requested, HttpStatusCode expected)
    {
        using (var server = CreateServer())
        {
            var credentials = await server.ChallengeAsync("/fake");
            credentials.Uri = uri;

            Assert.Equal(expected, await server.SendAsync(credentials, requested));
        }
    }

    [Theory]
    [InlineData("UseAuthentication")]
    [InlineData("UseAuthorization")]
    [InlineData("UseDigestAccessAuthentication")]
    public async Task Request_ShouldBeRejected_WhenUnusedCredentialsWereMadeForAnotherAuthority(string pipeline)
    {
        using (var server = await CreateKestrelServerAsync(pipeline, useAbsoluteForm: true))
        {
            var credentials = await server.ChallengeAsync("http://example.com/fake");
            var authorization = credentials.ToString("GET", null);

            Assert.Equal(HttpStatusCode.BadRequest, await server.SendAsync(authorization, "http://other.example/fake"));
            Assert.Equal(HttpStatusCode.OK, await server.SendAsync(authorization, "http://example.com/fake")); // the very same credentials are valid and were not used before; hence only the authority can be the reason that they were refused
            Assert.Equal("Agent:0", server.LastContent);
        }
    }

    [Theory]
    [InlineData("https://example.com/base/fake", HttpStatusCode.OK)]
    [InlineData("https://example.com:443/base/fake", HttpStatusCode.OK)]
    [InlineData("/base/fake", HttpStatusCode.OK)]
    [InlineData("https://example.com/fake", HttpStatusCode.BadRequest)] // without the prefix
    [InlineData("http://example.com/base/fake", HttpStatusCode.BadRequest)]
    [InlineData("https://other.example/base/fake", HttpStatusCode.BadRequest)]
    [InlineData("http://backend.example/base/fake", HttpStatusCode.BadRequest)] // what the proxy requested, but not what the client requested
    [InlineData("http://backend.example/fake", HttpStatusCode.BadRequest)]
    public async Task Request_ShouldOnlyBeAuthenticated_WhenAbsoluteUriHasOriginForwardedByProxy(string uri, HttpStatusCode expected)
    {
        using (var server = await CreateKestrelServerAsync("UseForwardedHeaders", useAbsoluteForm: true))
        {
            var credentials = await server.ChallengeAsync("http://backend.example/fake");
            credentials.Uri = uri;

            Assert.Equal(expected, await server.SendAsync(credentials, "http://backend.example/fake"));
        }
    }

    [Theory]
    [InlineData("/base/fake", "/fake", HttpStatusCode.OK)]
    [InlineData("/base/fake?id=1", "/fake?id=1", HttpStatusCode.OK)]
    [InlineData("/fake", "/fake", HttpStatusCode.BadRequest)] // what the server received, but not what the client requested
    [InlineData("/base/base/fake", "/base/fake", HttpStatusCode.OK)]
    [InlineData("/base/fake", "/base/fake", HttpStatusCode.BadRequest)] // same as above; the path merely resembles the prefix
    [InlineData("/x/../fake", "/x/../fake", HttpStatusCode.BadRequest)]
    [InlineData("/base/../fake", "/base/../fake", HttpStatusCode.BadRequest)] // the path no longer resembles the prefix when the server has resolved it
    public async Task Request_ShouldOnlyBeAuthenticated_WhenUriIncludesPrefixRemovedByProxy(string uri, string received, HttpStatusCode expected)
    {
        using (var server = await CreateKestrelServerAsync("UseForwardedPrefix"))
        {
            var credentials = await server.ChallengeAsync("/fake");
            credentials.Uri = uri;

            Assert.Equal(expected, await server.SendAsync(credentials, received));
        }
    }

    [Theory]
    [InlineData("/base/fake", HttpStatusCode.OK)]
    [InlineData("/BASE/fake", HttpStatusCode.OK)] // UsePathBase is not case-sensitive
    [InlineData("/base", HttpStatusCode.OK)]
    [InlineData("/fake", HttpStatusCode.OK)]
    [InlineData("/x/../base/fake", HttpStatusCode.OK)] // Kestrel resolves dot segments in the path, but not in the received target
    [InlineData("/x/%2E%2e/base/fake?id=1", HttpStatusCode.OK)]
    [InlineData("/./base/fake", HttpStatusCode.OK)]
    [InlineData("/x/../base", HttpStatusCode.OK)]
    [InlineData("/base/fake/..", HttpStatusCode.OK)]
    [InlineData("/base/../fake", HttpStatusCode.OK)]
    public async Task Request_ShouldBeAuthenticated_WhenPrefixIsPartOfReceivedTarget(string requested, HttpStatusCode expected)
    {
        using (var server = await CreateKestrelServerAsync("UseAuthentication"))
        {
            var credentials = await server.ChallengeAsync("/fake");
            credentials.Uri = requested;

            Assert.Equal(expected, await server.SendAsync(credentials, requested));
        }
    }

    [Fact]
    public async Task Request_ShouldBeRejectedRegardlessOfNonce_WhenUriIsNotTheOneRequested()
    {
        using (var server = CreateServer())
        {
            var credentials = await server.ChallengeAsync("/fake");
            credentials.Nonce = "unknown";

            Assert.Equal(HttpStatusCode.BadRequest, await server.SendAsync(credentials, "/other"));
            Assert.Equal(HttpStatusCode.Unauthorized, await server.SendAsync(credentials));
        }
    }

    [Theory]
    [InlineData("UseAuthentication")]
    [InlineData("UseAuthorization")]
    [InlineData("UseDigestAccessAuthentication")]
    public async Task Request_ShouldBeRejected_WhenAnyNonceCountIsRepeated(string pipeline) // the first finding reported for 11.0.1; only the first nonce count was refused
    {
        using (var server = await CreateKestrelServerAsync(pipeline))
        {
            var credentials = await server.ChallengeAsync("/a");
            var first = credentials.ToString("GET", null);
            credentials.Uri = "/b";
            credentials.NonceCount = 2;
            var second = credentials.ToString("GET", null);
            credentials.NonceCount = 3;
            var third = credentials.ToString("GET", null);
            var statuses = new List<int>();

            foreach (var (authorization, requested) in new[] { (first, "/a"), (second, "/b"), (first, "/a"), (second, "/b"), (second, "/b"), (second, "/b"), (third, "/b") }) // every request is for the resource it was made for
            {
                statuses.Add((int)await server.SendAsync(authorization, requested));
            }

            TestOutput.WriteLine(string.Join(", ", statuses));
            Assert.Equal(new[] { 200, 200, 401, 401, 401, 401, 200 }, statuses); // the last one proves that the nonce is still valid; hence only the repeated nonce count was refused
            Assert.Equal("Agent:0", server.LastContent);
            Assert.Contains("stale=true", server.LastChallenge); // a client that did not repeat a request on purpose can continue with a new nonce
        }
    }

    [Theory]
    [InlineData("UseAuthentication")]
    [InlineData("UseAuthorization")]
    [InlineData("UseDigestAccessAuthentication")]
    public async Task Request_ShouldBeRejected_WhenUnusedCredentialsWereMadeForAnotherResource(string pipeline) // the second finding reported for 11.0.1
    {
        using (var server = await CreateKestrelServerAsync(pipeline))
        {
            var credentials = await server.ChallengeAsync("/b");
            var authorization = credentials.ToString("GET", null);

            Assert.Equal(HttpStatusCode.BadRequest, await server.SendAsync(authorization, "/a"));
            Assert.Equal(HttpStatusCode.OK, await server.SendAsync(authorization, "/b")); // the very same credentials are valid and were not used before; hence only the resource can be the reason that they were refused
            Assert.Equal("Agent:0", server.LastContent);
        }
    }

    [Theory]
    [InlineData("zz")]
    [InlineData("")]
    [InlineData("-1")]
    [InlineData("0x1")]
    [InlineData("FFFFFFFF")]
    [InlineData("100000000")]
    public async Task Request_ShouldBeRejected_WhenNonceCountIsMalformed(string nonceCount)
    {
        var tracker = new RecordingNonceTracker();
        using (var server = CreateServer(nonceTracker: tracker))
        {
            var credentials = await server.ChallengeAsync("/fake");
            credentials.RawNonceCount = nonceCount;

            Assert.Equal(HttpStatusCode.Unauthorized, await server.SendAsync(credentials));
            Assert.Empty(tracker.Entries);

            credentials.RawNonceCount = null;
            Assert.Equal(HttpStatusCode.OK, await server.SendAsync(credentials));
        }
    }

    [Fact]
    public async Task Request_ShouldBeRejected_WhenRepeatedWithAnotherSpellingOfUserName()
    {
        using (var server = CreateServer(o =>
        {
            var ha1 = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("Agent:unittest:Test"))).ToLowerInvariant();
            o.UseServerSideHa1Storage = true; // the username is not part of what is verified
            o.Authenticator = (string username, out string password) =>
            {
                password = ha1;
                return username.Equals("Agent", StringComparison.OrdinalIgnoreCase) ? new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Name, "Agent") }, "unittest")) : null;
            };
        }))
        {
            var credentials = await server.ChallengeAsync("/fake");
            var authorization = credentials.ToString("GET", null);

            Assert.Equal(HttpStatusCode.OK, await server.SendAsync(authorization, "/fake"));
            foreach (var username in new[] { "Agent", "agent", "AGENT" })
            {
                Assert.Equal(HttpStatusCode.Unauthorized, await server.SendAsync(authorization.Replace("username=\"Agent\"", $"username=\"{username}\""), "/fake"));
            }
        }
    }

    [Theory]
    [InlineData(-60, true)] // the clock of the server that issued the nonce is ahead
    [InlineData(-61, false)]
    [InlineData(240, true)] // from first to last, a nonce is accepted for the 5 minutes that a nonce count is remembered
    [InlineData(241, false)]
    public async Task Request_ShouldBeRejectedAsStale_WhenNonceCountCouldBeForgotten(int ageInSeconds, bool expected)
    {
        var clock = new ManualTimeProvider();
        using (var server = CreateServer(o =>
        {
            o.TimeProvider = clock;
            o.NonceExpiredParser = (_, _) => false; // never expires
        }))
        {
            var credentials = await server.ChallengeAsync("/fake");
            clock.Advance(TimeSpan.FromSeconds(ageInSeconds));

            Assert.Equal(expected ? HttpStatusCode.OK : HttpStatusCode.Unauthorized, await server.SendAsync(credentials));
            if (!expected) { Assert.Contains("stale=true", server.LastChallenge); }
        }
    }

    [Fact]
    public async Task Request_ShouldBeRejected_WhenNonceCountWasForgottenDuringAuthentication()
    {
        var clock = new ManualTimeProvider();
        var tracker = new RecordingNonceTracker();
        var isSlow = false;
        using (var server = CreateServer(o =>
        {
            var authenticator = o.Authenticator;
            o.TimeProvider = clock;
            o.NonceExpiredParser = (_, _) => false;
            o.Authenticator = (string username, out string password) =>
            {
                if (isSlow) { clock.Advance(TimeSpan.FromMinutes(6)); } // the nonce is verified by now; the same goes for a client that takes its time to send a body
                return authenticator(username, out password);
            };
        }, nonceTracker: tracker))
        {
            var credentials = await server.ChallengeAsync("/fake");

            Assert.Equal(HttpStatusCode.OK, await server.SendAsync(credentials));
            isSlow = true;
            tracker.Entries.Clear(); // the age of the nonce is all that is left to refuse the request
            Assert.Equal(HttpStatusCode.Unauthorized, await server.SendAsync(credentials));
            Assert.Empty(tracker.Entries);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Request_ShouldBeRejected_WhenNonceCountIsForgottenWhileBodyIsSent(bool useCustomGenerator)
    {
        var tracker = new RecordingNonceTracker();
        var isRepeated = false;
        using (var server = new Server(WebHostTestFactory.Create(services =>
        {
            services.AddSingleton<INonceTracker>(tracker);
            ConfigureServices(services, o =>
            {
                var generator = o.NonceGenerator;
                if (useCustomGenerator) { o.NonceGenerator = (timestamp, entityTag, secret) => generator(timestamp, entityTag, secret); } // the server cannot determine the age of its nonce
            });
        }, app =>
        {
            app.Use((context, next) =>
            {
                if (isRepeated) { context.Request.Body = new CallbackStream(context.Request.Body, tracker.Entries.Clear); }
                return next(context);
            });
            ConfigureApplication(app);
        })))
        {
            var credentials = await server.ChallengeAsync("/fake");
            credentials.Qop = "auth-int";

            Assert.Equal(HttpStatusCode.OK, await server.SendAsync(credentials, method: "POST", body: new byte[] { 1, 2, 3 }));
            isRepeated = true;
            Assert.Equal(HttpStatusCode.Unauthorized, await server.SendAsync(credentials, method: "POST", body: new byte[] { 1, 2, 3 }));
            Assert.Contains("stale=true", server.LastChallenge);
        }
    }

    [Fact]
    public async Task Request_ShouldBeRejected_WhenNonceTrackerOverwritesAnEntry()
    {
        using (var server = CreateServer(nonceTracker: new OverwritingNonceTracker()))
        {
            var credentials = await server.ChallengeAsync("/fake");

            Assert.Equal(HttpStatusCode.OK, await server.SendAsync(credentials));
            Assert.Equal(HttpStatusCode.Unauthorized, await server.SendAsync(credentials));
            credentials.NonceCount++;
            Assert.Equal(HttpStatusCode.OK, await server.SendAsync(credentials));
        }
    }

    [Fact]
    public async Task Request_ShouldDependOnSecretAndNonceTracker_WhenApplicationRunsOnMoreThanOneInstance()
    {
        var secret = RandomNumberGenerator.GetBytes(32);
        var tracker = new RecordingNonceTracker();
        using (var origin = CreateServer(o => o.NonceSecret = () => secret, nonceTracker: tracker))
        using (var sameSecret = CreateServer(o => o.NonceSecret = () => secret))
        using (var sameSecretAndTracker = CreateServer(o => o.NonceSecret = () => secret, nonceTracker: tracker))
        using (var otherSecret = CreateServer(o => o.NonceSecret = () => new byte[32]))
        {
            var credentials = await origin.ChallengeAsync("/fake");

            Assert.Equal(HttpStatusCode.OK, await origin.SendAsync(credentials));
            Assert.Equal(HttpStatusCode.Unauthorized, await sameSecretAndTracker.SendAsync(credentials));
            Assert.Equal(HttpStatusCode.OK, await sameSecret.SendAsync(credentials)); // limitation; the nonce is valid, but only a shared tracker knows that it was used
            Assert.Equal(HttpStatusCode.Unauthorized, await sameSecret.SendAsync(credentials));
            Assert.Equal(HttpStatusCode.Unauthorized, await otherSecret.SendAsync(credentials)); // a tracker is not needed to refuse the nonce of another instance
            Assert.Contains("stale=true", otherSecret.LastChallenge);

            var retry = await otherSecret.ChallengeAsync("/fake");
            Assert.Equal(HttpStatusCode.OK, await otherSecret.SendAsync(retry)); // a client that stays with the instance is not affected
            Assert.Equal(HttpStatusCode.Unauthorized, await origin.SendAsync(retry));
        }
    }

    [Theory]
    [InlineData("realm")]
    [InlineData("qop")]
    [InlineData("method")]
    [InlineData("password")]
    [InlineData("user")]
    [InlineData("body")]
    [InlineData("nc")]
    public async Task Request_ShouldBeRejected_WhenPartOfTheCredentialsIsInvalid(string part)
    {
        using (var server = CreateServer())
        {
            var credentials = await server.ChallengeAsync("/fake");
            credentials.Qop = "auth-int";
            var method = "POST";
            var body = new byte[] { 0xC3, 0x28 }; // not valid as UTF-8
            var sent = body;
            switch (part)
            {
                case "realm": credentials.Realm = "other"; break;
                case "qop": credentials.Qop = "other"; break;
                case "method": method = "PUT"; break;
                case "password": credentials.Password = "test"; break;
                case "user": credentials.UserName = "Unknown"; break;
                case "body": sent = new byte[] { 0xA0, 0xA1 }; break; // decodes to the same replacement characters
                case "nc": credentials.OmitNonceCount = true; break;
            }

            Assert.Equal(HttpStatusCode.Unauthorized, await server.SendAsync(credentials, method: "POST", body: body, signedMethod: method, sentBody: sent));
        }
    }

    [Theory]
    [InlineData("auth")]
    [InlineData("auth-int")]
    public async Task Request_ShouldLeaveBodyToApplication_WhenAuthenticated(string qop)
    {
        using (var server = CreateServer())
        {
            var credentials = await server.ChallengeAsync("/fake");
            credentials.Qop = qop;

            Assert.Equal(HttpStatusCode.OK, await server.SendAsync(credentials, method: "POST", body: new byte[] { 0xEF, 0xBB, 0xBF, 0, 255 }));
            Assert.Equal("Agent:5", server.LastContent);
        }
    }

    [Theory]
    [InlineData("auth")]
    [InlineData("auth-int")]
    public async Task Request_ShouldHaveBodyThatCanBeRewound_WhenAuthenticated(string qop)
    {
        using (var server = new Server(WebHostTestFactory.Create(services => ConfigureServices(services, null), app =>
        {
            app.UseAuthentication();
            app.Use((context, next) =>
            {
                if (context.User.Identity?.IsAuthenticated == true) { context.Request.Body.Position = 0; } // was necessary, as the body used to be consumed
                return next(context);
            });
            ConfigureApplication(app);
        })))
        {
            var credentials = await server.ChallengeAsync("/fake");
            credentials.Qop = qop;

            Assert.Equal(HttpStatusCode.OK, await server.SendAsync(credentials, method: "POST", body: new byte[] { 1, 2, 3 }));
            Assert.Equal("Agent:3", server.LastContent);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Request_ShouldBeAuthenticatedOnlyOnce_WhenSentConcurrently(bool registerNonceTracker)
    {
        using (var server = CreateServer(registerNonceTracker: registerNonceTracker))
        {
            var credentials = await server.ChallengeAsync("/fake");
            var authorization = credentials.ToString("GET", null);

            var responses = await Task.WhenAll(Enumerable.Range(0, 32).Select(_ => Task.Run(() => server.SendAsync(authorization, "/fake"))));

            Assert.Equal(1, responses.Count(status => status == HttpStatusCode.OK));
            Assert.Equal(31, responses.Count(status => status == HttpStatusCode.Unauthorized));
        }
    }

    [Fact]
    public async Task NonceTracker_ShouldOnlyKeepStateOfAuthenticatedRequests()
    {
        var tracker = new RecordingNonceTracker();
        using (var server = CreateServer(nonceTracker: tracker))
        {
            var credentials = await server.ChallengeAsync("/fake");

            credentials.Password = "wrong";
            for (var i = 0; i < 5; i++)
            {
                Assert.Equal(HttpStatusCode.Unauthorized, await server.SendAsync(credentials));
            }
            Assert.Empty(tracker.Entries);

            credentials.Password = "Test";
            Assert.Equal(HttpStatusCode.OK, await server.SendAsync(credentials)); // the attempts above must not use the nonce count on behalf of the user
            credentials.UserName = "Other";
            Assert.Equal(HttpStatusCode.Unauthorized, await server.SendAsync(credentials)); // a nonce count is used once, regardless of the user
            credentials.NonceCount++;
            Assert.Equal(HttpStatusCode.OK, await server.SendAsync(credentials));
            Assert.Equal(new[] { 1, 2 }, tracker.Entries.Values.OrderBy(count => count));
            Assert.All(tracker.Entries, entry => Assert.Equal(44, entry.Key.Length)); // does not depend on the client
        }
    }

    [Fact]
    public async Task Request_ShouldBeAuthenticatedByEachScheme_WhenMoreThanOneIsUsed()
    {
        using (var server = new Server(WebHostTestFactory.Create(services => services
            .AddAuthentication()
            .AddScheme<DigestAuthenticationOptions, DigestAuthenticationHandler>("first", o => Configure(o, "first"))
            .AddScheme<DigestAuthenticationOptions, DigestAuthenticationHandler>("second", o => Configure(o, "second")), app => app.Run(async context =>
        {
            var first = await context.AuthenticateAsync("first");
            var second = await context.AuthenticateAsync("second");
            if (!second.Succeeded) { await context.ChallengeAsync("second"); }
            await context.Response.WriteAsync($"{first.Succeeded}:{second.Succeeded}:{second.Principal?.Identity?.AuthenticationType}");
        }))))
        {
            var credentials = await server.ChallengeAsync("/fake");

            Assert.Equal("second", credentials.Realm);
            Assert.Equal(HttpStatusCode.OK, await server.SendAsync(credentials));
            Assert.Equal("False:True:second", server.LastContent);
        }
    }

    [Fact]
    public void NonceSecret_ShouldNotBeWellKnown()
    {
        var sut = new DigestAuthenticationOptions().NonceSecret();

        Assert.Equal(32, sut.Length);
        Assert.NotEqual("ZHBGWDRrVGVxbFlhVEpWQ3hoYUc5VUlZM05penNOaUk=", Convert.ToBase64String(sut));
        Assert.Equal(sut, new DigestAuthenticationOptions().NonceSecret()); // shared by every instance within the process
    }

    private static void Configure(DigestAuthenticationOptions options, string realm)
    {
        options.Authenticator = (string username, out string password) =>
        {
            password = username == "Unknown" ? null : "Test";
            return password == null ? null : new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim(ClaimTypes.Name, username) }, realm));
        };
        options.Realm = realm;
        options.RequireSecureConnection = false;
    }

    private static void Configure(IWebHostBuilder builder, Action<DigestAuthenticationOptions> setup)
    {
        builder
            .ConfigureServices(services => ConfigureServices(services, setup))
            .Configure(ConfigureApplication);
    }

    private static void ConfigureServices(IServiceCollection services, Action<DigestAuthenticationOptions> setup)
    {
        services.AddAuthentication(DigestAuthorizationHeader.Scheme).AddDigestAccess(o =>
        {
            Configure(o, "unittest");
            setup?.Invoke(o);
        });
    }

    private static void ConfigureApplication(IApplicationBuilder app)
    {
        app.UsePathBase("/base");
        app.UseAuthentication();
        app.Run(async context =>
        {
            if (context.User.Identity?.IsAuthenticated != true)
            {
                await context.ChallengeAsync();
                return;
            }
            await WriteUserAsync(context);
        });
    }

    private static async Task WriteUserAsync(HttpContext context)
    {
        using (var body = new MemoryStream())
        {
            await context.Request.Body.CopyToAsync(body);
            await context.Response.WriteAsync($"{context.User.Identity?.Name}:{body.Length}");
        }
    }

    private static Server CreateServer(Action<DigestAuthenticationOptions> setup = null, bool registerNonceTracker = true, INonceTracker nonceTracker = null)
    {
        return new Server(WebHostTestFactory.Create(services =>
        {
            if (nonceTracker != null) { services.AddSingleton(nonceTracker); }
            else if (registerNonceTracker) { services.AddInMemoryDigestAuthenticationNonceTracker(); }
            ConfigureServices(services, setup);
        }, ConfigureApplication));
    }

    private static async Task<Server> CreateKestrelServerAsync(string pipeline, bool useAbsoluteForm = false) // unlike TestServer, Kestrel provides the request target as it was sent
    {
        var host = new HostBuilder().ConfigureWebHost(builder => builder
            .UseKestrelCore()
            .UseUrls("http://127.0.0.1:0")
            .ConfigureServices(services =>
            {
                services.AddInMemoryDigestAuthenticationNonceTracker();
                if (pipeline == "UseDigestAccessAuthentication")
                {
                    services.AddFaultDescriptorOptions();
                    services.Configure<DigestAuthenticationOptions>(o => Configure(o, "unittest"));
                }
                else
                {
                    services.AddRouting();
                    services.AddAuthorization();
                    ConfigureServices(services, null);
                }
            })
            .Configure(app =>
            {
                switch (pipeline)
                {
                    case "UseAuthentication": // the application decides when to challenge
                        ConfigureApplication(app);
                        break;
                    case "UseForwardedPrefix": // a proxy removes the prefix and passes it on, e.g., as X-Forwarded-Prefix
                        app.Use((context, next) =>
                        {
                            context.Request.PathBase = "/base";
                            return next(context);
                        });
                        goto case "UseAuthorization";
                    case "UseForwardedHeaders": // a proxy that ends TLS, removes the prefix and requests another host
                        app.Use((context, next) =>
                        {
                            context.Request.Headers["X-Forwarded-Proto"] = "https";
                            context.Request.Headers["X-Forwarded-Host"] = "example.com:443";
                            context.Request.Headers["X-Forwarded-Prefix"] = "/base";
                            return next(context);
                        });
                        app.UseForwardedHeaders(new ForwardedHeadersOptions { ForwardedHeaders = ForwardedHeaders.All });
                        goto case "UseAuthorization";
                    case "UseAuthorization": // the endpoint requires it
                        app.UseRouting();
                        app.UseAuthentication();
                        app.UseAuthorization();
                        app.UseEndpoints(endpoints => endpoints.Map("{**path}", WriteUserAsync).RequireAuthorization());
                        break;
                    case "UseDigestAccessAuthentication": // the middleware, which does not depend on an authentication scheme
                        app.UseFaultDescriptorExceptionHandler();
                        app.UseDigestAccessAuthentication();
                        app.Run(WriteUserAsync);
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(pipeline), pipeline, null);
                }
            })).Build();
        await host.StartAsync(TestContext.Current.CancellationToken);
        var address = new Uri(host.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>().Addresses.Single());
        var handler = new SocketsHttpHandler { UseProxy = useAbsoluteForm, Proxy = useAbsoluteForm ? new WebProxy(address) : null }; // a client sends the absolute-form to a proxy, for any authority
        return new Server(host, new HttpClient(handler) { BaseAddress = address });
    }

    private sealed class RecordingNonceTracker : INonceTracker
    {
        public Dictionary<string, int> Entries { get; } = new();

        public bool TryGetEntry(string nonce, out NonceTrackerEntry entry)
        {
            entry = Entries.TryGetValue(nonce, out var count) ? new NonceTrackerEntry(count, DateTime.UtcNow) : null;
            return entry != null;
        }

        public bool TryAddEntry(string nonce, int count)
        {
            return Entries.TryAdd(nonce, count);
        }

        public bool TryRemoveEntry(string nonce)
        {
            return Entries.Remove(nonce);
        }
    }

    private sealed class OverwritingNonceTracker : INonceTracker
    {
        private readonly Dictionary<string, NonceTrackerEntry> _entries = new();

        public bool TryGetEntry(string nonce, out NonceTrackerEntry entry)
        {
            return _entries.TryGetValue(nonce, out entry);
        }

        public bool TryAddEntry(string nonce, int count)
        {
            _entries[nonce] = new NonceTrackerEntry(count, DateTime.UtcNow);
            return true;
        }

        public bool TryRemoveEntry(string nonce)
        {
            return _entries.Remove(nonce);
        }
    }

    private sealed class CallbackStream : Stream // invokes a callback when the body is read by the server
    {
        private readonly Stream _inner;
        private readonly Action _callback;

        public CallbackStream(Stream inner, Action callback)
        {
            _inner = inner;
            _callback = callback;
        }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            _callback();
            return _inner.ReadAsync(buffer, cancellationToken);
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            return ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }
    }

    private sealed class ManualTimeProvider : TimeProvider
    {
        private DateTimeOffset _utcNow = DateTimeOffset.UtcNow;

        public void Advance(TimeSpan value)
        {
            _utcNow = _utcNow.Add(value);
        }

        public override DateTimeOffset GetUtcNow()
        {
            return _utcNow;
        }
    }

    private sealed class Server : IDisposable
    {
        private readonly IDisposable _host;
        private readonly HttpClient _client;

        public Server(IWebHostTest host) : this(host, host.Host.GetTestClient())
        {
        }

        public Server(IDisposable host, HttpClient client)
        {
            _host = host;
            _client = client;
        }

        public string LastChallenge { get; private set; }

        public string LastContent { get; private set; }

        public async Task<Credentials> ChallengeAsync(string uri)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await SendAsync((string)null, uri, expectChallenge: true));
            return new Credentials(LastChallenge) { Uri = uri };
        }

        public Task<HttpStatusCode> SendAsync(Credentials credentials, string uri = null, string method = "GET", byte[] body = null, string signedMethod = null, byte[] sentBody = null)
        {
            return SendAsync(credentials.ToString(signedMethod ?? method, body), uri ?? credentials.Uri, method, sentBody ?? body);
        }

        public async Task<HttpStatusCode> SendAsync(string authorization, string uri, string method = "GET", byte[] body = null, bool expectChallenge = false)
        {
            using (var request = new HttpRequestMessage(new HttpMethod(method), CreateUri(uri)))
            {
                if (authorization != null) { request.Headers.TryAddWithoutValidation("Authorization", authorization); }
                if (body != null) { request.Content = new ByteArrayContent(body); }
                using (var response = await _client.SendAsync(request, CancellationToken.None))
                {
                    if (response.Headers.TryGetValues("WWW-Authenticate", out var challenge)) { LastChallenge = challenge.Last(); }
                    LastContent = await response.Content.ReadAsStringAsync();
                    return response.StatusCode;
                }
            }
        }

        private Uri CreateUri(string uri)
        {
            if (!uri.Contains("/.") && !uri.Contains("/%2E")) { return new Uri(uri, UriKind.RelativeOrAbsolute); }
            var options = new UriCreationOptions { DangerousDisablePathAndQueryCanonicalization = true }; // otherwise the client resolves dot segments
            return new Uri(string.Concat(_client.BaseAddress.GetLeftPart(UriPartial.Authority), uri), in options);
        }

        public void Dispose()
        {
            _client.Dispose();
            _host.Dispose();
        }
    }

    private sealed class Credentials
    {
        public Credentials(string challenge)
        {
            Realm = Parse(challenge, "realm");
            Nonce = Parse(challenge, "nonce");
            Opaque = Parse(challenge, "opaque");
            Algorithm = Parse(challenge, "algorithm");
        }

        public Credentials(DigestAuthorizationHeader header)
        {
            Realm = header.Realm;
            Nonce = header.Nonce;
            Algorithm = header.Algorithm;
            UserName = header.UserName;
            Uri = header.Uri;
            ClientNonce = header.CNonce;
            Qop = header.Qop;
        }

        public string UserName { get; set; } = "Agent";

        public string Password { get; set; } = "Test";

        public string Realm { get; set; }

        public string Nonce { get; set; }

        public string Opaque { get; }

        public string Algorithm { get; set; }

        public string Uri { get; set; }

        public string Qop { get; set; } = "auth";

        public string ClientNonce { get; } = "0a4f113b";

        public int NonceCount { get; set; } = 1;

        public bool OmitNonceCount { get; set; }

        public string RawNonceCount { get; set; }

        private string FormattedNonceCount => RawNonceCount ?? NonceCount.ToString("x8", CultureInfo.InvariantCulture);

        public string ToString(string method, byte[] body)
        {
            return FormattableString.Invariant($"Digest username=\"{UserName}\", realm=\"{Realm}\", nonce=\"{Nonce}\", uri=\"{Uri}\", qop={Qop}, cnonce=\"{ClientNonce}\", response=\"{ComputeResponse(method, body)}\", opaque=\"{Opaque}\"") +
                   (OmitNonceCount ? "" : $", nc={FormattedNonceCount}") +
                   (Algorithm == null ? "" : $", algorithm={Algorithm}");
        }

        public string ComputeResponse(string method, byte[] body)
        {
            var ha1 = Hash($"{UserName}:{Realm}:{Password}");
            if (Algorithm?.EndsWith("-sess", StringComparison.Ordinal) == true) { ha1 = Hash($"{ha1}:{Nonce}:{ClientNonce}"); }
            var ha2 = Hash(Qop == "auth-int" ? $"{method}:{Uri}:{Hash(body ?? Array.Empty<byte>())}" : $"{method}:{Uri}");
            return Hash(FormattableString.Invariant($"{ha1}:{Nonce}:{FormattedNonceCount}:{ClientNonce}:{Qop}:{ha2}"));
        }

        private string Hash(string value)
        {
            return Hash(Encoding.UTF8.GetBytes(value));
        }

        private string Hash(byte[] value)
        {
            return Convert.ToHexString(Algorithm?.StartsWith("SHA-256", StringComparison.Ordinal) == true ? SHA256.HashData(value) : MD5.HashData(value)).ToLowerInvariant();
        }

        private static string Parse(string challenge, string field)
        {
            var start = challenge.IndexOf($" {field}=", StringComparison.Ordinal) + field.Length + 2;
            return challenge[start] == '"' ? challenge.Substring(start + 1, challenge.IndexOf('"', start + 1) - start - 1) : challenge.Substring(start).Split(',')[0];
        }
    }
}
