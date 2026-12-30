using Microsoft.AspNetCore.Authentication;
using System;
using System.Text.Encodings.Web;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Cuemon.AspNetCore.Http;
using Cuemon.Collections.Generic;
using Microsoft.AspNetCore.Http;

namespace Cuemon.AspNetCore.Authentication.Digest;
/// <summary>
/// Provides a HTTP Digest Access Authentication implementation of <see cref="AuthenticationHandler{TOptions}"/> for ASP.NET Core.
/// </summary>
/// <seealso cref="AuthenticationHandler{TOptions}" />
public class DigestAuthenticationHandler : AuthenticationHandler<DigestAuthenticationOptions>
{
    private readonly INonceTracker _nonceTracker;

    /// <summary>
    /// Initializes a new instance of the <see cref="DigestAuthenticationHandler"/> class.
    /// </summary>
    /// <param name="options">The monitor for the options instance.</param>
    /// <param name="logger">The <see cref="ILoggerFactory" />.</param>
    /// <param name="encoder">The <see cref="UrlEncoder" />.</param>
    /// <param name="nonceTracker">The dependency injected implementation of an <see cref="INonceTracker"/>. When <c>null</c>, an in-memory implementation that is shared within the process is used.</param>
    public DigestAuthenticationHandler(IOptionsMonitor<DigestAuthenticationOptions> options, ILoggerFactory logger, UrlEncoder encoder, INonceTracker nonceTracker = null) : base(options, logger, encoder)
    {
        _nonceTracker = nonceTracker;
    }

    /// <summary>
    /// Handle authenticate as an asynchronous operation.
    /// </summary>
    /// <returns>A <see cref="Task{TResult}"/> representing the asynchronous operation.</returns>
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        Context.Items[nameof(DigestAuthenticationOptions)] = Options;
        Context.Items[nameof(INonceTracker)] = _nonceTracker;

        if (!Authenticator.TryAuthenticate(Context, Options.RequireSecureConnection, DigestAuthenticationMiddleware.AuthorizationHeaderParser, DigestAuthenticationMiddleware.TryAuthenticate, out var principal))
        {
            var failure = principal.Failure is BadRequestException ? principal.Failure : new UnauthorizedException(Options.UnauthorizedMessage, principal.Failure);
            return Task.FromResult(AuthenticateResult.Fail(failure));
        }

        var ticket = new AuthenticationTicket(principal.Result, DigestAuthorizationHeader.Scheme);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }

    /// <summary>
    /// Handle challenge as an asynchronous operation.
    /// </summary>
    /// <param name="properties">The properties.</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    /// <remarks><c>qop</c> is included and supported to be compliant with RFC 2617 (hence, this implementation cannot revert to reduced legacy RFC 2069 mode).</remarks>
    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        var result = await HandleAuthenticateOnceSafeAsync().ConfigureAwait(false); // authenticate first; it determines whether the nonce is stale
        AuthenticationHandlerFeature.Set(result, Context); // so annoying that Microsoft does not propagate AuthenticateResult properly - other have noticed as well: https://github.com/dotnet/aspnetcore/issues/44100
        Decorator.Enclose(Response.Headers).TryAdd(HeaderNames.WWWAuthenticate, DigestAuthenticationMiddleware.CreateChallenge(Context, Options));
        await base.HandleChallengeAsync(properties).ConfigureAwait(false);
        if (result.Failure is BadRequestException) { Response.StatusCode = StatusCodes.Status400BadRequest; } // WWW-Authenticate is kept; an IAuthorizationMiddlewareResultHandler can decide to respond with 401, which requires it
    }
}
