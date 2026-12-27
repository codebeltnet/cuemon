using System;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Cuemon.Extensions.AspNetCore.Mvc.Rendering;
/// <summary>
/// Extension methods for the <see cref="IHtmlHelper"/> interface.
/// </summary>
public static class HtmlHelperExtensions
{
    /// <summary>
    /// Creates a value of <typeparamref name="T"/> when the specified <paramref name="action"/> name and <paramref name="controller"/> name is matched in <see cref="ActionContext.RouteData"/>.
    /// </summary>
    /// <typeparam name="T">The type of the value for the matched action method.</typeparam>
    /// <param name="helper">The <see cref="IHtmlHelper"/> to extend.</param>
    /// <param name="action">The action name to match.</param>
    /// <param name="controller">The controller name to match.</param>
    /// <param name="body">The function delegate that, when both <paramref name="action"/> and <paramref name="controller"/> is matched in <see cref="ActionContext.RouteData"/>, returns <typeparamref name="T"/>.</param>
    /// <returns>Either the value of the function delegate <paramref name="body"/> or <b>default(T)</b>.</returns>
    public static T UseWhenView<T>(this IHtmlHelper helper, string action, string controller, Func<T> body)
    {
        return IsMatch(helper, action, controller, "controller", "action") ? body() : default;
    }

    /// <summary>
    /// Creates a value of <typeparamref name="T"/> when the specified <paramref name="target"/> name is matched in <see cref="ActionContext.RouteData"/>.
    /// </summary>
    /// <typeparam name="T">The type of the value for the matched action method.</typeparam>
    /// <param name="helper">The <see cref="IHtmlHelper"/> to extend.</param>
    /// <param name="target">The page name to match.</param>
    /// <param name="body">The function delegate that, when <paramref name="target"/> is matched in <see cref="ActionContext.RouteData"/>, returns <typeparamref name="T"/>.</param>
    /// <returns>Either the value of the function delegate <paramref name="body"/> or <b>default(T)</b>.</returns>
    public static T UseWhenPage<T>(this IHtmlHelper helper, string target, Func<T> body)
    {
        return IsMatch(helper, null, target, "page", null) ? body() : default;
    }

    private static bool IsMatch(IHtmlHelper helper, string template, string target, string routeTarget, string routeTemplate)
    {
        var routeValues = helper.ViewContext.RouteData.Values;
        var viewTarget = routeValues[routeTarget] as string;
        var targetSpan = target.AsSpan(0, target.Length);
        if (viewTarget == null || !ContainsSegment(targetSpan, viewTarget))
        {
            return false;
        }
        if (template == null)
        {
            return true;
        }
        var viewTemplate = routeValues[routeTemplate] as string;
        return viewTemplate == null || ContainsSegment(template.AsSpan(), viewTemplate);
    }

    private static bool ContainsSegment(ReadOnlySpan<char> values, string candidate)
    {
        var candidateSpan = candidate.AsSpan();
        foreach (var range in values.Split(','))
        {
            if (values[range].Equals(candidateSpan, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }
}
