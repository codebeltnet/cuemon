using System;
using System.Buffers;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit;
using Codebelt.Extensions.Xunit.Hosting.AspNetCore;
using Cuemon.Data.Integrity;
using Cuemon.Extensions.AspNetCore.Http.Headers;
using Cuemon.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Net.Http.Headers;
using Xunit;

namespace Cuemon.AspNetCore.Http;
public class HttpResponseDecoratorExtensionsTest : Test
{
    public HttpResponseDecoratorExtensionsTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void AddOrUpdateEntityTagHeader_ShouldSetNotModified_WhenClientCacheMatches()
    {
        var warmupContext = new DefaultHttpContext();
        warmupContext.Request.Method = HttpMethods.Get;
        warmupContext.Response.StatusCode = StatusCodes.Status200OK;

        Decorator.Enclose(warmupContext.Response).AddOrUpdateEntityTagHeader(warmupContext.Request, new ChecksumBuilder(() => HashFactory.CreateFnv128()));

        var expectedEntityTag = warmupContext.Response.Headers[HeaderNames.ETag].ToString();
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Get;
        context.Response.StatusCode = StatusCodes.Status200OK;
        context.Request.Headers[HeaderNames.IfNoneMatch] = expectedEntityTag;

        Decorator.Enclose(context.Response).AddOrUpdateEntityTagHeader(context.Request, new ChecksumBuilder(() => HashFactory.CreateFnv128()));

        Assert.Equal(StatusCodes.Status304NotModified, context.Response.StatusCode);
        Assert.Equal(expectedEntityTag, context.Response.Headers[HeaderNames.ETag]);
    }

    [Fact]
    public void AddOrUpdateEntityTagHeader_ShouldAddWeakEntityTag_WhenRequested()
    {
        var context = new DefaultHttpContext();
        var builder = new ChecksumBuilder(() => HashFactory.CreateFnv128());

        context.Request.Method = HttpMethods.Get;
        context.Response.StatusCode = StatusCodes.Status200OK;

        Decorator.Enclose(context.Response).AddOrUpdateEntityTagHeader(context.Request, builder, true);

        Assert.StartsWith("W/\"", context.Response.Headers[HeaderNames.ETag].ToString(), StringComparison.Ordinal);
        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
    }

    [Fact]
    public void AddOrUpdateLastModifiedHeader_ShouldSetNotModified_WhenClientCacheMatches()
    {
        var context = new DefaultHttpContext();
        var lastModified = new DateTime(2024, 12, 24, 10, 11, 12, DateTimeKind.Utc);

        context.Request.Method = HttpMethods.Get;
        context.Response.StatusCode = StatusCodes.Status200OK;
        context.Request.Headers[HeaderNames.IfModifiedSince] = lastModified.ToString("R");

        Decorator.Enclose(context.Response).AddOrUpdateLastModifiedHeader(context.Request, lastModified);

        Assert.Equal(StatusCodes.Status304NotModified, context.Response.StatusCode);
        Assert.Equal(lastModified.ToString("R"), context.Response.Headers[HeaderNames.LastModified]);
    }

    [Fact]
    public void AddOrUpdateLastModifiedHeader_ShouldWriteHeader_WhenCacheDoesNotMatch()
    {
        var context = new DefaultHttpContext();
        var lastModified = new DateTime(2024, 12, 24, 10, 11, 12, DateTimeKind.Utc);

        context.Request.Method = HttpMethods.Get;
        context.Response.StatusCode = StatusCodes.Status200OK;
        context.Request.Headers[HeaderNames.IfModifiedSince] = lastModified.AddSeconds(-2).ToString("R");

        Decorator.Enclose(context.Response).AddOrUpdateLastModifiedHeader(context.Request, lastModified);

        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        Assert.Equal(lastModified.ToString("R"), context.Response.Headers[HeaderNames.LastModified]);
    }

