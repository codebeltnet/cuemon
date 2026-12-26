using System;
using System.Runtime.ExceptionServices;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

namespace Cuemon.AspNetCore.Mvc.Filters.Cacheable;
/// <summary>
/// A filter that will invoke filters implementing the <see cref="ICacheableObjectResult"/> interface.
/// </summary>
/// <seealso cref="ConfigurableAsyncResultFilter{HttpCacheableOptions}" />
public class HttpCacheableFilter : ConfigurableAsyncResultFilter<HttpCacheableOptions>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="HttpCacheableFilter"/> class.
    /// </summary>
    /// <param name="setup">The <see cref="HttpCacheableOptions" /> which need to be configured.</param>
    public HttpCacheableFilter(IOptions<HttpCacheableOptions> setup) : base(setup)
    {
    }

    /// <summary>
    /// Called asynchronously before the action result.
    /// </summary>
    /// <param name="context">The <see cref="ResultExecutingContext" />.</param>
    /// <param name="next">The <see cref="ResultExecutionDelegate" />. Invoked to execute the next result filter or the result itself.</param>
    /// <returns>A <see cref="Task" /> that on completion indicates the filter has executed.</returns>
    public override async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        var executed = false;
        ResultExecutedContext executedContext = null;
        ExceptionDispatchInfo executionException = null;
        ResultExecutionDelegate nextOnce = async () =>
        {
            if (!executed)
            {
                executed = true;
                try
                {
                    if (context.Result is ObjectResult result && result.Value is ICacheableObjectResult cacheableObjectResult)
                    {
                        var originalValue = result.Value;
                        result.Value = cacheableObjectResult.Value;
                        try
                        {
                            executedContext = await next().ConfigureAwait(false);
                        }
                        finally
                        {
                            result.Value = originalValue;
                        }
                    }
                    else
                    {
                        executedContext = await next().ConfigureAwait(false);
                    }
                }
                catch (Exception ex)
                {
                    executionException = ExceptionDispatchInfo.Capture(ex);
                    throw;
                }
            }
            else
            {
                executionException?.Throw();
            }
            return executedContext;
        };

        var responseAlreadyStarted = context.HttpContext.Response.HasStarted;
        if (!responseAlreadyStarted && !context.Cancel)
        {
            if (Options.UseCacheControl && StringValues.IsNullOrEmpty(context.HttpContext.Response.Headers.CacheControl))
            {
                context.HttpContext.Response.GetTypedHeaders().CacheControl = Options.CacheControl;
            }

            foreach (var filter in Options.Filters)
            {
                await filter.OnResultExecutionAsync(context, nextOnce).ConfigureAwait(false);
                if (context.HttpContext.Response.HasStarted || context.Cancel || executionException != null || executedContext is { Exception: not null, ExceptionHandled: false })
                {
                    break;
                }
            }
        }

        executionException?.Throw();

        if (executed)
        {
            if (executedContext is not { Canceled: true } &&
                executedContext is not { Exception: not null, ExceptionHandled: false } &&
                context.Result is ObjectResult result &&
                result.Value is ICacheableObjectResult cacheableObjectResult)
            {
                result.Value = cacheableObjectResult.Value;
                cacheableObjectResult.Value = null;
            }
        }
        else if (!context.Cancel && (responseAlreadyStarted || (!context.HttpContext.Response.HasStarted && context.HttpContext.Response.StatusCode != StatusCodes.Status304NotModified)))
        {
            if (context.Result is ObjectResult result && result.Value is ICacheableObjectResult cacheableObjectResult)
            {
                result.Value = cacheableObjectResult.Value;
                cacheableObjectResult.Value = null;
            }
            await nextOnce().ConfigureAwait(false);
        }
    }
}
