using System;
using System.IO;
using System.Threading.Tasks;
using Cuemon.AspNetCore.Http;
using Cuemon.Configuration;
using Cuemon.Data.Integrity;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace Cuemon.AspNetCore.Mvc.Filters.Cacheable;
/// <summary>
/// A filter that computes the response body and applies an appropriate HTTP Etag header.
/// </summary>
/// <seealso cref="HttpCacheableFilter" />
public class HttpEntityTagHeaderFilter : IConfigurable<HttpEntityTagHeaderOptions>, ICacheableAsyncResultFilter
{
    /// <summary>
    /// Initializes a new instance of the <see cref="HttpEntityTagHeaderFilter"/> class.
    /// </summary>
    /// <param name="setup">The <see cref="HttpEntityTagHeaderOptions" /> which may be configured.</param>
    public HttpEntityTagHeaderFilter(Action<HttpEntityTagHeaderOptions> setup = null)
    {
        Options = Patterns.Configure(setup);
    }

    /// <summary>
    /// Called asynchronously before the action result.
    /// </summary>
    /// <param name="context">The <see cref="ResultExecutingContext" />.</param>
    /// <param name="next">The <see cref="ResultExecutionDelegate" />. Invoked to execute the next result filter or the result itself.</param>
    /// <returns>A <see cref="Task" /> that on completion indicates the filter has executed.</returns>
    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        if (context.HttpContext.Response.HasStarted || context.Cancel || !Decorator.Enclose(context.HttpContext.Request).IsGetOrHeadMethod() || !IsEligibleForEntityTag(context))
        {
            return;
        }

        var useFallbackToEntityTagResponseParser = true;
        if (Options.HasEntityTagProvider && context.Result is ObjectResult objectResult && objectResult.Value is IEntityDataIntegrity integrity && integrity.Checksum.HasValue)
        {
            useFallbackToEntityTagResponseParser = false;
            Options.EntityTagProvider.Invoke(integrity, context.HttpContext);
        }

        if (useFallbackToEntityTagResponseParser && Options.HasEntityTagResponseParser && Options.UseEntityTagResponseParser)
        {
            var statusCodeBeforeBodyRead = context.HttpContext.Response.StatusCode;
            if (context.Result is ObjectResult result && result.Value is ICacheableObjectResult cacheableObjectResult)
            {
                var originalValue = result.Value;
                result.Value = cacheableObjectResult.Value;
                try
                {
                    await InvokeEntityTagResponseParser(context, next, statusCodeBeforeBodyRead).ConfigureAwait(false);
                }
                finally
                {
                    result.Value = originalValue;
                }
            }
            else
            {
                await InvokeEntityTagResponseParser(context, next, statusCodeBeforeBodyRead).ConfigureAwait(false);
            }
        }
    }

    private static bool IsEligibleForEntityTag(ResultExecutingContext context)
    {
        if (!IsCacheableStatusCode(context.HttpContext.Response.StatusCode)) { return false; }
        if (context.Result is IStatusCodeActionResult { StatusCode: { } resultStatusCode })
        {
            return IsCacheableStatusCode(resultStatusCode);
        }
        return true;
    }

    private static bool IsCacheableStatusCode(int statusCode)
    {
        return Decorator.Enclose(statusCode).IsSuccessStatusCode() || Decorator.Enclose(statusCode).IsNotModifiedStatusCode();
    }

    private async Task InvokeEntityTagResponseParser(ResultExecutingContext context, ResultExecutionDelegate next, int statusCodeBeforeBodyRead)
    {
        using (var ms = new MemoryStream())
        {
            var body = context.HttpContext.Response.Body;
            var bodyFeature = context.HttpContext.Features.Get<IHttpResponseBodyFeature>();
            var bodyStreamFeature = new StreamResponseBodyFeature(ms);
            context.HttpContext.Features.Set<IHttpResponseBodyFeature>(bodyStreamFeature);
            ResultExecutedContext executedContext;
            try
            {
                executedContext = await next().ConfigureAwait(false);
                if (executedContext is not { Exception: not null, ExceptionHandled: false })
                {
                    await bodyStreamFeature.Writer.FlushAsync(context.HttpContext.RequestAborted).ConfigureAwait(false);
                }
            }
            finally
            {
                context.HttpContext.Features.Set(bodyFeature);
            }

            if (executedContext is { Exception: not null, ExceptionHandled: false }) { return; } // leave the response to whoever handles the exception

            if (statusCodeBeforeBodyRead == StatusCodes.Status304NotModified &&
                Decorator.Enclose(context.HttpContext.Response.StatusCode).IsSuccessStatusCode())
            {
                context.HttpContext.Response.StatusCode = statusCodeBeforeBodyRead;
            }

            if (executedContext is not { Canceled: true } && IsCacheableStatusCode(context.HttpContext.Response.StatusCode))
            {
                ms.Seek(0, SeekOrigin.Begin);
                Options.EntityTagResponseParser.Invoke(ms, context.HttpContext.Request, context.HttpContext.Response);
            }

            if (!Decorator.Enclose(context.HttpContext.Response.StatusCode).IsNotModifiedStatusCode() &&
                !HttpMethods.IsHead(context.HttpContext.Request.Method) &&
                ms.Length > 0)
            {
                ms.Seek(0, SeekOrigin.Begin);
                await ms.CopyToAsync(body, context.HttpContext.RequestAborted).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Gets the configured options of this instance.
    /// </summary>
    /// <value>The configured options of this instance.</value>
    public HttpEntityTagHeaderOptions Options { get; }
}