    [Theory]
    [InlineData(DateTimeKind.Utc)]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public void AddOrUpdateLastModifiedHeader_ShouldRecognizeItsOwnHeader(DateTimeKind kind)
    {
        var lastModified = new DateTime(2024, 7, 24, 10, 11, 12, kind);
        var first = new DefaultHttpContext();
        first.Request.Method = HttpMethods.Get;
        Decorator.Enclose(first.Response).AddOrUpdateLastModifiedHeader(first.Request, lastModified);

        var second = new DefaultHttpContext();
        second.Request.Method = HttpMethods.Get;
        second.Request.Headers[HeaderNames.IfModifiedSince] = first.Response.Headers[HeaderNames.LastModified];
        Decorator.Enclose(second.Response).AddOrUpdateLastModifiedHeader(second.Request, lastModified);

        var third = new DefaultHttpContext();
        third.Request.Method = HttpMethods.Get;
        third.Request.Headers[HeaderNames.IfModifiedSince] = first.Response.Headers[HeaderNames.LastModified];
        Decorator.Enclose(third.Response).AddOrUpdateLastModifiedHeader(third.Request, lastModified.AddSeconds(1));

        Assert.Equal(StatusCodes.Status200OK, first.Response.StatusCode);
        Assert.Equal(StatusCodes.Status304NotModified, second.Response.StatusCode);
        Assert.Equal(StatusCodes.Status200OK, third.Response.StatusCode);
    }

    [Fact]
    public void AddOrUpdateEntityTagHeader_ShouldNotChangeSharedCacheValidator()
    {
        var validator = new CacheValidator(new EntityInfo(DateTime.UnixEpoch, DateTime.UnixEpoch), () => HashFactory.CreateFnv128());
        var expected = validator.Checksum.ToHexadecimalString();
        var first = new DefaultHttpContext();
        first.Request.Method = HttpMethods.Get;
        var second = new DefaultHttpContext();
        second.Request.Method = HttpMethods.Get;

        Decorator.Enclose(first.Response).AddOrUpdateEntityTagHeader(first.Request, validator);
        second.Request.Headers[HeaderNames.IfNoneMatch] = first.Response.Headers[HeaderNames.ETag];
        Decorator.Enclose(second.Response).AddOrUpdateEntityTagHeader(second.Request, validator);

        Assert.Equal(first.Response.Headers[HeaderNames.ETag], second.Response.Headers[HeaderNames.ETag]);
        Assert.Equal(StatusCodes.Status304NotModified, second.Response.StatusCode);
        Assert.Equal(expected, validator.Checksum.ToHexadecimalString());
    }

    [Fact]
    public void AddOrUpdateEntityTagHeader_ShouldProduceIndependentEntityTagsPerAcceptHeader_ForSharedCacheValidator()
    {
        var validator = new CacheValidator(new EntityInfo(DateTime.UnixEpoch, DateTime.UnixEpoch), () => HashFactory.CreateFnv128());
        var expected = validator.Checksum.ToHexadecimalString();

        var jsonFirst = new DefaultHttpContext();
        jsonFirst.Request.Method = HttpMethods.Get;
        jsonFirst.Request.Headers[HeaderNames.Accept] = "application/json";
        Decorator.Enclose(jsonFirst.Response).AddOrUpdateEntityTagHeader(jsonFirst.Request, validator);

        var xmlFirst = new DefaultHttpContext();
        xmlFirst.Request.Method = HttpMethods.Get;
        xmlFirst.Request.Headers[HeaderNames.Accept] = "application/xml";
        xmlFirst.Request.Headers[HeaderNames.IfNoneMatch] = jsonFirst.Response.Headers[HeaderNames.ETag];
        Decorator.Enclose(xmlFirst.Response).AddOrUpdateEntityTagHeader(xmlFirst.Request, validator);

        var jsonSecond = new DefaultHttpContext();
        jsonSecond.Request.Method = HttpMethods.Get;
        jsonSecond.Request.Headers[HeaderNames.Accept] = "application/json";
        jsonSecond.Request.Headers[HeaderNames.IfNoneMatch] = jsonFirst.Response.Headers[HeaderNames.ETag];
        Decorator.Enclose(jsonSecond.Response).AddOrUpdateEntityTagHeader(jsonSecond.Request, validator);

        var xmlSecond = new DefaultHttpContext();
        xmlSecond.Request.Method = HttpMethods.Get;
        xmlSecond.Request.Headers[HeaderNames.Accept] = "application/xml";
        xmlSecond.Request.Headers[HeaderNames.IfNoneMatch] = xmlFirst.Response.Headers[HeaderNames.ETag];
        Decorator.Enclose(xmlSecond.Response).AddOrUpdateEntityTagHeader(xmlSecond.Request, validator);

        Assert.NotEqual(jsonFirst.Response.Headers[HeaderNames.ETag], xmlFirst.Response.Headers[HeaderNames.ETag]);
        Assert.Equal(StatusCodes.Status200OK, xmlFirst.Response.StatusCode);
        Assert.Equal(jsonFirst.Response.Headers[HeaderNames.ETag], jsonSecond.Response.Headers[HeaderNames.ETag]);
        Assert.Equal(StatusCodes.Status304NotModified, jsonSecond.Response.StatusCode);
        Assert.Equal(xmlFirst.Response.Headers[HeaderNames.ETag], xmlSecond.Response.Headers[HeaderNames.ETag]);
        Assert.Equal(StatusCodes.Status304NotModified, xmlSecond.Response.StatusCode);
        Assert.Equal(expected, validator.Checksum.ToHexadecimalString());
    }

