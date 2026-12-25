using System;
using System.Globalization;

namespace Cuemon.AspNetCore.Http.Headers;
/// <summary>
/// Represents a HTTP Expires header that contains the date/time after which the response is considered stale.
/// </summary>
public class ExpiresHeaderValue
{
    private readonly TimeSpan _expires;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExpiresHeaderValue"/> class.
    /// </summary>
    /// <param name="expires">The <see cref="TimeSpan"/> value for when the client-cache expires.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="expires"/>, relative to the current date/time, is outside the range of <see cref="DateTime"/>.
    /// </exception>
    public ExpiresHeaderValue(TimeSpan expires)
    {
        _ = DateTime.UtcNow.Add(expires); // an unusable period must fail when configured; not when a response is served
        _expires = expires;
    }

    /// <summary>
    /// Returns a <see cref="string" /> that represents this instance.
    /// </summary>
    /// <returns>A <see cref="string" /> that represents this instance.</returns>
    /// <remarks>The date/time is relative to the time of the invocation, as an instance is typically shared by all responses.</remarks>
    public override string ToString()
    {
        var utcNow = DateTime.UtcNow;
        var expires = _expires < DateTime.MaxValue - utcNow ? utcNow.Add(_expires) : DateTime.MaxValue; // a period that was valid when configured must remain valid as time passes
        return expires.ToString("R", DateTimeFormatInfo.InvariantInfo);
    }
}
