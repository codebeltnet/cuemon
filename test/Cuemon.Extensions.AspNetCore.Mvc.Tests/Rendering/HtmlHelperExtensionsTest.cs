using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text.Encodings.Web;
using System.Threading.Tasks;
using Cuemon.Extensions.AspNetCore.Configuration;
using Codebelt.Extensions.Xunit;
using Codebelt.Extensions.Xunit.Hosting.AspNetCore;
using Codebelt.Extensions.Xunit.Hosting.AspNetCore.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Cuemon.Extensions.AspNetCore.Mvc.Rendering;
public class HtmlHelperExtensionsTest : Test
{
    public HtmlHelperExtensionsTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public async Task EnsureThatBothRazorPagesAndControllerViewAreWorking()
    {
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddAssemblyCacheBusting();
            services.AddControllersWithViews();
            services.AddRazorPages(o => o.Conventions.AddPageRoute("/", "/"));
        }, app =>
               {
                   app.UseStaticFiles();
                   app.UseRouting();
                   app.UseEndpoints(endpoints =>
                   {
                       endpoints.MapRazorPages();
                       endpoints.MapControllerRoute(
                           name: "default",
                           pattern: "{controller=Home}/{action=Index}");
                   });
               }))
        {
            var client = filter.Host.GetTestClient();
            var page = await client.GetAsync("/regions");
            var view = await client.GetAsync("/home");

            Assert.Equal(HttpStatusCode.OK, page.StatusCode);
            Assert.Equal(HttpStatusCode.OK, view.StatusCode);
        }
    }

    [Fact]
    public async Task UseWhen_ShouldRenderClassWithActiveKeywordOnRegionsAnchorTag_AsControllerIsRegionAndActionIsRegion()
    {
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddAssemblyCacheBusting();
            services.AddControllersWithViews();
        }, app =>
               {
                   app.UseStaticFiles();
                   app.UseRouting();
                   app.UseEndpoints(endpoints =>
                   {
                       endpoints.MapControllerRoute(
                           name: "default",
                           pattern: "{controller=Home}/{action=Index}");
                   });
               }))
        {
            var client = filter.Host.GetTestClient();
            var view = await client.GetAsync("/regions/da-dk/denmark");
            var sut = await view.Content.ReadAsStringAsync();

            TestOutput.WriteLine(sut);

            Assert.Equal(HttpStatusCode.OK, view.StatusCode);
            Assert.Contains("<li class=\"active\"><a href=\"/regions\">Regions</a></li>", sut);
            Assert.Contains("<li><a href=\"/\">Home</a></li>", sut);
        }
    }

    [Fact]
    public async Task UseWhen_ShouldRenderClassWithActiveKeywordOnHomeAnchorTag_AsControllerIsHomeAndActionIsIndex()
    {
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddAssemblyCacheBusting();
            services.AddControllersWithViews();
        }, app =>
               {
                   app.UseStaticFiles();
                   app.UseRouting();
                   app.UseEndpoints(endpoints =>
                   {
                       endpoints.MapControllerRoute(
                           name: "default",
                           pattern: "{controller=Home}/{action=Index}");
                   });
               }))
        {
            var client = filter.Host.GetTestClient();
            var view = await client.GetAsync("/");
            var sut = await view.Content.ReadAsStringAsync();

            TestOutput.WriteLine(sut);

            Assert.Equal(HttpStatusCode.OK, view.StatusCode);
            Assert.Contains("<li><a href=\"/regions\">Regions</a></li>", sut);
            Assert.Contains("<li class=\"active\"><a href=\"/\">Home</a></li>", sut);
        }
    }

    [Fact]
    public async Task UseWhen_ShouldRenderClassWithActiveKeywordOnRegionsAnchorTag_AsPerPageStructure()
    {
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddAssemblyCacheBusting();
            services.AddRazorPages(o =>
            {
                o.Conventions.AddPageRoute("/Regions/Index", "regions");
                o.Conventions.AddPageRoute("/Regions/CultureCollection", "regions/{regionName}/{regionDisplayName}");
            });
        }, app =>
               {
                   app.UseStaticFiles();
                   app.UseRouting();
                   app.UseEndpoints(endpoints =>
                   {
                       endpoints.MapRazorPages();
                   });
               }))
        {
            var client = filter.Host.GetTestClient();
            var page = await client.GetAsync("/regions/da-dk/denmark");
            var sut = await page.Content.ReadAsStringAsync();

            TestOutput.WriteLine(sut);

            Assert.Equal(HttpStatusCode.OK, page.StatusCode);
            Assert.Contains("<li class=\"active\"><a>Regions</a></li>", sut);
            Assert.Contains("<li><a>Home</a></li>", sut);
        }
    }

    [Fact]
    public async Task UseWhen_ShouldRenderClassWithActiveKeywordOnHomeAnchorTag_AsPerPageStructure()
    {
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddAssemblyCacheBusting();
            services.AddRazorPages(o =>
            {
                o.Conventions.AddPageRoute("/", "/");
                o.Conventions.AddPageRoute("/Regions/Index", "regions");
                o.Conventions.AddPageRoute("/Regions/CultureCollection", "/regions/{regionName}/{regionDisplayName}");
            });
        }, app =>
               {
                   app.UseStaticFiles();
                   app.UseRouting();
                   app.UseEndpoints(endpoints =>
                   {
                       endpoints.MapRazorPages();
                   });
               }))
        {
            var client = filter.Host.GetTestClient();
            var page = await client.GetAsync("/");
            var sut = await page.Content.ReadAsStringAsync();

            TestOutput.WriteLine(sut);

            Assert.Equal(HttpStatusCode.OK, page.StatusCode);
            Assert.Contains("<li><a>Regions</a></li>", sut);
            Assert.Contains("<li class=\"active\"><a>Home</a></li>", sut);
        }
    }

    [Fact]
    public void UseWhen_ShouldEvaluateBodyOnce_WhenSeveralTargetsAreSpecified()
    {
        var sut = CreateHtmlHelper(new RouteValueDictionary { { "page", "/About" }, { "controller", "Region" }, { "action", "Edit" } });

        var pageInvocations = 0;
        Assert.Equal("page-1", sut.UseWhenPage("/Index,/About,/Contact", () => $"page-{++pageInvocations}"));
        Assert.Equal(1, pageInvocations);

        var duplicatePageInvocations = 0;
        Assert.Equal("dup-1", sut.UseWhenPage("/About,/About,/about", () => $"dup-{++duplicatePageInvocations}"));
        Assert.Equal(1, duplicatePageInvocations);

        var viewInvocations = 0;
        Assert.Equal("view-1", sut.UseWhenView("List,Edit", "Home,Region", () => $"view-{++viewInvocations}"));
        Assert.Equal(1, viewInvocations);

        var duplicateActionInvocations = 0;
        Assert.Equal("act-1", sut.UseWhenView("Edit,edit", "Home,Region", () => $"act-{++duplicateActionInvocations}"));
        Assert.Equal(1, duplicateActionInvocations);

        var duplicateControllerInvocations = 0;
        Assert.Equal("ctl-1", sut.UseWhenView("List,Edit", "Region,region", () => $"ctl-{++duplicateControllerInvocations}"));
        Assert.Equal(1, duplicateControllerInvocations);

        var duplicateBothInvocations = 0;
        Assert.Equal("both-1", sut.UseWhenView("Edit,Edit", "Region,Region", () => $"both-{++duplicateBothInvocations}"));
        Assert.Equal(1, duplicateBothInvocations);

        var nullActionInvocations = 0;
        Assert.Equal("any-1", sut.UseWhenView(null, "Home,Region", () => $"any-{++nullActionInvocations}"));
        Assert.Equal(1, nullActionInvocations);
    }

    [Fact]
    public void UseWhen_ShouldEvaluateBodyOnce_WhenRouteActionIsMissing()
    {
        var sut = CreateHtmlHelper(new RouteValueDictionary { { "controller", "Region" } });
        var invocations = 0;

        Assert.Equal("hit-1", sut.UseWhenView("List,Edit", "Home,Region", () => $"hit-{++invocations}"));
        Assert.Equal(1, invocations);
    }

    [Fact]
    public void UseWhen_ShouldNotEvaluateBody_WhenNotMatched()
    {
        var sut = CreateHtmlHelper(new RouteValueDictionary { { "page", "/About" }, { "controller", "Region" }, { "action", "Edit" } });
        var invocations = 0;

        Assert.Null(sut.UseWhenPage("/Other,/Another", () => { invocations++; return "active"; }));
        Assert.Null(sut.UseWhenView("List,Index", "Home,Region", () => { invocations++; return "active"; }));
        Assert.Null(sut.UseWhenView("List,Edit", "Home,Other", () => { invocations++; return "active"; }));
        Assert.Equal(0, sut.UseWhenView("List,Index", "Home,Region", () => { invocations++; return 42; }));
        Assert.Null(sut.UseWhenPage("/Other", (Func<string>)(() => throw new InvalidOperationException("Must not be evaluated."))));
        Assert.Equal(0, invocations);

        var emptyRoute = CreateHtmlHelper(new RouteValueDictionary());
        Assert.Null(emptyRoute.UseWhenPage("/About", () => { invocations++; return "active"; }));
        Assert.Null(emptyRoute.UseWhenView("Edit", "Region", () => { invocations++; return "active"; }));
        Assert.Equal(0, invocations);
    }

    [Fact]
    public void UseWhen_ShouldPreserveHistoricalNullArgumentBehavior()
    {
        var sut = CreateHtmlHelper(new RouteValueDictionary { { "page", "/About" }, { "controller", "Region" }, { "action", "Edit" } });
        var emptyRoute = CreateHtmlHelper(new RouteValueDictionary());
        var invocations = 0;

        Assert.Throws<NullReferenceException>(() => sut.UseWhenPage(null, () => { invocations++; return "active"; }));
        Assert.Throws<NullReferenceException>(() => emptyRoute.UseWhenPage(null, () => { invocations++; return "active"; }));
        Assert.Throws<NullReferenceException>(() => sut.UseWhenView("Edit", null, () => { invocations++; return "active"; }));
        Assert.Throws<NullReferenceException>(() => emptyRoute.UseWhenView("Edit", null, () => { invocations++; return "active"; }));
        Assert.Equal(0, invocations);
    }

    [Fact]
    public void UseWhen_ShouldPreserveCommaSeparatedSegmentSemantics()
    {
        var emptyPage = CreateHtmlHelper(new RouteValueDictionary { { "page", "" } });
        var emptySegmentInvocations = 0;
        Assert.Equal("empty-1", emptyPage.UseWhenPage("", () => $"empty-{++emptySegmentInvocations}"));
        Assert.Equal(1, emptySegmentInvocations);

        var consecutiveCommaInvocations = 0;
        Assert.Equal("mid-1", emptyPage.UseWhenPage("/Index,,/About", () => $"mid-{++consecutiveCommaInvocations}"));
        Assert.Equal(1, consecutiveCommaInvocations);

        var regionRoute = CreateHtmlHelper(new RouteValueDictionary { { "controller", "Region" }, { "action", "Edit" } });
        var whitespaceInvocations = 0;
        Assert.Null(regionRoute.UseWhenView("List, Edit", "Home,Region", () => $"ws-{++whitespaceInvocations}"));
        Assert.Null(regionRoute.UseWhenView("List,Edit", "Home, Region", () => $"ws-{++whitespaceInvocations}"));
        Assert.Equal(0, whitespaceInvocations);

        var spacedRoute = CreateHtmlHelper(new RouteValueDictionary { { "controller", " Region" }, { "action", " Edit" } });
        Assert.Equal("ws-1", spacedRoute.UseWhenView("List, Edit", "Home, Region", () => $"ws-{++whitespaceInvocations}"));
        Assert.Equal(1, whitespaceInvocations);

        var caseInvocations = 0;
        Assert.Equal("ci-1", regionRoute.UseWhenView("LIST,edit", "HOME,region", () => $"ci-{++caseInvocations}"));
        Assert.Equal(1, caseInvocations);
    }

    [Fact]
    public void UseWhen_ShouldPropagateException_WhenMatchedBodyThrows()
    {
        var sut = CreateHtmlHelper(new RouteValueDictionary { { "page", "/About" }, { "controller", "Region" }, { "action", "Edit" } });
        var pageInvocations = 0;
        var expectedPageError = new InvalidOperationException("page failure");

        var actualPageError = Assert.Throws<InvalidOperationException>(() =>
            sut.UseWhenPage("/Index,/About,/Contact", (Func<string>)(() =>
            {
                pageInvocations++;
                throw expectedPageError;
            })));

        Assert.Same(expectedPageError, actualPageError);
        Assert.Equal(1, pageInvocations);

        var viewInvocations = 0;
        var expectedViewError = new InvalidOperationException("view failure");

        var actualViewError = Assert.Throws<InvalidOperationException>(() =>
            sut.UseWhenView("Edit,Edit", "Home,Region", (Func<string>)(() =>
            {
                viewInvocations++;
                throw expectedViewError;
            })));

        Assert.Same(expectedViewError, actualViewError);
        Assert.Equal(1, viewInvocations);
    }

    [Fact]
    public void UseWhen_ShouldPreserveHtmlEncodingBehavior()
    {
        var sut = CreateHtmlHelper(new RouteValueDictionary { { "page", "/About" }, { "controller", "Region" }, { "action", "Edit" } });

        var plainText = sut.UseWhenPage("/Index,/About", () => "<b>active</b>");
        Assert.Equal("<b>active</b>", plainText);
        Assert.Equal("&lt;b&gt;active&lt;/b&gt;", HtmlEncoder.Default.Encode(plainText));

        var html = new HtmlString("<b>active</b>");
        var htmlResult = sut.UseWhenView("List,Edit", "Home,Region", () => (IHtmlContent)html);
        Assert.Same(html, htmlResult);
        using (var writer = new StringWriter())
        {
            htmlResult.WriteTo(writer, HtmlEncoder.Default);
            Assert.Equal("<b>active</b>", writer.ToString());
        }
    }

    private static IHtmlHelper CreateHtmlHelper(RouteValueDictionary routeValues)
    {
        var proxy = DispatchProxy.Create<IHtmlHelper, HtmlHelperProxy>();
        ((HtmlHelperProxy)(object)proxy).SetRouteValues(routeValues);
        return proxy;
    }

    public class HtmlHelperProxy : DispatchProxy
    {
        private ViewContext _viewContext = new()
        {
            RouteData = new RouteData()
        };

        public void SetRouteValues(RouteValueDictionary routeValues)
        {
            _viewContext = new ViewContext()
            {
                RouteData = new RouteData(routeValues)
            };
        }

        protected override object Invoke(MethodInfo targetMethod, object[] args)
        {
            return targetMethod!.Name == "get_ViewContext" ? _viewContext : throw new NotSupportedException(targetMethod.Name);
        }
    }
}
