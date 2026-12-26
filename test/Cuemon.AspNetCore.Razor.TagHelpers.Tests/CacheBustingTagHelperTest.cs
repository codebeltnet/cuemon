using System.Collections.Generic;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit;
using Cuemon.AspNetCore.Configuration;
using Cuemon.AspNetCore.Razor.TagHelpers.Assets;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Options;
using Xunit;

namespace Cuemon.AspNetCore.Razor.TagHelpers;
public class CacheBustingTagHelperTest : Test
{
    public CacheBustingTagHelperTest(ITestOutputHelper output) : base(output)
    {
    }

    [Theory]
    [InlineData("/js/app.js", "//cdn.unit/js/app.js?v=00000000000000000000000000000000")]
    [InlineData("~/js/app.js?module=1", "//cdn.unit/js/app.js?module=1&v=00000000000000000000000000000000")]
    [InlineData("/js/app.js?module=1", "//cdn.unit/js/app.js?module=1&v=00000000000000000000000000000000")]
    [InlineData("/js/app.js?a=1&b=2", "//cdn.unit/js/app.js?a=1&b=2&v=00000000000000000000000000000000")]
    [InlineData("/img/sprite.svg#icon", "//cdn.unit/img/sprite.svg?v=00000000000000000000000000000000#icon")]
    [InlineData("/img/sprite.svg#section?notquery", "//cdn.unit/img/sprite.svg?v=00000000000000000000000000000000#section?notquery")]
    [InlineData("/img/sprite.svg?a=1#icon?b", "//cdn.unit/img/sprite.svg?a=1&v=00000000000000000000000000000000#icon?b")]
    [InlineData("/js/app.js?", "//cdn.unit/js/app.js?v=00000000000000000000000000000000")]
    [InlineData("/js/app.js?#top", "//cdn.unit/js/app.js?v=00000000000000000000000000000000#top")]
    [InlineData("/js/app.js?a=1&", "//cdn.unit/js/app.js?a=1&v=00000000000000000000000000000000")]
    [InlineData("/js/app.js?a=1&#top", "//cdn.unit/js/app.js?a=1&v=00000000000000000000000000000000#top")]
    [InlineData("/js/app.js#", "//cdn.unit/js/app.js?v=00000000000000000000000000000000#")]
    [InlineData("/js/app.js?#", "//cdn.unit/js/app.js?v=00000000000000000000000000000000#")]
    [InlineData("/js/app.js?v=1", "//cdn.unit/js/app.js?v=1&v=00000000000000000000000000000000")]
    [InlineData("/js/app.js?a=1&v=1#top", "//cdn.unit/js/app.js?a=1&v=1&v=00000000000000000000000000000000#top")]
    [InlineData("/js/app.js?name=hello%20world&color=%23fff&plus=a+b", "//cdn.unit/js/app.js?name=hello%20world&color=%23fff&plus=a+b&v=00000000000000000000000000000000")]
    [InlineData("/files/what%3F.js#sec%201", "//cdn.unit/files/what%3F.js?v=00000000000000000000000000000000#sec%201")]
    [InlineData("", "//cdn.unit/?v=00000000000000000000000000000000")]
    [InlineData(null, "//cdn.unit/?v=00000000000000000000000000000000")]
    public async Task ProcessAsync_ShouldAddVersionToQuery(string src, string expected)
    {
        var sut = new CdnScriptTagHelper(Options.Create(new CdnTagHelperOptions() { BaseUrl = "cdn.unit" }), new FakeCacheBusting()) { Src = src };
        var output = new TagHelperOutput("cdn-script", new TagHelperAttributeList(), (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));

        await sut.ProcessAsync(new TagHelperContext(new TagHelperAttributeList(), new Dictionary<object, object>(), "unit"), output);

        Assert.Equal(expected, output.Attributes["src"].Value);
    }

