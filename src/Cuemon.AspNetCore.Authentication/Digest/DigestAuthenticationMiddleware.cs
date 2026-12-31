using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Cuemon.AspNetCore.Http;
using Cuemon.Collections.Generic;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace Cuemon.AspNetCore.Authentication.Digest;
/// <summary>
/// Provides a HTTP Digest Access Authentication middleware implementation for ASP.NET Core.
/// </summary>
public class DigestAuthenticationMiddleware : ConfigurableMiddleware<INonceTracker, DigestAuthenticationOptions>
{
    private static readonly Lazy<INonceTracker> DefaultNonceTracker = new(() => new MemoryNonceTracker());

    /// <summary>
    /// Initializes a new instance of the <see cref="DigestAuthenticationMiddleware"/> class.
    /// </summary>
    /// <param name="next">The delegate of the request pipeline to invoke.</param>
    /// <param name="setup">The <see cref="DigestAuthenticationOptions" /> which need to be configured.</param>
    public DigestAuthenticationMiddleware(RequestDelegate next, IOptions<DigestAuthenticationOptions> setup) : base(next, setup)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DigestAuthenticationMiddleware"/> class.
    /// </summary>
    /// <param name="next">The delegate of the request pipeline to invoke.</param>
    /// <param name="setup">The middleware <see cref="DigestAuthenticationOptions"/> which need to be configured.</param>
    public DigestAuthenticationMiddleware(RequestDelegate next, Action<DigestAuthenticationOptions> setup) : base(next, setup)
    {
    }

