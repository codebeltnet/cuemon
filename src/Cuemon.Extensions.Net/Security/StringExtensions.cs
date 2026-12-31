using System;
using System.Globalization;
using System.Linq;
using System.Security;
using Cuemon.Net;
using Cuemon.Security.Cryptography;

namespace Cuemon.Extensions.Net.Security;
/// <summary>
/// Extension methods for the <see cref="string"/> class.
/// </summary>
public static class StringExtensions
{
    /// <summary>
    /// Converts the specified <paramref name="uriString"/> to a signed and tampering protected <see cref="Uri"/>.
    /// </summary>
    /// <param name="uriString">The URI to protect from tampering.</param>
    /// <param name="secret">The secret key for the encryption.</param>
    /// <param name="start">The time, expressed as the Coordinated Universal Time (UTC), at which the signed URI becomes valid.</param>
    /// <param name="expiry">The time, expressed as the Coordinated Universal Time (UTC), at which the signed URI becomes invalid.</param>
    /// <param name="setup">The <see cref="SignedUriOptions"/> which may be configured.</param>
    /// <returns>A <see cref="Uri"/> that is equivalent to <paramref name="uriString"/> but signed and protected from tampering.</returns>
    /// <remarks>If either of <paramref name="start"/> or <paramref name="expiry"/> has a <see cref="DateTime.Kind"/> different from <see cref="DateTimeKind.Utc"/>, they will be adjusted without changing the value of the <see cref="DateTime"/> itself.</remarks>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="uriString"/> cannot be null - or -
    /// <paramref name="secret"/> cannot be null.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="uriString"/> cannot be empty or consist only of white-space characters.
    /// </exception>
    /// <seealso cref="ValidateSignedUri"/>
    public static Uri ToSignedUri(this string uriString, byte[] secret, DateTime? start = null, DateTime? expiry = null, Action<SignedUriOptions> setup = null)
    {
        Validator.ThrowIfNullOrWhitespace(uriString);
        Validator.ThrowIfNull(secret);

        var options = Patterns.Configure(setup);
        var qsc = uriString.ToQueryStringCollection();
        if (start.HasValue) { qsc.Add(options.StartFieldName, Decorator.Enclose(start.Value).ToUtcKind().ToString("s") + "Z"); }
        if (expiry.HasValue) { qsc.Add(options.ExpiryFieldName, Decorator.Enclose(expiry.Value).ToUtcKind().ToString("s") + "Z"); }
        uriString = FormattableString.Invariant($"{uriString.SkipQueryString()}{qsc.ToQueryString(options.UrlEncode)}");
        qsc.Add(options.SignatureFieldName, KeyedHashFactory.CreateHmacCrypto(secret, options.Algorithm).ComputeHash(options.CanonicalRepresentationBuilder(uriString)).ToUrlEncodedBase64String());

        return new Uri(FormattableString.Invariant($"{uriString.SkipQueryString()}{qsc.ToQueryString(options.UrlEncode)}"));
    }

    /// <summary>
    /// Reads and validates the specified <paramref name="signedUriString"/>.
    /// </summary>
    /// <param name="signedUriString">The signed URI that needs to be validated.</param>
    /// <param name="secret">The secret key for the encryption.</param>
    /// <param name="setup">The <see cref="SignedUriOptions"/> which may be configured.</param>
    /// <exception cref="SecurityException">
    /// <paramref name="signedUriString"/> did not have a signature specified - or -
    /// <paramref name="signedUriString"/> has an invalid signature - or -
    /// <paramref name="signedUriString"/> is not yet valid, is no longer valid or has a malformed start or expiry.
    /// </exception>
    /// <remarks>The query string is validated as received; any difference from what was signed, other than the position or casing of the signature field, invalidates the signature.</remarks>
    /// <seealso cref="ToSignedUri"/>
    public static void ValidateSignedUri(this string signedUriString, byte[] secret, Action<SignedUriOptions> setup = null)
    {
        Validator.ThrowIfNullOrWhitespace(signedUriString);
        Validator.ThrowIfNull(secret);

        var message = "The specified signature is invalid.";
        var utcNow = DateTime.UtcNow;
        var options = Patterns.Configure(setup);
        var qsc = signedUriString.ToQueryStringCollection();
        var signature = qsc[options.SignatureFieldName];
        var signedStart = qsc[options.StartFieldName];
        var signedExpiry = qsc[options.ExpiryFieldName];
        if (string.IsNullOrWhiteSpace(signature)) { throw new SecurityException(message); }

        var computedSignature = KeyedHashFactory.CreateHmacCrypto(secret, options.Algorithm).ComputeHash(options.CanonicalRepresentationBuilder(signedUriString.SkipQueryStringField(options.SignatureFieldName))).ToUrlEncodedBase64String();
        if (!FixedTimeComparer.AreEqual(signature, computedSignature)) { throw new SecurityException(message); } // compares the text, as decoding would accept more than one representation of the same signature

        if (!string.IsNullOrWhiteSpace(signedStart) && (!TryParseDateTime(signedStart, out var start) || start > utcNow)) { throw new SecurityException(message); }
        if (!string.IsNullOrWhiteSpace(signedExpiry) && (!TryParseDateTime(signedExpiry, out var expiry) || expiry <= utcNow)) { throw new SecurityException(message); }
    }

    private static QueryStringCollection ToQueryStringCollection(this string uriString)
    {
        Validator.ThrowIfNull(uriString);
        return new QueryStringCollection(uriString.TakeQueryString());
    }

    private static string TakeQueryString(this string uriString)
    {
        Validator.ThrowIfNull(uriString);
        var indexOfQueryString = uriString.IndexOf('?');
        return indexOfQueryString > 0 ? uriString.Substring(indexOfQueryString) : "";
    }

    private static string SkipQueryString(this string uriString)
    {
        Validator.ThrowIfNull(uriString);
        var indexOfQueryString = uriString.IndexOf('?');
        return indexOfQueryString < 0 ? uriString : uriString.Substring(0, indexOfQueryString);
    }

    private static string SkipQueryStringField(this string uriString, string fieldName) // leaves the remaining text as received, so that every part of it is subject to validation
    {
        var prefix = fieldName + "=";
        var fields = uriString.Substring(uriString.IndexOf('?') + 1).Split('&').Where(field => !field.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)).ToList();
        return fields.Count == 0 ? uriString.SkipQueryString() : FormattableString.Invariant($"{uriString.SkipQueryString()}?{string.Join("&", fields)}");
    }

    private static bool TryParseDateTime(string value, out DateTime result)
    {
        if (value.IndexOf('%') >= 0) { value = Decorator.Enclose(value).UrlDecode(); } // the value is encoded when SignedUriOptions.UrlEncode is true
        return DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out result); // the result is compared with DateTime.UtcNow
    }
}
