using System.Threading.Tasks;
using Cuemon.AspNetCore.Configuration;
using Cuemon.AspNetCore.Razor.TagHelpers;
using Cuemon.Extensions.AspNetCore.Configuration;
using Cuemon.Extensions.AspNetCore.Mvc.RazorPages.Assets;
using Codebelt.Extensions.Xunit;
using Codebelt.Extensions.Xunit.Hosting.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Cuemon.Extensions.AspNetCore.Mvc.RazorPages;
public class PageBaseExtensionsTest : Test
{
    public PageBaseExtensionsTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public async Task Page_RenderUrlForAppRole()
    {
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddRazorPages();
            services.Configure<CdnTagHelperOptions>(o =>
            {
                o.Scheme = ProtocolUriScheme.Https;
                o.BaseUrl = "nblcdn.net";
            });
            services.Configure<AppTagHelperOptions>(o =>
            {
                o.Scheme = ProtocolUriScheme.Relative;
                o.BaseUrl = "static.cuemon.net";
            });
        }, app =>
               {
                   app.UseRouting();
                   app.UseEndpoints(endpoints => { endpoints.MapRazorPages(); });
               }))
        {
            var client = filter.Host.GetTestClient();
            var result = await client.GetAsync("/AppUrl");
            var body = await result.Content.ReadAsStringAsync();

            TestOutput.WriteLine(body);

            Assert.Equal(@"<div class=""hero-bg"" style=""background-image: url('//static.cuemon.net/img/hero-solution.jpg');""></div>", body, ignoreLineEndingDifferences: true);
        }
    }

    [Fact]
    public async Task Page_RenderUrlForAppRole_WithCacheBusting()
    {
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddCacheBusting<FakeCacheBusting>();
            services.AddRazorPages();
            services.Configure<CdnTagHelperOptions>(o =>
            {
                o.Scheme = ProtocolUriScheme.Https;
                o.BaseUrl = "nblcdn.net";
            });
            services.Configure<AppTagHelperOptions>(o =>
            {
                o.Scheme = ProtocolUriScheme.Relative;
                o.BaseUrl = "static.cuemon.net";
            });
        }, app =>
               {
                   app.UseRouting();
                   app.UseEndpoints(endpoints => { endpoints.MapRazorPages(); });
               }))
        {
            var client = filter.Host.GetTestClient();
            var result = await client.GetAsync("/AppUrl");
            var body = await result.Content.ReadAsStringAsync();

            TestOutput.WriteLine(body);

            Assert.Equal(@"<div class=""hero-bg"" style=""background-image: url('//static.cuemon.net/img/hero-solution.jpg?v=00000000000000000000000000000000');""></div>", body, ignoreLineEndingDifferences: true);
        }
    }

    [Fact]
    public async Task Page_RenderUrlForCdnRole()
    {
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddRazorPages();
            services.Configure<CdnTagHelperOptions>(o =>
            {
                o.Scheme = ProtocolUriScheme.Https;
                o.BaseUrl = "nblcdn.net";
            });
            services.Configure<AppTagHelperOptions>(o =>
            {
                o.Scheme = ProtocolUriScheme.Relative;
                o.BaseUrl = "static.cuemon.net";
            });
        }, app =>
               {
                   app.UseRouting();
                   app.UseEndpoints(endpoints => { endpoints.MapRazorPages(); });
               }))
        {
            var client = filter.Host.GetTestClient();
            var result = await client.GetAsync("/CdnUrl");
            var body = await result.Content.ReadAsStringAsync();

            TestOutput.WriteLine(body);

            Assert.Equal(@"<div class=""factory-bg"" style=""background-image: url('https://nblcdn.net/img/devops-factory.png');""></div>", body, ignoreLineEndingDifferences: true);
        }
    }

    [Fact]
    public async Task Page_RenderUrlForCdnRole_WithCacheBusting()
    {
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddCacheBusting<FakeCacheBusting>();
            services.AddRazorPages();
            services.Configure<CdnTagHelperOptions>(o =>
            {
                o.Scheme = ProtocolUriScheme.Https;
                o.BaseUrl = "nblcdn.net";
            });
            services.Configure<AppTagHelperOptions>(o =>
            {
                o.Scheme = ProtocolUriScheme.Relative;
                o.BaseUrl = "static.cuemon.net";
            });
        }, app =>
               {
                   app.UseRouting();
                   app.UseEndpoints(endpoints => { endpoints.MapRazorPages(); });
               }))
        {
            var client = filter.Host.GetTestClient();
            var result = await client.GetAsync("/CdnUrl");
            var body = await result.Content.ReadAsStringAsync();

            TestOutput.WriteLine(body);

            Assert.Equal(@"<div class=""factory-bg"" style=""background-image: url('https://nblcdn.net/img/devops-factory.png?v=00000000000000000000000000000000');""></div>", body, ignoreLineEndingDifferences: true);
        }
    }

    [Theory]
    [InlineData("/app.js", "/app.js?v=00000000000000000000000000000000")]
    [InlineData("/app.js?module=1", "/app.js?module=1&v=00000000000000000000000000000000")]
    [InlineData("/app.js?a=1&b=2", "/app.js?a=1&b=2&v=00000000000000000000000000000000")]
    [InlineData("/sprite.svg#icon", "/sprite.svg?v=00000000000000000000000000000000#icon")]
    [InlineData("/sprite.svg#section?notquery", "/sprite.svg?v=00000000000000000000000000000000#section?notquery")]
    [InlineData("/sprite.svg?a=1#icon?b", "/sprite.svg?a=1&v=00000000000000000000000000000000#icon?b")]
    [InlineData("/app.js?", "/app.js?v=00000000000000000000000000000000")]
    [InlineData("/app.js?#top", "/app.js?v=00000000000000000000000000000000#top")]
    [InlineData("/app.js?a=1&", "/app.js?a=1&v=00000000000000000000000000000000")]
    [InlineData("/app.js?a=1&#top", "/app.js?a=1&v=00000000000000000000000000000000#top")]
    [InlineData("/app.js#", "/app.js?v=00000000000000000000000000000000#")]
    [InlineData("/app.js?#", "/app.js?v=00000000000000000000000000000000#")]
    [InlineData("/app.js?v=1", "/app.js?v=1&v=00000000000000000000000000000000")]
    [InlineData("/app.js?a=1&v=1#top", "/app.js?a=1&v=1&v=00000000000000000000000000000000#top")]
    [InlineData("/app.js?name=hello%20world&color=%23fff&plus=a+b", "/app.js?name=hello%20world&color=%23fff&plus=a+b&v=00000000000000000000000000000000")]
    [InlineData("https://cdn.example/app.js?mode=min#top", "https://cdn.example/app.js?mode=min&v=00000000000000000000000000000000#top")]
    [InlineData("", "?v=00000000000000000000000000000000")]
    [InlineData(null, "?v=00000000000000000000000000000000")]
    public void GetUrl_ShouldAddVersionToQuery(string src, string expected)
    {
        var services = new ServiceCollection().AddOptions().AddCacheBusting<FakeCacheBusting>().BuildServiceProvider();
        var sut = new FakePage() { PageContext = new PageContext() { HttpContext = new DefaultHttpContext() { RequestServices = services } } };

        Assert.Equal(expected, sut.GetAppUrl(src));
        Assert.Equal(expected, sut.GetCdnUrl(src));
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
    public void GetUrl_ShouldDistinguishQueryDelimitersFromLiteralCharacters(string src, string expected)
    {
        var services = new ServiceCollection()
            .AddOptions()
            .AddSingleton<ICacheBusting>(new StubCacheBusting("123"))
            .BuildServiceProvider();
        var sut = new FakePage() { PageContext = new PageContext() { HttpContext = new DefaultHttpContext() { RequestServices = services } } };

        Assert.Equal(expected, sut.GetAppUrl(src));
        Assert.Equal(expected, sut.GetCdnUrl(src));
    }

    [Fact]
    public void GetUrl_ShouldAddVersionToQuery_WithConfiguredBaseUrl()
    {
        var services = new ServiceCollection()
            .AddOptions()
            .Configure<AppTagHelperOptions>(o =>
            {
                o.Scheme = ProtocolUriScheme.Relative;
                o.BaseUrl = "static.cuemon.net";
            })
            .Configure<CdnTagHelperOptions>(o =>
            {
                o.Scheme = ProtocolUriScheme.Https;
                o.BaseUrl = "nblcdn.net";
            })
            .AddCacheBusting<FakeCacheBusting>()
            .BuildServiceProvider();
        var sut = new FakePage() { PageContext = new PageContext() { HttpContext = new DefaultHttpContext() { RequestServices = services } } };

        Assert.Equal("//static.cuemon.net/img/sprite.svg?a=1&v=00000000000000000000000000000000#icon", sut.GetAppUrl("img/sprite.svg?a=1#icon"));
        Assert.Equal("https://nblcdn.net/img/sprite.svg?a=1&v=00000000000000000000000000000000#icon", sut.GetCdnUrl("img/sprite.svg?a=1#icon"));
    }

    [Fact]
    public void GetUrl_ShouldPreserveUrl_WhenCacheBustingIsAbsent()
    {
        var services = new ServiceCollection().AddOptions().BuildServiceProvider();
        var sut = new FakePage() { PageContext = new PageContext() { HttpContext = new DefaultHttpContext() { RequestServices = services } } };

        Assert.Equal("/app.js?module=1#top", sut.GetAppUrl("/app.js?module=1#top"));
        Assert.Equal("/app.js?module=1#top", sut.GetCdnUrl("/app.js?module=1#top"));
    }

    [Theory]
    [InlineData(null, "/sprite.svg?v=#icon")]
    [InlineData("", "/sprite.svg?v=#icon")]
    public void GetUrl_ShouldPreserveEmptyVersionContract_WhenVersionIsNullOrEmpty(string version, string expected)
    {
        var services = new ServiceCollection()
            .AddOptions()
            .AddSingleton<ICacheBusting>(new StubCacheBusting(version))
            .BuildServiceProvider();
        var sut = new FakePage() { PageContext = new PageContext() { HttpContext = new DefaultHttpContext() { RequestServices = services } } };

        Assert.Equal(expected, sut.GetAppUrl("/sprite.svg#icon"));
        Assert.Equal(expected, sut.GetCdnUrl("/sprite.svg#icon"));
    }

    private sealed class StubCacheBusting : ICacheBusting
    {
        public StubCacheBusting(string version)
        {
            Version = version;
        }

        public string Version { get; }
    }

    private sealed class FakePage : Page
    {
        public override Task ExecuteAsync()
        {
            return Task.CompletedTask;
        }
    }
}
