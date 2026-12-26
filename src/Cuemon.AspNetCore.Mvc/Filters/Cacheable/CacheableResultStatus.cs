using System;
using Cuemon.AspNetCore.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace Cuemon.AspNetCore.Mvc.Filters.Cacheable;

internal static class CacheableResultStatus
{
    internal static bool IsEligible(ResultExecutingContext context, bool allowNotModified)
    {
        if (!IsEligibleStatusCode(context.HttpContext.Response.StatusCode, allowNotModified))
        {
            return false;
        }

        if (context.Result is IStatusCodeActionResult { StatusCode: { } resultStatusCode })
        {
            return IsEligibleStatusCode(resultStatusCode, allowNotModified);
        }

        return true;
    }

    internal static bool IsCacheableStatusCode(int statusCode)
    {
        return IsEligibleStatusCode(statusCode, true);
    }

    internal static void InvokeWithPendingStatusCode(HttpResponse response, int? pendingStatusCode, Action invoke)
    {
        var originalStatusCode = response.StatusCode;
        if (response.HasStarted ||
            originalStatusCode == StatusCodes.Status304NotModified ||
            !pendingStatusCode.HasValue ||
            pendingStatusCode.Value == originalStatusCode)
        {
            invoke();
            return;
        }

        response.StatusCode = pendingStatusCode.Value;
        var faulted = false;
        try
        {
            invoke();
        }
        catch
        {
            faulted = true;
            throw;
        }
        finally
        {
            if (!response.HasStarted && (faulted || response.StatusCode == pendingStatusCode.Value))
            {
                try
                {
                    response.StatusCode = originalStatusCode;
                }
                catch when (faulted)
                {
                    // Preserve the original provider exception if restoring the status code fails.
                }
            }
        }
    }

    private static bool IsEligibleStatusCode(int statusCode, bool allowNotModified)
    {
        return Decorator.Enclose(statusCode).IsSuccessStatusCode() || (allowNotModified && Decorator.Enclose(statusCode).IsNotModifiedStatusCode());
    }
}
