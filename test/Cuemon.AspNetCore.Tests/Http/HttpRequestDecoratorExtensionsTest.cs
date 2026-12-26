using System;
using Codebelt.Extensions.Xunit;
using Cuemon.Data.Integrity;
using Cuemon.Extensions.AspNetCore.Data.Integrity;
using Cuemon.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;
using Xunit;

namespace Cuemon.AspNetCore.Http;
public class HttpRequestDecoratorExtensionsTest : Test
{
    public HttpRequestDecoratorExtensionsTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void IsGetOrHeadMethod_ShouldRecognizeSupportedMethods()
    {
        var getContext = new DefaultHttpContext();
        getContext.Request.Method = HttpMethods.Get;
        var headContext = new DefaultHttpContext();
        headContext.Request.Method = HttpMethods.Head;
        var postContext = new DefaultHttpContext();
        postContext.Request.Method = HttpMethods.Post;

        Assert.True(Decorator.Enclose(getContext.Request).IsGetOrHeadMethod());
        Assert.True(Decorator.Enclose(headContext.Request).IsGetOrHeadMethod());
        Assert.False(Decorator.Enclose(postContext.Request).IsGetOrHeadMethod());
    }

    [Fact]
    public void IsClientSideResourceCached_ShouldRecognizeMatchingEntityTag()
    {
        var context = new DefaultHttpContext();
        var builder = new ChecksumBuilder(() => HashFactory.CreateFnv128());
        var entityTag = string.Concat("\"", builder.Checksum.ToHexadecimalString(), "\"");

        context.Request.Headers[HeaderNames.IfNoneMatch] = entityTag;

        Assert.True(Decorator.Enclose(context.Request).IsClientSideResourceCached(builder));
    }

    [Fact]
    public void IsClientSideResourceCached_ShouldReturnFalse_WhenEntityTagHeaderIsMissing()
    {
        var context = new DefaultHttpContext();
        var builder = new ChecksumBuilder(() => HashFactory.CreateFnv128());

        Assert.False(Decorator.Enclose(context.Request).IsClientSideResourceCached(builder));
    }

    [Fact]
    public void IsClientSideResourceCached_ShouldRecognizeIfModifiedSinceHeader()
    {
        var context = new DefaultHttpContext();
        var lastModified = new DateTime(2024, 12, 24, 10, 11, 12, DateTimeKind.Utc);

        context.Request.Headers[HeaderNames.IfModifiedSince] = lastModified.ToString("R");

        Assert.True(Decorator.Enclose(context.Request).IsClientSideResourceCached(lastModified.AddMilliseconds(900)));
        Assert.False(Decorator.Enclose(context.Request).IsClientSideResourceCached(lastModified.AddSeconds(1)));
    }

    [Theory]
    [InlineData("\"{0}\"", true)]
    [InlineData("W/\"{0}\"", true)]
    [InlineData("\"other\", W/\"{0}\"", true)]
    [InlineData("\"other\", \"{0}\", \"another\"", true)]
    [InlineData("*", true)]
    [InlineData("*, \"other\"", false)]
    [InlineData("\"other\", *", false)]
    [InlineData("*, \"{0}\"", false)]
    [InlineData("\"other\"", false)]
    [InlineData("\"\"", false)]
    [InlineData("{0}", false)]
    [InlineData("not-a-valid-etag", false)]
    public void IsClientSideResourceCached_ShouldEvaluateEveryEntityTag(string format, bool expected)
    {
        var context = new DefaultHttpContext();
        var builder = new ChecksumBuilder(() => HashFactory.CreateFnv128());
        context.Request.Headers[HeaderNames.IfNoneMatch] = format.Replace("{0}", builder.Checksum.ToHexadecimalString());

        Assert.Equal(expected, Decorator.Enclose(context.Request).IsClientSideResourceCached(builder));
    }

    [Fact]
    public void IsClientSideResourceCached_ShouldEvaluateMultipleIfNoneMatchHeaderLines()
    {
        var context = new DefaultHttpContext();
        var builder = new ChecksumBuilder(() => HashFactory.CreateFnv128());
        context.Request.Headers.Append(HeaderNames.IfNoneMatch, "\"other\"");
        context.Request.Headers.Append(HeaderNames.IfNoneMatch, $"W/\"{builder.Checksum.ToHexadecimalString()}\"");

        Assert.True(Decorator.Enclose(context.Request).IsClientSideResourceCached(builder));
    }

