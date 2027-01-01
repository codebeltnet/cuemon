using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Cuemon.Collections.Generic;
using Cuemon.Security.Cryptography;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace Cuemon.AspNetCore.Authentication.Hmac;
/// <summary>
/// Provides a HTTP HMAC Authentication middleware implementation for ASP.NET Core.
/// </summary>
public class HmacAuthenticationMiddleware : ConfigurableMiddleware<HmacAuthenticationOptions>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="HmacAuthenticationMiddleware"/> class.
    /// </summary>
    /// <param name="next">The delegate of the request pipeline to invoke.</param>
    /// <param name="setup">The <see cref="HmacAuthenticationOptions" /> which need to be configured.</param>
    public HmacAuthenticationMiddleware(RequestDelegate next, IOptions<HmacAuthenticationOptions> setup) : base(next, setup)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="HmacAuthenticationMiddleware"/> class.
    /// </summary>
    /// <param name="next">The delegate of the request pipeline to invoke.</param>
    /// <param name="setup">The middleware <see cref="HmacAuthenticationOptions"/> which need to be configured.</param>
    public HmacAuthenticationMiddleware(RequestDelegate next, Action<HmacAuthenticationOptions> setup) : base(next, setup)
    {
    }

    /// <summary>
    /// Executes the <see cref="HmacAuthenticationMiddleware" />.
    /// </summary>
    /// <param name="context">The context of the current request.</param>
    /// <returns>A task that represents the execution of this middleware.</returns>
    public override async Task InvokeAsync(HttpContext context)
    {
        if (Options.Authenticator == null) { throw new InvalidOperationException(string.Create(CultureInfo.InvariantCulture, $"The {nameof(Options.Authenticator)} cannot be null.")); }

        var options = Options;

        await BufferBodyAsync(context, options).ConfigureAwait(false);

        if (!TryAuthenticate(context, options, out var principal))
        {
            await Decorator.Enclose(context).InvokeUnauthorizedExceptionAsync(options, principal.Failure, dc => Decorator.Enclose(dc.Response.Headers).TryAdd(HeaderNames.WWWAuthenticate, options.AuthenticationScheme)).ConfigureAwait(false);
        }

        context.User = principal.Result;

        await Next.Invoke(context).ConfigureAwait(false);
    }

    internal static bool TryAuthenticate(HttpContext context, HmacAuthenticationOptions options, out ConditionalValue<ClaimsPrincipal> principal)
    {
        return Authenticator.TryAuthenticate(context, options.RequireSecureConnection, (_, authorizationHeader) => AuthorizationHeaderParser(options, authorizationHeader), (HttpContext c, HmacAuthorizationHeader h, out ConditionalValue<ClaimsPrincipal> r) => TryAuthenticate(c, options, h, out r), out principal);
    }

    private static bool TryAuthenticate(HttpContext context, HmacAuthenticationOptions options, HmacAuthorizationHeader header, out ConditionalValue<ClaimsPrincipal> result)
    {
        if (options?.Authenticator == null)
        {
            result = new UnsuccessfulValue<ClaimsPrincipal>(new SecurityException($"{nameof(options.Authenticator)} was unexpectedly set to null."));
            return false;
        }

        if (header == null)
        {
            result = new UnsuccessfulValue<ClaimsPrincipal>(new SecurityException($"{nameof(HmacAuthorizationHeader)} was unexpectedly passed as null."));
            return false;
        }

        var requestBodyMd5 = context.Request.Headers[HeaderNames.ContentMD5].ToString();
        if (!string.IsNullOrWhiteSpace(requestBodyMd5) && !HasBody(context, requestBodyMd5.Trim()))
        {
            result = new UnsuccessfulValue<ClaimsPrincipal>(new SecurityException($"{HeaderNames.ContentMD5} header mismatch."));
            return false;
        }

        var clientId = header.ClientId;
        var presult = options.Authenticator(clientId, out var clientSecret);
        if (presult != null && clientSecret != null)
        {
            var signature = header.Signature;

            HmacAuthorizationHeaderBuilder hb;
            try
            {
                hb = new HmacAuthorizationHeaderBuilder(options.AuthenticationScheme)
                    .AddCredentialScope(header.CredentialScope)
                    .AddClientId(clientId)
                    .AddClientSecret(clientSecret)
                    .AddSignedHeaders(header.SignedHeaders)
                    .AddFromRequest(context.Request);
            }
            finally
            {
                RewindBody(context);
            }

            var computedSignature = hb.ComputeSignature();
            if (computedSignature != null && CryptographicOperations.FixedTimeEquals(MemoryMarshal.AsBytes(signature.AsSpan()), MemoryMarshal.AsBytes(computedSignature.AsSpan())))
            {
                result = new SuccessfulValue<ClaimsPrincipal>(presult);
                return true;
            }
        }

        result = new UnsuccessfulValue<ClaimsPrincipal>(new SecurityException($"Unable to authenticate {header.ClientId}."));
        return false;
    }

    private static HmacAuthorizationHeader AuthorizationHeaderParser(HmacAuthenticationOptions options, string authorizationHeader)
    {
        return HasAuthenticationScheme(authorizationHeader, options?.AuthenticationScheme)
            ? HmacAuthorizationHeader.Create(options.AuthenticationScheme, authorizationHeader)
            : null;
    }

    internal static async Task BufferBodyAsync(HttpContext context, HmacAuthenticationOptions options) // the body is part of the signature, but belongs to the application
    {
        if (options?.Authenticator == null || (options.RequireSecureConnection && !context.Request.IsHttps)) { return; }
        if (!HasAuthenticationScheme(context.Request.Headers.Authorization.ToString(), options.AuthenticationScheme)) { return; }
        context.Request.EnableBuffering();
        await context.Request.Body.DrainAsync(context.RequestAborted).ConfigureAwait(false);
        RewindBody(context);
    }

    private static bool HasAuthenticationScheme(string authorizationHeader, string authenticationScheme)
    {
        return !string.IsNullOrWhiteSpace(authenticationScheme) &&
               !string.IsNullOrWhiteSpace(authorizationHeader) &&
               authorizationHeader.Length > authenticationScheme.Length &&
               authorizationHeader.StartsWith(authenticationScheme, StringComparison.OrdinalIgnoreCase) &&
               authorizationHeader[authenticationScheme.Length] == ' ';
    }

    private static bool HasBody(HttpContext context, string md5)
    {
        try
        {
            var hash = UnkeyedHashFactory.CreateCrypto(UnkeyedCryptoAlgorithm.Md5).ComputeHash(context.Request.Body);
            return hash.ToHexadecimalString().Equals(md5, StringComparison.OrdinalIgnoreCase) || hash.ToBase64String().Equals(md5, StringComparison.Ordinal); // https://www.rfc-editor.org/rfc/rfc1864 specifies base64
        }
        finally
        {
            RewindBody(context);
        }
    }

    private static void RewindBody(HttpContext context)
    {
        if (context.Request.Body.CanSeek) { context.Request.Body.Position = 0; }
    }
}