    /// <summary>
    /// Executes the <see cref="DigestAuthenticationMiddleware"/>.
    /// </summary>
    /// <param name="context">The context of the current request.</param>
    /// <param name="di">The dependency injected implementation of an <see cref="INonceTracker"/>, which must be registered when the middleware is part of a request pipeline. When invoked with <c>null</c>, an in-memory implementation that is shared within the process is used.</param>
    /// <returns>A task that represents the execution of this middleware.</returns>
    /// <remarks><c>qop</c> is included and supported to be compliant with RFC 2617 (hence, this implementation cannot revert to reduced legacy RFC 2069 mode).</remarks>
    public override async Task InvokeAsync(HttpContext context, INonceTracker di)
    {
        if (Options.Authenticator == null) { throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture, $"The {nameof(Options.Authenticator)} delegate cannot be null.")); }

        context.Items[nameof(DigestAuthenticationOptions)] = Options;
        context.Items[nameof(INonceTracker)] = di;

        if (!Authenticator.TryAuthenticate(context, Options.RequireSecureConnection, AuthorizationHeaderParser, TryAuthenticate, out var principal))
        {
            if (principal.Failure is BadRequestException) { throw principal.Failure; }
            await Decorator.Enclose(context).InvokeUnauthorizedExceptionAsync(Options, principal.Failure, dc => Decorator.Enclose(dc.Response.Headers).TryAdd(HeaderNames.WWWAuthenticate, CreateChallenge(dc, Options))).ConfigureAwait(false);
        }

        context.User = principal.Result;
        await Next.Invoke(context).ConfigureAwait(false);
    }

    internal static string CreateChallenge(HttpContext context, DigestAuthenticationOptions options)
    {
        string etag = context.Response.Headers[HeaderNames.ETag];
        if (string.IsNullOrEmpty(etag)) { etag = "no-entity-tag"; }
        var staleNonce = context.Items[DigestFields.Stale] as string ?? "false";
        return string.Create(CultureInfo.InvariantCulture, $"{DigestAuthorizationHeader.Scheme} realm=\"{options.Realm}\", qop=\"auth, auth-int\", nonce=\"{DigestNonce.Create(options, etag)}\", opaque=\"{options.OpaqueGenerator()}\", stale={staleNonce}, algorithm={ParseAlgorithm(options.DigestAlgorithm)}");
    }

    internal static bool TryAuthenticate(HttpContext context, DigestAuthorizationHeader header, out ConditionalValue<ClaimsPrincipal> result)
    {
        var options = context.Items[nameof(DigestAuthenticationOptions)] as DigestAuthenticationOptions;
        if (options?.Authenticator == null)
        {
            result = new UnsuccessfulValue<ClaimsPrincipal>(new SecurityException($"{nameof(options.Authenticator)} was unexpectedly set to null."));
            return false;
        }

        if (header == null)
        {
            result = new UnsuccessfulValue<ClaimsPrincipal>(new SecurityException($"{nameof(DigestAuthorizationHeader)} was unexpectedly passed as null."));
            return false;
        }

        context.Items.Remove(DigestFields.Stale);
        if (!string.IsNullOrEmpty(header.Uri) && !IsTargetOfRequest(context, header.Uri))
        {
            result = new UnsuccessfulValue<ClaimsPrincipal>(new BadRequestException("The uri of the credentials is not the one that was requested.")); // https://www.rfc-editor.org/rfc/rfc7616#section-3.4.6
            return false;
        }

        if (!DigestNonce.TryValidate(options, header.Nonce, out var nonce))
        {
            result = CreateStaleResult(context, $"The nonce is too old or was not issued by this server; {nameof(options.NonceSecret)} must be identical for all instances that serve the same clients.");
            return false;
        }

        if (options.NonceExpiredParser(nonce, TimeSpan.FromSeconds(30)))
        {
            result = CreateStaleResult(context, "Stale nonce detected.");
            return false;
        }

        if (!TryParseNonceCount(header.NC, out var nonceCount) || !IsInAccordanceWithChallenge(header, options))
        {
            result = new UnsuccessfulValue<ClaimsPrincipal>(new SecurityException("The credentials do not match the challenge."));
            return false;
        }

        if (HasIntegrityProtection(header) && IsNonceCountUsed(context, header.Nonce, nonceCount)) // must precede the body; a client decides how long it takes to send it and meanwhile, the nonce count can be forgotten
        {
            result = CreateStaleResult(context, "Nonce replay detected.");
            return false;
        }

        var presult = options.Authenticator(header.UserName, out var password);
        if (presult != null)
        {
            context.Request.EnableBuffering(); // an application can rely on a body that can be rewound
            var db = new DigestAuthorizationHeaderBuilder().AddFromDigestAuthorizationHeader(header);
            var ha1 = options.UseServerSideHa1Storage ? password : db.ComputeHash1(password);
            var ha2 = db.ComputeHash2Core(context.Request.Method, HasIntegrityProtection(header) ? ReadBody(context) : null);
            var serverResponse = db.ComputeResponse(ha1, ha2);
            var clientResponse = header.Response?.ToLowerInvariant(); // hexadecimal digits are not case-sensitive, and serverResponse is always in lowercase
            if (serverResponse != null && clientResponse != null && CryptographicOperations.FixedTimeEquals(MemoryMarshal.AsBytes(serverResponse.AsSpan()), MemoryMarshal.AsBytes(clientResponse.AsSpan())))
            {
                if (!DigestNonce.TryValidate(options, header.Nonce, out _)) // a client decides how long it takes to read a body; meanwhile, the nonce count can be forgotten
                {
                    result = CreateStaleResult(context, "Stale nonce detected.");
                    return false;
                }

                if (!TryUseNonceCount(context, header.Nonce, nonceCount)) // only valid credentials can use a nonce count
                {
                    result = CreateStaleResult(context, "Nonce replay detected.");
                    return false;
                }

                result = new SuccessfulValue<ClaimsPrincipal>(presult);
                return true;
            }
        }

        result = new UnsuccessfulValue<ClaimsPrincipal>(new SecurityException($"Unable to authenticate {header.UserName}."));
        return false;
    }

    private static UnsuccessfulValue<ClaimsPrincipal> CreateStaleResult(HttpContext context, string message)
    {
        context.Items[DigestFields.Stale] = "true";
        return new UnsuccessfulValue<ClaimsPrincipal>(new SecurityException(message));
    }

    private static bool IsNonceCountUsed(HttpContext context, string nonce, int nonceCount)
    {
        return GetNonceTracker(context).TryGetEntry(CreateNonceCountKey(nonce, nonceCount), out _);
    }

    private static bool TryUseNonceCount(HttpContext context, string nonce, int nonceCount)
    {
        return !IsNonceCountUsed(context, nonce, nonceCount) && GetNonceTracker(context).TryAddEntry(CreateNonceCountKey(nonce, nonceCount), nonceCount); // the latter decides between concurrent requests; the former covers an implementation that overwrites an entry
    }

    private static INonceTracker GetNonceTracker(HttpContext context)
    {
        return context.Items[nameof(INonceTracker)] as INonceTracker ?? DefaultNonceTracker.Value;
    }

    private static string CreateNonceCountKey(string nonce, int nonceCount)
    {
        return Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture, $"{nonce}:{nonceCount:x8}")))); // must not include a value that can be altered without affecting the response, e.g., the username when HA1 is stored server-side
    }

    private static bool TryParseNonceCount(string value, out int nonceCount)
    {
        return int.TryParse(value, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out nonceCount) && nonceCount >= 0;
    }

    private static bool HasIntegrityProtection(DigestAuthorizationHeader header)
    {
        return header.Qop.Equals("auth-int", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsInAccordanceWithChallenge(DigestAuthorizationHeader header, DigestAuthenticationOptions options)
    {
        return !string.IsNullOrEmpty(header.Uri) &&
               string.Equals(header.Realm, options.Realm, StringComparison.Ordinal) &&
               string.Equals(header.Algorithm ?? ParseAlgorithm(DigestCryptoAlgorithm.Md5), ParseAlgorithm(options.DigestAlgorithm), StringComparison.OrdinalIgnoreCase) && // MD5 is assumed when not present
               header.Qop != null && (header.Qop.Equals("auth", StringComparison.OrdinalIgnoreCase) || HasIntegrityProtection(header));
    }

    private static bool IsTargetOfRequest(HttpContext context, string uri)
    {
        var request = context.Request;
        var target = ToOriginForm(uri, out var origin);
        if (origin != null && !IsOriginOfRequest(request, origin)) { return false; }
        var receivedTarget = ToOriginForm(context.Features.Get<IHttpRequestFeature>()?.RawTarget ?? string.Empty, out _); // not every server provides it
        if (receivedTarget.Length > 0 && target.Equals(receivedTarget, StringComparison.Ordinal) && !IsPrefixRemoved(request, receivedTarget)) { return true; }
        if (!target.StartsWith('/')) { return false; }

        var requestedPath = request.PathBase.Add(request.Path); // a prefix that was removed by a proxy is part of PathBase
        var queryIndex = target.IndexOf('?');
        var path = queryIndex < 0 ? target : target.Substring(0, queryIndex);
        var query = queryIndex < 0 ? string.Empty : target.Substring(queryIndex);
        return PathString.FromUriComponent(path).Equals(requestedPath.HasValue ? requestedPath : new PathString("/"), StringComparison.Ordinal) && // decoded, as a proxy can change the encoding of a path
               query.Equals(request.QueryString.Value ?? string.Empty, StringComparison.Ordinal);
    }

    private static bool IsOriginOfRequest(HttpRequest request, string origin)
    {
        if (!request.Host.HasValue) { return false; }
        var requestedOrigin = string.Concat(request.Scheme, "://", request.Host.ToUriComponent()); // a scheme or host that was changed by a proxy is restored by the middleware for forwarded headers
        return RemoveDefaultPort(origin).Equals(RemoveDefaultPort(requestedOrigin), StringComparison.OrdinalIgnoreCase);
    }

    private static string RemoveDefaultPort(string origin) // https://www.rfc-editor.org/rfc/rfc9110#section-4.2.3
    {
        var defaultPort = origin.StartsWith("https:", StringComparison.OrdinalIgnoreCase) ? ":443" : ":80";
        if (origin.EndsWith(defaultPort, StringComparison.Ordinal)) { return origin.Substring(0, origin.Length - defaultPort.Length); }
        return origin.EndsWith(':') ? origin.Substring(0, origin.Length - 1) : origin; // an empty port is the default port
    }

    private static bool IsPrefixRemoved(HttpRequest request, string receivedTarget)
    {
        if (!request.PathBase.HasValue || !receivedTarget.StartsWith('/')) { return false; }
        var queryIndex = receivedTarget.IndexOf('?');
        var receivedPath = RemoveDotSegments(PathString.FromUriComponent(queryIndex < 0 ? receivedTarget : receivedTarget.Substring(0, queryIndex))); // a server resolves these in Path, but not in the received target
        return receivedPath.Equals(request.Path) || !receivedPath.StartsWithSegments(request.PathBase); // the former covers a path that resembles the prefix, e.g., /base/base/fake received as /base/fake
    }

    private static PathString RemoveDotSegments(PathString path) // https://www.rfc-editor.org/rfc/rfc3986#section-5.2.4
    {
        if (!path.Value.Contains("/.", StringComparison.Ordinal)) { return path; }
        var segments = path.Value.Substring(1).Split('/');
        var result = new List<string>();
        for (var i = 0; i < segments.Length; i++)
        {
            var isParent = segments[i] == "..";
            if (isParent && result.Count > 0) { result.RemoveAt(result.Count - 1); }
            if (!isParent && segments[i] != ".")
            {
                result.Add(segments[i]);
            }
            else if (i == segments.Length - 1)
            {
                result.Add(string.Empty); // e.g., /base/fake/.. is /base/
            }
        }
        return new PathString(string.Concat("/", string.Join("/", result)));
    }

    private static string ToOriginForm(string target, out string origin)
    {
        origin = null;
        if (!target.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !target.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) { return target; }
        var authorityIndex = target.IndexOf("://", StringComparison.Ordinal) + 3;
        var length = target.AsSpan(authorityIndex).IndexOfAny('/', '?');
        origin = length < 0 ? target : target.Substring(0, authorityIndex + length);
        var pathAndQuery = target.Substring(origin.Length);
        return pathAndQuery.StartsWith('/') ? pathAndQuery : string.Concat("/", pathAndQuery);
    }

    private static byte[] ReadBody(HttpContext context)
    {
        using (var body = new MemoryStream())
        {
            context.Request.Body.Position = 0;
            context.Request.Body.CopyToAsync(body, context.RequestAborted).GetAwaiter().GetResult();
            context.Request.Body.Position = 0; // the body belongs to the application
            return body.ToArray();
        }
    }

    internal static DigestAuthorizationHeader AuthorizationHeaderParser(HttpContext context, string authorizationHeader)
    {
        return DigestAuthorizationHeader.Create(authorizationHeader);
    }

    internal static string ParseAlgorithm(DigestCryptoAlgorithm algorithm)
    {
        switch (algorithm)
        {
            case DigestCryptoAlgorithm.Md5:
                return "MD5";
            case DigestCryptoAlgorithm.Md5Session:
                return "MD5-sess";
            case DigestCryptoAlgorithm.Sha256:
                return "SHA-256";
            case DigestCryptoAlgorithm.Sha256Session:
                return "SHA-256-sess";
            case DigestCryptoAlgorithm.Sha512Slash256:
                return "SHA-512-256";
            case DigestCryptoAlgorithm.Sha512Slash256Session:
                return "SHA-512-256-sess";
            default:
                return "MD5";
        }
    }
}
