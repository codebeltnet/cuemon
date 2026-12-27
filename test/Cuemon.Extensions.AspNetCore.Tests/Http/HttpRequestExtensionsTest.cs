using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Cuemon.AspNetCore.Http;
using Cuemon.Data.Integrity;
using Codebelt.Extensions.Xunit;
using Codebelt.Extensions.Xunit.Hosting.AspNetCore;
using Cuemon.Extensions.AspNetCore.Diagnostics;
using Cuemon.Extensions.AspNetCore.Text.Json.Formatters;
using Cuemon.Extensions.AspNetCore.Xml.Formatters;
using Cuemon.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;
using Xunit;

namespace Cuemon.Extensions.AspNetCore.Http;
public class HttpRequestExtensionsTest : Test
{
    public HttpRequestExtensionsTest(ITestOutputHelper output) : base(output)
    {
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("HEAD")]
    [InlineData("get")]
    [InlineData("head")]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("TRACE")]
    public async Task IsGetOrHeadMethod_ShouldRecognizeGetOrHeadMethod(string method)
    {
        bool sut = false;
        await WebHostTestFactory.RunAsync(pipelineSetup: app =>
        {
            app.Run(context =>
            {
                context.Request.Method = method;
                sut = context.Request.IsGetOrHeadMethod();
                return Task.CompletedTask;
            });
        });
        Condition.FlipFlop(method.Equals("GET", StringComparison.OrdinalIgnoreCase) || method.Equals("HEAD", StringComparison.OrdinalIgnoreCase), () => Assert.True(sut), () => Assert.False(sut));
    }

    [Theory]
    [MemberData(nameof(GetComputedChecksums))]
    public async Task IsClientSideResourceCached_ShouldCompareIfNoneMatchToChecksumBuilder(string checksum)
    {
        var sut = CacheValidatorFactory.CreateValidator(typeof(HttpRequestExtensionsTest).Assembly);
        bool isClientSideResourceCached = false;
        int statusCdoe = 100;
        await WebHostTestFactory.RunAsync(pipelineSetup: app =>
        {
            app.Use(async (context, next) =>
            {
                context.Request.Headers.AddOrUpdateHeader(HeaderNames.IfNoneMatch, $"\"{checksum}\"");
                isClientSideResourceCached = context.Request.IsClientSideResourceCached(sut);
                context.Response.StatusCode = isClientSideResourceCached ? 304 : 200;
                await next();
            });
            app.Run(context =>
            {
                statusCdoe = context.Response.StatusCode;
                return Task.CompletedTask;
            });
        });

        Condition.FlipFlop(checksum.Equals("xxxxxxxxxxxxxxxx"), () =>
        {
            Assert.False(isClientSideResourceCached);
            Assert.Equal(200, statusCdoe);
        }, () =>
        {
            Assert.True(isClientSideResourceCached);
            Assert.Equal(304, statusCdoe);
        });
    }

    public static IEnumerable<object[]> GetComputedChecksums()
    {
        var sut1 = Generate.HashCode64(typeof(HttpRequestExtensionsTest).Assembly.Location);
        var sut2 = HashFactory.CreateFnv64().ComputeHash(Convertible.GetBytes(sut1)).ToHexadecimalString();
        var parameters = new List<object[]>()
        {
            new object[]
            {
                sut2
            },
            new object[]
            {
                "xxxxxxxxxxxxxxxx"
            }
        };

        return parameters;
    }

    [Theory]
    [InlineData("Thu, 01 Jan 1970 00:00:00 GMT")]
    [InlineData("Mon, 29 Mar 2021 00:00:00 GMT")]
    public async Task IsClientSideResourceCached_ShouldCompareIfModifiedSinceToDateTime(string modified)
    {
        var sut = DateTime.Parse("Mon, 29 Mar 2021 00:00:00 GMT").AddDays(-1);
        bool isClientSideResourceCached = false;
        int statusCdoe = 100;
        await WebHostTestFactory.RunAsync(pipelineSetup: app =>
        {
            app.Use(async (context, next) =>
            {
                context.Request.Headers.AddOrUpdateHeader(HeaderNames.IfModifiedSince, $"{modified}");
                isClientSideResourceCached = context.Request.IsClientSideResourceCached(sut);
                context.Response.StatusCode = isClientSideResourceCached ? 304 : 200;
                await next();
            });
            app.Run(context =>
            {
                statusCdoe = context.Response.StatusCode;
                return Task.CompletedTask;
            });
        });

        Condition.FlipFlop(modified.Equals("Thu, 01 Jan 1970 00:00:00 GMT"), () =>
        {
            Assert.False(isClientSideResourceCached);
            Assert.Equal(200, statusCdoe);
        }, () =>
        {
            Assert.True(isClientSideResourceCached);
            Assert.Equal(304, statusCdoe);
        });
    }

    [Fact]
    public void AcceptMimeTypesOrderedByQuality_ShouldThrowArgumentNullException_WhenRequestIsNull()
    {
        HttpRequest request = null;

        var exception = Assert.Throws<ArgumentNullException>(() => request.AcceptMimeTypesOrderedByQuality());

        Assert.Equal("request", exception.ParamName);
    }

    [Theory]
    [InlineData("text/html,application/xml", new[] { "text/html,application/xml;q=0.9" })]
    [InlineData("text/html,application/xml", new[] { "application/xml;q=0.9, text/html" })]
    [InlineData("text/html,application/xml", new[] { "application/xml;q=0.9", "text/html" })]
    [InlineData("application/json,text/html,text/plain,application/xml", new[] { "application/xml;q=0.5, text/plain;q=0.8", "application/json, text/html;q=0.9" })]
    [InlineData("application/json,text/plain,*/*", new[] { "application/json, text/plain, */*" })]
    [InlineData("text/html,text/*,*/*", new[] { "*/*;q=0.5, text/*;q=0.8, text/html;q=0.9" })]
    [InlineData("application/json,text/xml", new[] { "application/json;q=0.8, text/xml;q=0.8" })]
    [InlineData("a/b,c/d", new[] { "e/f;q=0, c/d;level=1;q=0.25, a/b; Q=0.5" })]
    [InlineData("text/csv", new[] { "text/csv, application/xml;q=0" })]
    [InlineData("text/xml,application/json", new[] { "application/json; charset=utf-8; q=0.8, text/xml; q=0.9" })]
    [InlineData("text/xml,application/json", new[] { "application/json; profile=\"a,b;q=0.1\"; q=0.8, text/xml; q=0.9" })]
    [InlineData("text/xml,application/json", new[] { "application/json; profile=\"a\\\",b\"; q=0.8, text/xml; q=0.9" })]
    [InlineData("text/html,application/json", new[] { "text/plain;q=1.5, application/xml;q=-0.1, text/csv;q=abc, image/png;q=NaN, audio/mpeg;q=, application/json;q=0.5, text/html;q=1.000" })]
    [InlineData("application/json", new[] { "text/plain;q=.9, text/xml;q=00.9, text/csv;q=0.9999, text/html;q =0, application/xml;q=1.001, application/json;q=0.5" })]
    [InlineData("application/json,text/xml", new[] { ", , ;q=0.9, application/json, , text/xml;q=0.5, " })]
    [InlineData("", new string[0])]
    public void AcceptMimeTypesOrderedByQuality_ShouldPlaceMostPreferredFirst(string expected, string[] accept)
    {
        var context = new DefaultHttpContext();
        context.Request.Headers[HeaderNames.Accept] = accept;

        Assert.Equal(expected, string.Join(",", context.Request.AcceptMimeTypesOrderedByQuality()));
    }

    [Fact]
    public async Task AcceptMimeTypesOrderedByQuality_ShouldSelectPreferredFormatterInFaultDescriptorExceptionHandler()
    {
        using (var response = await WebHostTestFactory.RunAsync(
            services =>
            {
                services.AddFaultDescriptorOptions();
                services.AddXmlExceptionResponseFormatter();
                services.AddJsonExceptionResponseFormatter();
            },
            app =>
            {
                app.UseFaultDescriptorExceptionHandler();
                app.Run(_ => throw new NotFoundException());
            },
            responseFactory: client =>
            {
                var request = new HttpRequestMessage(HttpMethod.Get, "/");
                request.Headers.TryAddWithoutValidation(HeaderNames.Accept, "application/xml;q=0.5, application/json");
                return client.SendAsync(request);
            }))
        {
            var body = await response.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal("application/json", response.Content.Headers.ContentType.MediaType);
            Assert.Contains("\"status\": 404", body, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task AcceptMimeTypesOrderedByQuality_ShouldNotSelectExcludedFormatterInFaultDescriptorExceptionHandler()
    {
        using (var response = await WebHostTestFactory.RunAsync(
            services =>
            {
                services.AddFaultDescriptorOptions();
                services.AddXmlExceptionResponseFormatter();
            },
            app =>
            {
                app.UseFaultDescriptorExceptionHandler();
                app.Run(_ => throw new NotFoundException());
            },
            responseFactory: client =>
            {
                var request = new HttpRequestMessage(HttpMethod.Get, "/");
                request.Headers.TryAddWithoutValidation(HeaderNames.Accept, "text/csv, application/xml;q=0");
                return client.SendAsync(request);
            }))
        {
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.NotEqual("application/xml", response.Content.Headers.ContentType.MediaType);
        }
    }
}