    [Theory]
    [InlineData(true, "W/\"{0}\"")]
    [InlineData(true, "\"{0}\"")]
    [InlineData(false, "W/\"{0}\"")]
    [InlineData(false, "\"{0}\"")]
    public void AddOrUpdateEntityTagHeader_ShouldUseWeakComparisonAndPreserveResponseWeakness(bool isWeak, string ifNoneMatchFormat)
    {
        var warmup = new DefaultHttpContext();
        warmup.Request.Method = HttpMethods.Get;
        Decorator.Enclose(warmup.Response).AddOrUpdateEntityTagHeader(warmup.Request, new ChecksumBuilder(() => HashFactory.CreateFnv128()), isWeak);
        var emittedEtag = warmup.Response.Headers[HeaderNames.ETag].ToString();
        var opaqueTag = emittedEtag.StartsWith("W/", StringComparison.Ordinal) ? emittedEtag.Substring(2).Trim('"') : emittedEtag.Trim('"');

        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Get;
        context.Request.Headers[HeaderNames.IfNoneMatch] = ifNoneMatchFormat.Replace("{0}", opaqueTag);
        Decorator.Enclose(context.Response).AddOrUpdateEntityTagHeader(context.Request, new ChecksumBuilder(() => HashFactory.CreateFnv128()), isWeak);

        Assert.Equal(StatusCodes.Status304NotModified, context.Response.StatusCode);
        Assert.Equal(emittedEtag, context.Response.Headers[HeaderNames.ETag].ToString());
    }

    [Fact]
    public void AddOrUpdateLastModifiedHeader_ShouldNotReturnNotModified_WhenIfNoneMatchIsPresent()
    {
        var context = new DefaultHttpContext();
        context.Request.Method = HttpMethods.Get;
        var lastModified = new DateTime(2024, 12, 24, 10, 11, 12, DateTimeKind.Utc);
        context.Request.Headers[HeaderNames.IfModifiedSince] = lastModified.ToString("R");
        context.Request.Headers[HeaderNames.IfNoneMatch] = "\"other\"";

        Decorator.Enclose(context.Response).AddOrUpdateLastModifiedHeader(context.Request, lastModified);

        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        Assert.Equal(lastModified.ToString("R"), context.Response.Headers[HeaderNames.LastModified]);
    }

    [Fact]
    public void AddOrUpdateEntityTagHeader_AndLastModifiedHeader_ShouldPreserveNonSuccessStatusCode()
    {
        var etagContext = new DefaultHttpContext();
        etagContext.Request.Method = HttpMethods.Get;
        etagContext.Response.StatusCode = StatusCodes.Status404NotFound;
        etagContext.Request.Headers[HeaderNames.IfNoneMatch] = "*";
        Decorator.Enclose(etagContext.Response).AddOrUpdateEntityTagHeader(etagContext.Request, new ChecksumBuilder(() => HashFactory.CreateFnv128()));

        var modifiedContext = new DefaultHttpContext();
        var lastModified = new DateTime(2024, 12, 24, 10, 11, 12, DateTimeKind.Utc);
        modifiedContext.Request.Method = HttpMethods.Get;
        modifiedContext.Response.StatusCode = StatusCodes.Status404NotFound;
        modifiedContext.Request.Headers[HeaderNames.IfModifiedSince] = lastModified.ToString("R");
        Decorator.Enclose(modifiedContext.Response).AddOrUpdateLastModifiedHeader(modifiedContext.Request, lastModified);

        Assert.Equal(StatusCodes.Status404NotFound, etagContext.Response.StatusCode);
        Assert.True(etagContext.Response.Headers.ContainsKey(HeaderNames.ETag));
        Assert.Equal(StatusCodes.Status404NotFound, modifiedContext.Response.StatusCode);
        Assert.Equal(lastModified.ToString("R"), modifiedContext.Response.Headers[HeaderNames.LastModified]);
    }

