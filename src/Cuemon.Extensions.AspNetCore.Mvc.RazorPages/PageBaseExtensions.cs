using Cuemon.AspNetCore.Configuration;
using Cuemon.AspNetCore.Razor.TagHelpers;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Cuemon.Extensions.AspNetCore.Mvc.RazorPages;
/// <summary>
/// Extension methods for the <see cref="PageBase"/> class.
/// </summary>
public static class PageBaseExtensions
{
    /// <summary>
    /// Gets the fully qualified URL for a static resource of your application.
    /// </summary>
    /// <param name="pageModel">The <see cref="PageBase"/> to extend.</param>
    /// <param name="src">The relative source of the static resource.</param>
    /// <returns>A concatenated string of the formatted base URL from <see cref="AppTagHelperOptions"/> and the specified <paramref name="src"/>.</returns>
    public static string GetAppUrl(this PageBase pageModel, string src)
    {
        return GetUrl<AppTagHelperOptions>(pageModel, src);
    }

    /// <summary>
    /// Gets the fully qualified URL for a static resource placed outside your application (typical CDN).
    /// </summary>
    /// <param name="pageModel">The <see cref="PageBase"/> to extend.</param>
    /// <param name="src">The relative source of the static resource.</param>
    /// <returns>A concatenated string of the formatted base URL from <see cref="CdnTagHelperOptions"/> and the specified <paramref name="src"/>.</returns>
    public static string GetCdnUrl(this PageBase pageModel, string src)
    {
        return GetUrl<CdnTagHelperOptions>(pageModel, src);
    }

    private static string GetUrl<TOptions>(PageBase pageModel, string src) where TOptions : TagHelperOptions, new()
    {
        var options = pageModel.HttpContext.RequestServices.GetRequiredService<IOptions<TOptions>>();
        var cb = pageModel.HttpContext.RequestServices.GetService<ICacheBusting>();
        var baseUrl = options.Value.GetFormattedBaseUrl();
        var path = cb != null ? new CacheBustingUrlResolver(cb).Resolve(src) : src;
        return string.Concat(baseUrl, path);
    }

    private sealed class CacheBustingUrlResolver : CacheBustingTagHelper<AppTagHelperOptions>
    {
        private static readonly IOptions<AppTagHelperOptions> EmptyOptions = Microsoft.Extensions.Options.Options.Create(new AppTagHelperOptions());

        public CacheBustingUrlResolver(ICacheBusting cacheBusting) : base(EmptyOptions, cacheBusting)
        {
        }

        public string Resolve(string path)
        {
            return ResolveUrl(path);
        }
    }
}