    [Fact]
    public void IsClientSideResourceCached_ShouldUseOrdinalComparisonForEntityTag()
    {
        var context = new DefaultHttpContext();
        var builder = new ChecksumBuilder(() => HashFactory.CreateFnv128());
        context.Request.Headers[HeaderNames.IfNoneMatch] = $"\"{builder.Checksum.ToHexadecimalString().ToUpperInvariant()}\"";

        Assert.False(Decorator.Enclose(context.Request).IsClientSideResourceCached(builder));
    }

    [Fact]
    public void IsClientSideResourceCached_ShouldNotComputeChecksum_WhenIfNoneMatchHeaderIsMissing()
    {
        var context = new DefaultHttpContext();
        var invoked = false;
        var builder = new ChecksumBuilder(() =>
        {
            invoked = true;
            return HashFactory.CreateFnv128();
        });

        Assert.False(Decorator.Enclose(context.Request).IsClientSideResourceCached(builder));
        Assert.False(invoked);
    }

    [Theory]
    [InlineData("\"other\"")]
    [InlineData("*")]
    [InlineData("")]
    [InlineData("not-a-valid-etag")]
    public void IsClientSideResourceCached_ShouldIgnoreIfModifiedSince_WhenIfNoneMatchIsPresent(string ifNoneMatch)
    {
        var context = new DefaultHttpContext();
        var lastModified = new DateTime(2024, 12, 24, 10, 11, 12, DateTimeKind.Utc);
        context.Request.Headers[HeaderNames.IfModifiedSince] = lastModified.ToString("R");

        Assert.True(Decorator.Enclose(context.Request).IsClientSideResourceCached(lastModified));

        context.Request.Headers[HeaderNames.IfNoneMatch] = ifNoneMatch;

        Assert.False(Decorator.Enclose(context.Request).IsClientSideResourceCached(lastModified));
    }

    [Theory]
    [InlineData(DateTimeKind.Unspecified)]
    [InlineData(DateTimeKind.Utc)]
    public void IsClientSideResourceCached_ShouldReturnFalse_WhenLastModifiedIsMinValue(DateTimeKind kind)
    {
        var context = new DefaultHttpContext();
        context.Request.Headers[HeaderNames.IfModifiedSince] = new DateTime(2024, 12, 24, 10, 11, 12, DateTimeKind.Utc).ToString("R");

        Assert.False(Decorator.Enclose(context.Request).IsClientSideResourceCached(DateTime.SpecifyKind(DateTime.MinValue, kind)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-date")]
    [InlineData("2024-12-24T10:11:12Z")]
    public void IsClientSideResourceCached_ShouldReturnFalse_WhenIfModifiedSinceIsMissingOrMalformed(string ifModifiedSince)
    {
        var context = new DefaultHttpContext();
        var lastModified = new DateTime(2024, 12, 24, 10, 11, 12, DateTimeKind.Utc);
        if (ifModifiedSince != null)
        {
            context.Request.Headers[HeaderNames.IfModifiedSince] = ifModifiedSince;
        }

        Assert.False(Decorator.Enclose(context.Request).IsClientSideResourceCached(lastModified));
    }

    [Theory]
    [InlineData("Tue, 24 Dec 2024 10:11:12 GMT")]
    [InlineData("Tuesday, 24-Dec-24 10:11:12 GMT")]
    [InlineData("Tue Dec 24 10:11:12 2024")]
    public void IsClientSideResourceCached_ShouldRecognizeAllHttpDateFormats(string ifModifiedSince)
    {
        var context = new DefaultHttpContext();
        var lastModified = new DateTime(2024, 12, 24, 10, 11, 12, DateTimeKind.Utc);
        context.Request.Headers[HeaderNames.IfModifiedSince] = ifModifiedSince;

        Assert.True(Decorator.Enclose(context.Request).IsClientSideResourceCached(lastModified));
    }
}