    [Theory]
    [InlineData("POST", StatusCodes.Status201Created, "*")]
    [InlineData("PUT", StatusCodes.Status200OK, "*")]
    [InlineData("DELETE", StatusCodes.Status204NoContent, "*")]
    [InlineData("POST", StatusCodes.Status201Created, "\"other\", {0}")]
    [InlineData("POST", StatusCodes.Status201Created, "{0}")]
    [InlineData("", StatusCodes.Status200OK, "{0}")]
    public void AddOrUpdateEntityTagHeader_ShouldNotSetNotModified_ForNonGetOrHeadMethods(string method, int initialStatusCode, string ifNoneMatchFormat)
    {
        var warmup = new DefaultHttpContext();
        warmup.Request.Method = HttpMethods.Get;
        Decorator.Enclose(warmup.Response).AddOrUpdateEntityTagHeader(warmup.Request, new ChecksumBuilder(() => HashFactory.CreateFnv128()));
        var expectedEntityTag = warmup.Response.Headers[HeaderNames.ETag].ToString();

        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Response.StatusCode = initialStatusCode;
        context.Request.Headers[HeaderNames.IfNoneMatch] = ifNoneMatchFormat.Replace("{0}", expectedEntityTag);

        Decorator.Enclose(context.Response).AddOrUpdateEntityTagHeader(context.Request, new ChecksumBuilder(() => HashFactory.CreateFnv128()));

        Assert.Equal(initialStatusCode, context.Response.StatusCode);
        Assert.Equal(expectedEntityTag, context.Response.Headers[HeaderNames.ETag].ToString());
    }

    [Theory]
    [InlineData("GET", "*")]
    [InlineData("HEAD", "*")]
    [InlineData("GET", "\"other\", W/{0}")]
    [InlineData("HEAD", "\"other\", W/{0}")]
    public void AddOrUpdateEntityTagHeader_ShouldSetNotModified_ForGetAndHeadMethods(string method, string ifNoneMatchFormat)
    {
        var warmup = new DefaultHttpContext();
        warmup.Request.Method = HttpMethods.Get;
        Decorator.Enclose(warmup.Response).AddOrUpdateEntityTagHeader(warmup.Request, new ChecksumBuilder(() => HashFactory.CreateFnv128()));
        var expectedEntityTag = warmup.Response.Headers[HeaderNames.ETag].ToString();

        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Response.StatusCode = StatusCodes.Status200OK;
        context.Request.Headers[HeaderNames.IfNoneMatch] = ifNoneMatchFormat.Replace("{0}", expectedEntityTag);

        Decorator.Enclose(context.Response).AddOrUpdateEntityTagHeader(context.Request, new ChecksumBuilder(() => HashFactory.CreateFnv128()));

        Assert.Equal(StatusCodes.Status304NotModified, context.Response.StatusCode);
        Assert.Equal(expectedEntityTag, context.Response.Headers[HeaderNames.ETag].ToString());
    }