    [Theory]
    [InlineData("/js/app.js?module=1#top", "/js/app.js?module=1&v=00000000000000000000000000000000#top")]
    [InlineData("https://cdn.example/js/app.js", "https://cdn.example/js/app.js?v=00000000000000000000000000000000")]
    [InlineData("https://cdn.example/js/app.js?mode=min#top", "https://cdn.example/js/app.js?mode=min&v=00000000000000000000000000000000#top")]
    [InlineData("https://cdn.example/js/app.js?name=a%20b&color=%23fff#sec?x", "https://cdn.example/js/app.js?name=a%20b&color=%23fff&v=00000000000000000000000000000000#sec?x")]
    public async Task ProcessAsync_ShouldAddVersionToQuery_WithDefaultOptions(string src, string expected)
    {
        var sut = new AppScriptTagHelper(Options.Create(new AppTagHelperOptions()), new FakeCacheBusting()) { Src = src };
        var output = new TagHelperOutput("app-script", new TagHelperAttributeList(), (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));

        await sut.ProcessAsync(new TagHelperContext(new TagHelperAttributeList(), new Dictionary<object, object>(), "unit"), output);

        Assert.Equal(expected, output.Attributes["src"].Value);
    }

    [Theory]
    [InlineData("/app.js?", "/app.js?v=123")]
    [InlineData("/app.js?search=what?", "/app.js?search=what?&v=123")]
    [InlineData("/app.js?redirect=/other?", "/app.js?redirect=/other?&v=123")]
    [InlineData("/app.js?search=what?#top", "/app.js?search=what?&v=123#top")]
    [InlineData("/app.js??", "/app.js??&v=123")]
    [InlineData("/assets/file&", "/assets/file&?v=123")]
    [InlineData("/assets/file&#top", "/assets/file&?v=123#top")]
    [InlineData("/app.js?a=1&", "/app.js?a=1&v=123")]
    public async Task ProcessAsync_ShouldDistinguishQueryDelimitersFromLiteralCharacters(string src, string expected)
    {
        var sut = new AppScriptTagHelper(Options.Create(new AppTagHelperOptions()), new StubCacheBusting("123")) { Src = src };
        var output = new TagHelperOutput("app-script", new TagHelperAttributeList(), (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));

        await sut.ProcessAsync(new TagHelperContext(new TagHelperAttributeList(), new Dictionary<object, object>(), "unit"), output);

        Assert.Equal(expected, output.Attributes["src"].Value);
    }

    [Fact]
    public async Task ProcessAsync_ShouldPreserveUrl_WhenCacheBustingIsAbsent()
    {
        var sut = new CdnLinkTagHelper(Options.Create(new CdnTagHelperOptions() { BaseUrl = "cdn.unit", Scheme = ProtocolUriScheme.Https })) { Href = "/css/site.css?theme=dark#main" };
        var output = new TagHelperOutput("cdn-link", new TagHelperAttributeList(), (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));

        await sut.ProcessAsync(new TagHelperContext(new TagHelperAttributeList(), new Dictionary<object, object>(), "unit"), output);

        Assert.Equal("https://cdn.unit/css/site.css?theme=dark#main", output.Attributes["href"].Value);
    }

    [Theory]
    [InlineData(null, "//cdn.unit/img/sprite.svg?v=#icon")]
    [InlineData("", "//cdn.unit/img/sprite.svg?v=#icon")]
    public async Task ProcessAsync_ShouldPreserveEmptyVersionContract_WhenVersionIsNullOrEmpty(string version, string expected)
    {
        var sut = new CdnImageTagHelper(Options.Create(new CdnTagHelperOptions() { BaseUrl = "cdn.unit" }), new StubCacheBusting(version)) { Src = "/img/sprite.svg#icon" };
        var output = new TagHelperOutput("cdn-img", new TagHelperAttributeList(), (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));

        await sut.ProcessAsync(new TagHelperContext(new TagHelperAttributeList(), new Dictionary<object, object>(), "unit"), output);

        Assert.Equal(expected, output.Attributes["src"].Value);
    }

    private sealed class StubCacheBusting : ICacheBusting
    {
        public StubCacheBusting(string version)
        {
            Version = version;
        }

        public string Version { get; }
    }
}
