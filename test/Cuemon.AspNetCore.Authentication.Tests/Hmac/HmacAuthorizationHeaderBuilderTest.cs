using System;
using System.Globalization;
using System.Net.Http;
using Cuemon.Collections.Generic;
using Codebelt.Extensions.Xunit;
using Codebelt.Extensions.Xunit.Hosting.AspNetCore;
using Cuemon.Net.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Cuemon.AspNetCore.Authentication.Hmac;
public class HmacAuthorizationHeaderBuilderTest : Test
{
    public HmacAuthorizationHeaderBuilderTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void Build_ShouldGenerateValidAuthorizationHeader()
    {
        using var mw = WebHostTestFactory.Create();
        var context = mw.Host.Services.GetRequiredService<IHttpContextAccessor>().HttpContext;

        var timestamp = DateTime.Parse("2022-07-10T12:50:42.2737531Z", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);

        context.Request.Headers.Add(HttpHeaderNames.Host, "api.cuemon.net");
        context.Request.Headers.Add(HttpHeaderNames.Date, timestamp.ToString("R"));

        var hb = new HmacAuthorizationHeaderBuilder()
            .AddFromRequest(context.Request)
            .AddClientId("AKIAIOSFODNN7EXAMPLE")
            .AddClientSecret("wJalrXUtnFEMI/K7MDENG/bPxRfiCYEXAMPLEKEY")
            .AddCredentialScope("some-limiting-scope");

        var h = hb.Build();

        TestOutput.WriteLine("-- HEADER --");
        TestOutput.WriteLine("");
        TestOutput.WriteLine(h.ToString());
        TestOutput.WriteLine("");
        TestOutput.WriteLine("-- BUILDER --");
        TestOutput.WriteLine("");
        TestOutput.WriteLine(hb.ToString());
        TestOutput.WriteLine("");

        Assert.Equal(h, HmacAuthorizationHeader.Create(HmacFields.Scheme, h.ToString()), DynamicEqualityComparer.Create<AuthorizationHeader>(header => Generate.HashCode32(header.ToString()), (h1, h2) => h1.ToString() == h2.ToString()));
        Assert.Equal(@"HMAC Credential=AKIAIOSFODNN7EXAMPLE/some-limiting-scope, SignedHeaders=host;date, Signature=ae1fa2ff4e715d92fd91f2d2027a587377662d0c40fa47a7b9155d5aa6b0e308", h.ToString());
        Assert.Equal(@"httpRequestMethod=GET

canonicalUri=/

canonicalQueryString=

canonicalHeaders=date:Sun, 10 Jul 2022 12:50:42 GMT
host:api.cuemon.net


requestPayload=e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855

serverDateTime=2022-07-10T12:50:42.0000000Z

clientId=AKIAIOSFODNN7EXAMPLE

clientSecret=wJalrXUtnFEMI/K7MDENG/bPxRfiCYEXAMPLEKEY

credentialScope=some-limiting-scope

signedHeaders=date;host

canonicalRequest=GET
/

date:Sun, 10 Jul 2022 12:50:42 GMT
host:api.cuemon.net

date;host
e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855

stringToSign=Sha256
2022-07-10T12:50:42.0000000Z
some-limiting-scope
429a1ad3362fa07ed327865abc6462ea6c622422c8b249e2ef04d4d0a9ddb56f", hb.ToString(), ignoreLineEndingDifferences: true);
    }

    [Theory]
    [InlineData(678, 0, "2026-01-02T03:04:05.0000000Z")]
    [InlineData(999, 2, "2026-01-02T01:04:05.0000000Z")]
    public void AddFromRequest_ShouldTruncateDateToWholeSeconds_WhenHttpRequestMessageHasFractionsOfSecond(int milliseconds, int offsetHours, string expectedServerDateTime)
    {
        var date = new DateTimeOffset(2026, 1, 2, 3, 4, 5, milliseconds, TimeSpan.FromHours(offsetHours));
        var clientRequest = new HttpRequestMessage(HttpMethod.Get, "http://api.cuemon.net/resource");
        clientRequest.Headers.Host = "api.cuemon.net";
        clientRequest.Headers.Date = date;

        var clientBuilder = new HmacAuthorizationHeaderBuilder()
            .AddFromRequest(clientRequest)
            .AddClientId("unit")
            .AddClientSecret("secret")
            .AddCredentialScope("scope");

        var serverContext = new DefaultHttpContext();
        serverContext.Request.Method = Microsoft.AspNetCore.Http.HttpMethods.Get;
        serverContext.Request.Path = "/resource";
        serverContext.Request.Headers.Append(HttpHeaderNames.Host, "api.cuemon.net");
        serverContext.Request.Headers.Append(HttpHeaderNames.Date, date.UtcDateTime.ToString("R", CultureInfo.InvariantCulture));

        var serverBuilder = new HmacAuthorizationHeaderBuilder()
            .AddFromRequest(serverContext.Request)
            .AddClientId("unit")
            .AddClientSecret("secret")
            .AddCredentialScope("scope");

        Assert.Contains($"{HmacFields.ServerDateTime}={expectedServerDateTime}", clientBuilder.ToString());
        Assert.Equal(serverBuilder.Build().Signature, clientBuilder.Build().Signature);
    }

    [Theory]
    [InlineData("?preview")]
    [InlineData("?preview&b=2&all")]
    [InlineData("?b=2&&a=1")]
    [InlineData("?preview&preview")]
    [InlineData("?preview&preview=1")]
    [InlineData("?a=1&b=hello%20world")]
    [InlineData("?")]
    [InlineData("")]
    public void AddFromRequest_ShouldMatchHttpRequestQueryCanonicalization_WhenQueryHasValuelessOrRepeatedParameters(string query)
    {
        var date = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var clientRequest = new HttpRequestMessage(HttpMethod.Get, "http://api.cuemon.net/resource" + query);
        clientRequest.Headers.Host = "api.cuemon.net";
        clientRequest.Headers.Date = date;

        var clientBuilder = new HmacAuthorizationHeaderBuilder()
            .AddFromRequest(clientRequest)
            .AddClientId("unit")
            .AddClientSecret("secret")
            .AddCredentialScope("scope");

        var serverContext = new DefaultHttpContext();
        serverContext.Request.Method = Microsoft.AspNetCore.Http.HttpMethods.Get;
        serverContext.Request.Path = "/resource";
        serverContext.Request.QueryString = new QueryString(query);
        serverContext.Request.Headers.Append(HttpHeaderNames.Host, "api.cuemon.net");
        serverContext.Request.Headers.Append(HttpHeaderNames.Date, date.UtcDateTime.ToString("R", CultureInfo.InvariantCulture));

        var serverBuilder = new HmacAuthorizationHeaderBuilder()
            .AddFromRequest(serverContext.Request)
            .AddClientId("unit")
            .AddClientSecret("secret")
            .AddCredentialScope("scope");

        Assert.Equal(serverBuilder.ComputeCanonicalRequest(), clientBuilder.ComputeCanonicalRequest());
        Assert.Equal(serverBuilder.Build().Signature, clientBuilder.Build().Signature);
    }
}