    [Theory]
    [InlineData("POST", StatusCodes.Status201Created, DateTimeKind.Utc)]
    [InlineData("PUT", StatusCodes.Status200OK, DateTimeKind.Local)]
    [InlineData("DELETE", StatusCodes.Status204NoContent, DateTimeKind.Utc)]
    [InlineData("", StatusCodes.Status200OK, DateTimeKind.Utc)]
    public void AddOrUpdateLastModifiedHeader_ShouldNotSetNotModified_ForNonGetOrHeadMethods(string method, int initialStatusCode, DateTimeKind kind)
    {
        var lastModified = new DateTime(2024, 7, 24, 10, 11, 12, kind);
        var expectedHeader = lastModified.ToUniversalTime().ToString("R");

        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Response.StatusCode = initialStatusCode;
        context.Request.Headers[HeaderNames.IfModifiedSince] = expectedHeader;

        Decorator.Enclose(context.Response).AddOrUpdateLastModifiedHeader(context.Request, lastModified);

        Assert.Equal(initialStatusCode, context.Response.StatusCode);
        Assert.Equal(expectedHeader, context.Response.Headers[HeaderNames.LastModified].ToString());
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("HEAD")]
    public void AddOrUpdateLastModifiedHeader_ShouldSetNotModified_ForGetAndHeadMethods(string method)
    {
        var lastModified = new DateTime(2024, 12, 24, 10, 11, 12, DateTimeKind.Utc);
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Response.StatusCode = StatusCodes.Status200OK;
        context.Request.Headers[HeaderNames.IfModifiedSince] = lastModified.ToString("R");

        Decorator.Enclose(context.Response).AddOrUpdateLastModifiedHeader(context.Request, lastModified);

        Assert.Equal(StatusCodes.Status304NotModified, context.Response.StatusCode);
        Assert.Equal(lastModified.ToString("R"), context.Response.Headers[HeaderNames.LastModified].ToString());
    }

