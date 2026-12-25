using System;
using Cuemon.Configuration;
using Cuemon.Messaging;
using Cuemon.Net.Http;

namespace Cuemon.AspNetCore.Http.Headers;
/// <summary>
/// Configuration options for <see cref="CorrelationIdentifierMiddleware"/>.
/// </summary>
public class CorrelationIdentifierOptions : IValidatableParameterObject
{
    private readonly ICorrelationToken _defaultToken = new CorrelationToken();

    /// <summary>
    /// Initializes a new instance of the <see cref="CorrelationIdentifierOptions"/> class.
    /// </summary>
    /// <remarks>
    /// The following table shows the initial property values for an instance of <see cref="CorrelationIdentifierOptions"/>.
    /// <list type="table">
    ///     <listheader>
    ///         <term>Property</term>
    ///         <description>Initial Value</description>
    ///     </listheader>
    ///     <item>
    ///         <term><see cref="HeaderName"/></term>
    ///         <description><see cref="HttpHeaderNames.XCorrelationId"/></description>
    ///     </item>
    ///     <item>
    ///         <term><see cref="Token"/></term>
    ///         <description><c>new CorrelationToken();</c></description>
    ///     </item>
    /// </list>
    /// </remarks>
    public CorrelationIdentifierOptions()
    {
        HeaderName = HttpHeaderNames.XCorrelationId;
        Token = _defaultToken;
    }

    /// <summary>
    /// Gets or sets the name of the correlation identifier HTTP header.
    /// </summary>
    /// <value>The name of the correlation identifier HTTP header.</value>
    public string HeaderName { get; set; }

    /// <summary>
    /// Gets or sets the <see cref="ICorrelationToken"/> that provides a Correlation ID implementation.
    /// </summary>
    /// <value>The <see cref="ICorrelationToken"/> that provides a Correlation ID implementation.</value>
    /// <remarks>
    /// The initial value denotes that <see cref="CorrelationIdentifierMiddleware"/> generates a new identifier for every request without a correlation identifier; the identifier of the initial value itself is never used.
    /// A specified value is used as is, hence a <see cref="CorrelationToken"/> assigned here is shared by all requests without a correlation identifier.
    /// Read the identifier of the current request from <see cref="Microsoft.AspNetCore.Http.HttpContext.Items"/> using <see cref="CorrelationIdentifierMiddleware.HttpContextItemsKey"/>.
    /// </remarks>
    public ICorrelationToken Token { get; set; }

    /// <summary>
    /// Determines whether the public read-write properties of this instance are in a valid state.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// <see cref="HeaderName"/> cannot be null, empty or consist only of white-space characters - or -
    /// <see cref="Token"/> cannot be null.
    /// </exception>
    /// <remarks>This method is expected to throw exceptions when one or more conditions fails to be in a valid state.</remarks>
    public void ValidateOptions()
    {
        Validator.ThrowIfInvalidState(Condition.IsNull(HeaderName) || Condition.IsEmpty(HeaderName) || Condition.IsWhiteSpace(HeaderName));
        Validator.ThrowIfInvalidState(Token == null);
    }

    internal string GetCorrelationId()
    {
        return ReferenceEquals(Token, _defaultToken) ? new CorrelationToken().CorrelationId : Token.CorrelationId; // the default token lives as long as the options; hence it cannot identify more than one correlation
    }
}
