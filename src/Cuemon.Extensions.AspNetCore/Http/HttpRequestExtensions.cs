using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Cuemon.AspNetCore.Http;
using Cuemon.Data.Integrity;
using Cuemon.Net.Http;
using Microsoft.AspNetCore.Http;

namespace Cuemon.Extensions.AspNetCore.Http;
/// <summary>
/// Extension methods for the <see cref="HttpRequest"/> class.
/// </summary>
public static class HttpRequestExtensions
{

    /// <summary>
    /// Returns the MIME type types from the HTTP Accept header of the <paramref name="request"/>, ordered by their quality values, e.g., preferred MIME types are first.
    /// </summary>
    /// <param name="request">The <see cref="HttpRequest"/> to extend.</param>
    /// <returns>
    /// A sequence of strings representing the MIME types from the HTTP Accept header of the <paramref name="request"/>, ordered by their quality values. A MIME type without a quality value has the default value of 1; media ranges with a quality value of 0 are excluded.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="request"/> cannot be null.
    /// </exception>
    public static IEnumerable<string> AcceptMimeTypesOrderedByQuality(this HttpRequest request)
    {
        Validator.ThrowIfNull(request);
        return request.Headers[HttpHeaderNames.Accept]
            .Where(accept => accept != null)
            .SelectMany(accept => SplitUnquoted(accept, ','))
            .Select(range => SplitUnquoted(range, ';').Select(raw => raw.Trim()).ToList())
            .Where(range => range[0].Length > 0)
            .Select(range => new { MediaType = range[0], Quality = ParseQuality(range) })
            .Where(range => range.Quality > 0)
            .OrderByDescending(range => range.Quality)
            .Select(range => range.MediaType)
            .ToList();
    }

    private static double ParseQuality(IEnumerable<string> range)
    {
        foreach (var parameter in range.Skip(1))
        {
            var equalsIndex = parameter.IndexOf('=');
            if (equalsIndex <= 0) { continue; }
            if (!parameter.Substring(0, equalsIndex).Trim().Equals("q", StringComparison.OrdinalIgnoreCase)) { continue; }
            if (equalsIndex != 1) { return 0; }
            return TryParseQualityValue(parameter.Substring(2), out var result) ? result : 0;
        }
        return 1; // https://www.rfc-editor.org/rfc/rfc9110#name-quality-values
    }

    private static bool TryParseQualityValue(string value, out double result)
    {
        result = 0;
        if (string.IsNullOrEmpty(value) || value.Length > 5) { return false; }

        var first = value[0];
        if (first != '0' && first != '1') { return false; }

        if (value.Length == 1)
        {
            result = first == '1' ? 1 : 0;
            return true;
        }

        if (value[1] != '.') { return false; }

        if (first == '1')
        {
            for (var i = 2; i < value.Length; i++)
            {
                if (value[i] != '0') { return false; }
            }
            result = 1;
            return true;
        }

        for (var i = 2; i < value.Length; i++)
        {
            if (value[i] < '0' || value[i] > '9') { return false; }
        }

        return double.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out result);
    }

    private static IEnumerable<string> SplitUnquoted(string value, char separator)
    {
        var start = 0;
        var inQuotes = false;
        var escaped = false;
        for (var i = 0; i < value.Length; i++)
        {
            var current = value[i];
            if (escaped)
            {
                escaped = false;
                continue;
            }
            if (inQuotes && current == '\\')
            {
                escaped = true;
                continue;
            }
            if (current == '"')
            {
                inQuotes = !inQuotes;
                continue;
            }
            if (!inQuotes && current == separator)
            {
                yield return value.Substring(start, i - start);
                start = i + 1;
            }
        }
        yield return value.Substring(start);
    }

    /// <summary>
    /// Determines whether the specified <paramref name="request"/> is served by either a GET or a HEAD method.
    /// </summary>
    /// <param name="request">An instance of the <see cref="HttpRequest"/> object.</param>
    /// <returns><c>true</c> if the specified <paramref name="request"/> is served by either a GET or a HEAD method; otherwise, <c>false</c>.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="request"/> cannot be null.
    /// </exception>
    public static bool IsGetOrHeadMethod(this HttpRequest request)
    {
        Validator.ThrowIfNull(request);
        return Decorator.Enclose(request).IsGetOrHeadMethod();
    }

    /// <summary>
    /// Determines whether a cached version of the requested resource is found client-side using the If-None-Match HTTP header.
    /// </summary>
    /// <param name="request">An instance of the <see cref="HttpRequest"/> object.</param>
    /// <param name="builder">A <see cref="ChecksumBuilder"/> that represents the integrity of the client.</param>
    /// <returns>
    ///     <c>true</c> if a cached version of the requested content is found client-side; otherwise, <c>false</c>.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="request"/> cannot be null -or
    /// <paramref name="builder"/> cannot be null.
    /// </exception>
    public static bool IsClientSideResourceCached(this HttpRequest request, ChecksumBuilder builder)
    {
        Validator.ThrowIfNull(request);
        return Decorator.Enclose(request).IsClientSideResourceCached(builder);
    }

    /// <summary>
    /// Determines whether a cached version of the requested resource is found client-side using the If-Modified-Since HTTP header.
    /// </summary>
    /// <param name="request">An instance of the <see cref="HttpRequest"/> object.</param>
    /// <param name="lastModified">A <see cref="DateTime"/> value that represents the modification date of the content.</param>
    /// <returns>
    ///     <c>true</c> if a cached version of the requested content is found client-side; otherwise, <c>false</c>.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="request"/> cannot be null.
    /// </exception>
    public static bool IsClientSideResourceCached(this HttpRequest request, DateTime lastModified)
    {
        Validator.ThrowIfNull(request);
        return Decorator.Enclose(request).IsClientSideResourceCached(lastModified);
    }
}
