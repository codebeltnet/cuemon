using System;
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
        var principal = await TryAuthenticateAsync(context, options).ConfigureAwait(false);
        if (!principal.Succeeded)
        {
            await Decorator.Enclose(context).InvokeUnauthorizedExceptionAsync(options, principal.Failure, dc => Decorator.Enclose(dc.Response.Headers).TryAdd(HeaderNames.WWWAuthenticate, options.AuthenticationScheme)).ConfigureAwait(false);
        }

        context.User = principal.Result;

        await Next.Invoke(context).ConfigureAwait(false);
    }

    internal static async Task<ConditionalValue<ClaimsPrincipal>> TryAuthenticateAsync(HttpContext context, HmacAuthenticationOptions options)
    {
        try
        {
            Validator.ThrowIfNull(context);

            if (options == null)
            {
                return new UnsuccessfulValue<ClaimsPrincipal>(new SecurityException($"{nameof(HmacAuthenticationOptions)} was unexpectedly set to null."));
            }

            if (options.RequireSecureConnection && !context.Request.IsHttps)
            {
                return new UnsuccessfulValue<ClaimsPrincipal>(new SecurityException("An SSL connection is required for the request."));
            }

            string authorizationHeader = context.Request.Headers[HeaderNames.Authorization];
            if (string.IsNullOrEmpty(authorizationHeader))
            {
                return new UnsuccessfulValue<ClaimsPrincipal>(new SecurityException($"{HeaderNames.Authorization} header missing."));
            }

            var header = AuthorizationHeaderParser(options, authorizationHeader);
            if (header == null)
            {
                return new UnsuccessfulValue<ClaimsPrincipal>(new SecurityException("Invalid credentials."));
            }

            return await AuthenticateAsync(context, options, header).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            return new UnsuccessfulValue<ClaimsPrincipal>(ex);
        }
    }

    private static async Task<ConditionalValue<ClaimsPrincipal>> AuthenticateAsync(HttpContext context, HmacAuthenticationOptions options, HmacAuthorizationHeader header)
    {
        if (options.Authenticator == null)
        {
            return new UnsuccessfulValue<ClaimsPrincipal>(new SecurityException($"{nameof(options.Authenticator)} was unexpectedly set to null."));
        }

        var bodyBuffered = false;
        var requestBodyMd5 = context.Request.Headers[HeaderNames.ContentMD5].ToString();
        if (!string.IsNullOrWhiteSpace(requestBodyMd5))
        {
            await BufferBodyAsync(context).ConfigureAwait(false);
            bodyBuffered = true;
            if (!HasBody(context, requestBodyMd5.Trim()))
            {
                return new UnsuccessfulValue<ClaimsPrincipal>(new SecurityException($"{HeaderNames.ContentMD5} header mismatch."));
            }
        }

        var clientId = header.ClientId;
        var presult = options.Authenticator(clientId, out var clientSecret);
        if (presult != null && clientSecret != null)
        {
            if (!bodyBuffered)
            {
                await BufferBodyAsync(context).ConfigureAwait(false);
            }

            var signature = header.Signature;
            var hb = new HmacAuthorizationHeaderBuilder(options.AuthenticationScheme)
                .AddCredentialScope(header.CredentialScope)
                .AddClientId(clientId)
                .AddClientSecret(clientSecret)
                .AddSignedHeaders(header.SignedHeaders)
                .AddFromRequest(context.Request);

            var computedSignature = hb.ComputeSignature();
            if (computedSignature != null && CryptographicOperations.FixedTimeEquals(MemoryMarshal.AsBytes(signature.AsSpan()), MemoryMarshal.AsBytes(computedSignature.AsSpan())))
            {
                return new SuccessfulValue<ClaimsPrincipal>(presult);
            }
        }

        return new UnsuccessfulValue<ClaimsPrincipal>(new SecurityException($"Unable to authenticate {header.ClientId}."));
    }

    private static HmacAuthorizationHeader AuthorizationHeaderParser(HmacAuthenticationOptions options, string authorizationHeader)
    {
        return HasAuthenticationScheme(authorizationHeader, options?.AuthenticationScheme)
            ? HmacAuthorizationHeader.Create(options.AuthenticationScheme, authorizationHeader)
            : null;
    }

    private static async Task BufferBodyAsync(HttpContext context) // the body is part of the signature, but belongs to the application
    {
        var body = context.Request.Body;
        var initialPosition = body != null && body.CanSeek ? body.Position : 0L;
        context.Request.EnableBuffering();
        try
        {
            await context.Request.Body.DrainAsync(context.RequestAborted).ConfigureAwait(false);
        }
        finally
        {
            TryRestoreBodyPosition(context, initialPosition);
        }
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
        var hash = UnkeyedHashFactory.CreateCrypto(UnkeyedCryptoAlgorithm.Md5).ComputeHash(context.Request.Body);
        return hash.ToHexadecimalString().Equals(md5, StringComparison.OrdinalIgnoreCase) || hash.ToBase64String().Equals(md5, StringComparison.Ordinal); // https://www.rfc-editor.org/rfc/rfc1864 specifies base64
    }

    private static void TryRestoreBodyPosition(HttpContext context, long position)
    {
        try
        {
            if (context.Request.Body != null && context.Request.Body.CanSeek) { context.Request.Body.Position = position; }
        }
        catch (Exception)
        {
            // do not mask the original failure when restoring the body position fails
        }
    }
}
