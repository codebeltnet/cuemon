using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;

namespace Cuemon.Extensions.Collections.Specialized;
/// <summary>
/// Extension methods for the <see cref="NameValueCollection"/> class.
/// </summary>
public static class NameValueCollectionExtensions
{
    /// <summary>
    /// Determines whether the specified <paramref name="nvc"/> contains an entry with the specified <paramref name="key"/>.
    /// </summary>
    /// <param name="nvc">The <see cref="NameValueCollection"/> to extend.</param>
    /// <param name="key">The key to locate in <paramref name="nvc"/>.</param>
    /// <returns><c>true</c> if the specified <paramref name="nvc"/> contains an entry with the <paramref name="key"/>; otherwise, <c>false</c>.</returns>
    /// <remarks>This method performs an <see cref="StringComparison.OrdinalIgnoreCase"/> search for <paramref name="key"/>.</remarks>
    public static bool ContainsKey(this NameValueCollection nvc, string key)
    {
        if (nvc == null) { return false; }
        if (key == null) { return false; }
        if (nvc.Get(key) == null)
        {
            return nvc.AllKeys.Contains(key, StringComparer.OrdinalIgnoreCase);
        }
        return true;
    }

    /// <summary>
    /// Creates a <see cref="IDictionary{TKey,TValue}"/> from the specified <paramref name="nvc"/>.
    /// </summary>
    /// <param name="nvc">The <see cref="NameValueCollection"/> to extend.</param>
    /// <param name="setup">The <see cref="DelimitedStringOptions"/> which may be configured.</param>
    /// <returns>A <see cref="IDictionary{TKey,TValue}"/> that is equivalent to the specified <paramref name="nvc"/>.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="nvc"/> cannot be null.
    /// </exception>
    /// <remarks>A key that is present without a value (<c>null</c>) is converted to an empty array, whereas an empty value is converted to an array with one empty string.</remarks>
    public static IDictionary<string, string[]> ToDictionary(this NameValueCollection nvc, Action<DelimitedStringOptions> setup = null)
    {
        Validator.ThrowIfNull(nvc);
        var result = new Dictionary<string, string[]>();
        foreach (string item in nvc)
        {
            var value = nvc[item];
            if (value == null)
            {
                result.Add(item, Array.Empty<string>());
            }
            else if (string.IsNullOrWhiteSpace(value))
            {
                result.Add(item, value.Split(new[] { Patterns.Configure(setup).Delimiter }, StringSplitOptions.None)); // DelimitedString.Split rejects blank values, yet the delimiter itself may be white-space (e.g., tab)
            }
            else
            {
                result.Add(item, DelimitedString.Split(value, setup));
            }
        }
        return result;
    }
}