    [Fact]
    public async Task AddOrUpdateEntityTagHeader_ShouldWorkWithCacheableMiddleware_ForGetAndHeadConditionalRequests()
    {
        using (var filter = WebHostTestFactory.Create(pipelineSetup: app =>
               {
                   app.UseCacheControl(o =>
                   {
                       o.Validators.Clear();
                       o.Validators.Add(new EntityTagCacheableValidator());
                   });
                   app.Run(async context =>
                   {
                       await context.Response.Body.WriteAsync(Encoding.UTF8.GetBytes("This is "));
                       BuffersExtensions.Write(context.Response.BodyWriter, Encoding.UTF8.GetBytes("a test."));
                   });
               }))
        {
            var client = filter.Host.GetTestClient();

            var getFresh = await client.GetAsync("/");
            var getFreshBody = await getFresh.Content.ReadAsStringAsync();
            var etag = getFresh.Headers.ETag.ToString();

            var getCachedRequest = new HttpRequestMessage(HttpMethod.Get, "/");
            getCachedRequest.Headers.TryAddWithoutValidation(HeaderNames.IfNoneMatch, $"\"other\", W/{etag}");
            var getCached = await client.SendAsync(getCachedRequest);
            var getCachedBody = await getCached.Content.ReadAsStringAsync();

            var headCachedRequest = new HttpRequestMessage(HttpMethod.Head, "/");
            headCachedRequest.Headers.TryAddWithoutValidation(HeaderNames.IfNoneMatch, etag);
            var headCached = await client.SendAsync(headCachedRequest);
            var headCachedBody = await headCached.Content.ReadAsStringAsync();

            var getMismatchRequest = new HttpRequestMessage(HttpMethod.Get, "/");
            getMismatchRequest.Headers.TryAddWithoutValidation(HeaderNames.IfNoneMatch, "\"other\"");
            var getMismatch = await client.SendAsync(getMismatchRequest);
            var getMismatchBody = await getMismatch.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, getFresh.StatusCode);
            Assert.Equal("This is a test.", getFreshBody);
            Assert.NotNull(getFresh.Headers.CacheControl);

            Assert.Equal(HttpStatusCode.NotModified, getCached.StatusCode);
            Assert.Empty(getCachedBody);
            Assert.Equal(etag, getCached.Headers.ETag.ToString());
            Assert.NotNull(getCached.Headers.CacheControl);

            Assert.Equal(HttpStatusCode.NotModified, headCached.StatusCode);
            Assert.Empty(headCachedBody);
            Assert.Equal(etag, headCached.Headers.ETag.ToString());
            Assert.NotNull(headCached.Headers.CacheControl);

            Assert.Equal(HttpStatusCode.OK, getMismatch.StatusCode);
            Assert.Equal("This is a test.", getMismatchBody);
            Assert.Equal(etag, getMismatch.Headers.ETag.ToString());
        }
    }

    [Fact]
    public async Task AddOrUpdateEntityTagHeader_ShouldPreserveNonGetOrHeadStatusAndBody_ThroughCacheableMiddleware()
    {
        using (var filter = WebHostTestFactory.Create(pipelineSetup: app =>
               {
                   app.UseCacheControl(o =>
                   {
                       o.Validators.Clear();
                       o.Validators.Add(new EntityTagCacheableValidator());
                   });
                   app.Run(async context =>
                   {
                       if (HttpMethods.IsPost(context.Request.Method))
                       {
                           context.Response.StatusCode = StatusCodes.Status201Created;
                           await context.Response.WriteAsync("created");
                       }
                       else if (HttpMethods.IsPut(context.Request.Method))
                       {
                           context.Response.StatusCode = StatusCodes.Status200OK;
                           await context.Response.WriteAsync("updated");
                       }
                       else if (HttpMethods.IsDelete(context.Request.Method))
                       {
                           context.Response.StatusCode = StatusCodes.Status204NoContent;
                       }
                   });
               }))
        {
            var client = filter.Host.GetTestClient();

            var postSeed = await client.PostAsync("/", null);
            var postEtag = postSeed.Headers.ETag.ToString();

            var postWildcardRequest = new HttpRequestMessage(HttpMethod.Post, "/");
            postWildcardRequest.Headers.TryAddWithoutValidation(HeaderNames.IfNoneMatch, "*");
            var postWildcard = await client.SendAsync(postWildcardRequest);

            var postListRequest = new HttpRequestMessage(HttpMethod.Post, "/");
            postListRequest.Headers.TryAddWithoutValidation(HeaderNames.IfNoneMatch, $"\"other\", {postEtag}");
            var postList = await client.SendAsync(postListRequest);

            var putWildcardRequest = new HttpRequestMessage(HttpMethod.Put, "/");
            putWildcardRequest.Headers.TryAddWithoutValidation(HeaderNames.IfNoneMatch, "*");
            var putWildcard = await client.SendAsync(putWildcardRequest);

            var deleteWildcardRequest = new HttpRequestMessage(HttpMethod.Delete, "/");
            deleteWildcardRequest.Headers.TryAddWithoutValidation(HeaderNames.IfNoneMatch, "*");
            var deleteWildcard = await client.SendAsync(deleteWildcardRequest);

            Assert.Equal(HttpStatusCode.Created, postWildcard.StatusCode);
            Assert.Equal("created", await postWildcard.Content.ReadAsStringAsync());
            Assert.Equal(postEtag, postWildcard.Headers.ETag.ToString());

            Assert.Equal(HttpStatusCode.Created, postList.StatusCode);
            Assert.Equal("created", await postList.Content.ReadAsStringAsync());
            Assert.Equal(postEtag, postList.Headers.ETag.ToString());

            Assert.Equal(HttpStatusCode.OK, putWildcard.StatusCode);
            Assert.Equal("updated", await putWildcard.Content.ReadAsStringAsync());
            Assert.NotNull(putWildcard.Headers.ETag);

            Assert.Equal(HttpStatusCode.NoContent, deleteWildcard.StatusCode);
            Assert.Empty(await deleteWildcard.Content.ReadAsStringAsync());
            Assert.NotNull(deleteWildcard.Headers.ETag);
        }
    }

    [Theory]
    [InlineData("GET", StatusCodes.Status202Accepted)]
    [InlineData("HEAD", StatusCodes.Status202Accepted)]
    [InlineData("GET", StatusCodes.Status203NonAuthoritative)]
    [InlineData("GET", StatusCodes.Status204NoContent)]
    [InlineData("HEAD", StatusCodes.Status204NoContent)]
    [InlineData("GET", StatusCodes.Status206PartialContent)]
    public void AddOrUpdateEntityTagHeader_AndLastModifiedHeader_ShouldNotSetNotModified_ForNon200SuccessStatusCodes(string method, int initialStatusCode)
    {
        var etagContext = new DefaultHttpContext();
        etagContext.Request.Method = method;
        etagContext.Response.StatusCode = initialStatusCode;
        etagContext.Request.Headers[HeaderNames.IfNoneMatch] = "*";
        Decorator.Enclose(etagContext.Response).AddOrUpdateEntityTagHeader(etagContext.Request, new ChecksumBuilder(() => HashFactory.CreateFnv128()));

        var modifiedContext = new DefaultHttpContext();
        var lastModified = new DateTime(2024, 12, 24, 10, 11, 12, DateTimeKind.Utc);
        modifiedContext.Request.Method = method;
        modifiedContext.Response.StatusCode = initialStatusCode;
        modifiedContext.Request.Headers[HeaderNames.IfModifiedSince] = lastModified.ToString("R");
        Decorator.Enclose(modifiedContext.Response).AddOrUpdateLastModifiedHeader(modifiedContext.Request, lastModified);

        Assert.Equal(initialStatusCode, etagContext.Response.StatusCode);
        Assert.True(etagContext.Response.Headers.ContainsKey(HeaderNames.ETag));
        Assert.Equal(initialStatusCode, modifiedContext.Response.StatusCode);
        Assert.Equal(lastModified.ToString("R"), modifiedContext.Response.Headers[HeaderNames.LastModified].ToString());
    }

    [Fact]
    public async Task AddOrUpdateEntityTagHeader_ShouldPreserveNon200GetAndHeadResponses_ThroughCacheableMiddleware()
    {
        using (var filter = WebHostTestFactory.Create(pipelineSetup: app =>
               {
                   app.UseCacheControl(o =>
                   {
                       o.Validators.Clear();
                       o.Validators.Add(new EntityTagCacheableValidator());
                   });
                   app.Run(async context =>
                   {
                       if (context.Request.Path == "/accepted")
                       {
                           context.Response.StatusCode = StatusCodes.Status202Accepted;
                           if (HttpMethods.IsGet(context.Request.Method)) { await context.Response.WriteAsync("queued"); }
                       }
                       else if (context.Request.Path == "/empty")
                       {
                           context.Response.StatusCode = StatusCodes.Status204NoContent;
                       }
                   });
               }))
        {
            var client = filter.Host.GetTestClient();

            var getAcceptedRequest = new HttpRequestMessage(HttpMethod.Get, "/accepted");
            getAcceptedRequest.Headers.TryAddWithoutValidation(HeaderNames.IfNoneMatch, "*");
            var getAccepted = await client.SendAsync(getAcceptedRequest);

            var headAcceptedRequest = new HttpRequestMessage(HttpMethod.Head, "/accepted");
            headAcceptedRequest.Headers.TryAddWithoutValidation(HeaderNames.IfNoneMatch, "*");
            var headAccepted = await client.SendAsync(headAcceptedRequest);

            var getEmptyRequest = new HttpRequestMessage(HttpMethod.Get, "/empty");
            getEmptyRequest.Headers.TryAddWithoutValidation(HeaderNames.IfNoneMatch, "*");
            var getEmpty = await client.SendAsync(getEmptyRequest);

            var headEmptyRequest = new HttpRequestMessage(HttpMethod.Head, "/empty");
            headEmptyRequest.Headers.TryAddWithoutValidation(HeaderNames.IfNoneMatch, "*");
            var headEmpty = await client.SendAsync(headEmptyRequest);

            Assert.Equal(HttpStatusCode.Accepted, getAccepted.StatusCode);
            Assert.Equal("queued", await getAccepted.Content.ReadAsStringAsync());
            Assert.NotNull(getAccepted.Headers.ETag);

            Assert.Equal(HttpStatusCode.Accepted, headAccepted.StatusCode);
            Assert.Empty(await headAccepted.Content.ReadAsStringAsync());
            Assert.NotNull(headAccepted.Headers.ETag);

            Assert.Equal(HttpStatusCode.NoContent, getEmpty.StatusCode);
            Assert.Empty(await getEmpty.Content.ReadAsStringAsync());
            Assert.NotNull(getEmpty.Headers.ETag);

            Assert.Equal(HttpStatusCode.NoContent, headEmpty.StatusCode);
            Assert.Empty(await headEmpty.Content.ReadAsStringAsync());
            Assert.NotNull(headEmpty.Headers.ETag);
        }
    }
}
