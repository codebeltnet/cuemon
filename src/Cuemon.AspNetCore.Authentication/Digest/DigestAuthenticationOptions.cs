using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Cuemon.Security.Cryptography;
using Cuemon.Text;

namespace Cuemon.AspNetCore.Authentication.Digest;
/// <summary>
/// Configuration options for <see cref="DigestAuthenticationMiddleware"/>. This class cannot be inherited.
/// </summary>
/// <seealso cref="AuthenticationOptions" />
public sealed class DigestAuthenticationOptions : AuthenticationOptions
{
    private static readonly byte[] DefaultNonceSecret = RandomNumberGenerator.GetBytes(32);

    private static readonly Func<DateTime, string, byte[], string> DefaultNonceGenerator = (timestamp, entityTag, privateKey) =>
    {
        Validator.ThrowIfNullOrWhitespace(entityTag);
        Validator.ThrowIfNull(privateKey);
        var nonceHash = UnkeyedHashFactory.CreateCryptoSha256().ComputeHash(timestamp.Ticks, entityTag, Convert.ToBase64String(privateKey)).ToHexadecimalString();
        var nonceProtocol = string.Format(CultureInfo.InvariantCulture, "{0}:{1}", timestamp.ToString("u", CultureInfo.InvariantCulture), nonceHash);
        return Convert.ToBase64String(Convertible.GetBytes(nonceProtocol, options =>
        {
            options.Encoding = Encoding.UTF8;
            options.Preamble = PreambleSequence.Remove;
        }));
    };

    /// <summary>
    /// Initializes a new instance of the <see cref="DigestAuthenticationOptions"/> class.
    /// </summary>
    /// <remarks>
    /// The following table shows the initial property values for an instance of <see cref="DigestAuthenticationOptions"/>.
    /// <list type="table">
    ///     <listheader>
    ///         <term>Property</term>
    ///         <description>Initial Value</description>
    ///     </listheader>
    ///     <item>
    ///         <term><see cref="Authenticator"/></term>
    ///         <description><c>null</c></description>
    ///     </item>
    ///     <item>
    ///         <term><see cref="DigestAlgorithm"/></term>
    ///         <description><see cref="DigestCryptoAlgorithm.Sha256"/></description>
    ///     </item>
    ///     <item>
    ///         <term><see cref="NonceGenerator"/></term>
    ///         <description>A default implementation of a nonce generator.</description>
    ///     </item>
    ///     <item>
    ///         <term><see cref="OpaqueGenerator"/></term>
    ///         <description>A default implementation of an opaque generator.</description>
    ///     </item>
    ///     <item>
    ///         <term><see cref="NonceExpiredParser"/></term>
    ///         <description>A default implementation of a nonce expiry parser.</description>
    ///     </item>
    ///     <item>
    ///         <term><see cref="NonceSecret"/></term>
    ///         <description>A random secret that is shared within the process. Do change when the application runs on more than one instance.</description>
    ///     </item>
    ///     <item>
    ///         <term><see cref="Realm"/></term>
    ///         <description>AuthenticationServer</description>
    ///     </item>
    ///     <item>
    ///         <term><see cref="UseServerSideHa1Storage"/></term>
    ///         <description><c>false</c></description>
    ///     </item>
    /// </list>
    /// </remarks>
    public DigestAuthenticationOptions()
    {
        DigestAlgorithm = DigestCryptoAlgorithm.Sha256;
        OpaqueGenerator = () => Generate.RandomString(32, Alphanumeric.Hexadecimal).ToLowerInvariant();
        NonceExpiredParser = (nonce, timeToLive) =>
        {
            Validator.ThrowIfNullOrEmpty(nonce);
            if (ParserFactory.FromBase64().TryParse(nonce, out var rawNonce))
            {
                var nonceProtocol = Convertible.ToString(rawNonce, options =>
                {
                    options.Encoding = Encoding.UTF8;
                    options.Preamble = PreambleSequence.Remove;
                });
                var nonceTimestamp = DateTime.ParseExact(nonceProtocol.Substring(0, nonceProtocol.LastIndexOf(':')), "u", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
                var difference = (UtcNow - nonceTimestamp);
                return (difference > timeToLive || difference < -DigestNonce.MaximumClockSkew);
            }
            return false;
        };
        NonceGenerator = DefaultNonceGenerator;
        NonceSecret = () => (byte[])DefaultNonceSecret.Clone();
        Realm = "AuthenticationServer";
    }

    /// <summary>
    /// Gets or sets the function delegate that will perform the authentication from the specified <c>username</c>.
    /// </summary>
    /// <value>The function delegate that will perform the authentication.</value>
    public DigestAuthenticator Authenticator { get; set; }

    /// <summary>
    /// Specifies the cryptographic algorithm used in HTTP Digest Access Authentication. Default is <see cref="DigestCryptoAlgorithm.Sha256"/>.
    /// </summary>
    public DigestCryptoAlgorithm DigestAlgorithm { get; set; }

    /// <summary>
    /// Gets the realm that defines the protection space.
    /// </summary>
    /// <value>The realm that defines the protection space.</value>
    public string Realm { get; set; }

    /// <summary>
    /// Gets or sets the function delegate for generating opaque string values.
    /// </summary>
    /// <value>The function delegate for generating opaque string values.</value>
    public Func<string> OpaqueGenerator { get; set; }

    /// <summary>
    /// Gets or sets the function delegate for retrieving the cryptographic secret used in nonce string values.
    /// </summary>
    /// <value>The function delegate for retrieving the cryptographic secret used in nonce string values.</value>
    /// <remarks>
    /// The secret proves that a nonce was issued by the server; hence it must be stable and kept private.
    /// When an application runs on more than one instance, either provide all of them with the same secret or make sure that a client stays with the instance that issued the nonce. Otherwise, the nonce is rejected as stale and a client that is sent to yet another instance when it tries again cannot be authenticated.
    /// </remarks>
    public Func<byte[]> NonceSecret { get; set; }

    /// <summary>
    /// Gets or sets the function delegate for generating nonce string values.
    /// </summary>
    /// <value>The function delegate for generating nonce string values.</value>
    /// <remarks>
    /// The value of the default implementation is supplemented with proof of origin and time of issue before it is sent to a client; hence only a nonce that was issued by the server is accepted.
    /// The value of a custom implementation is sent as is; it must be unique for every challenge, and <see cref="NonceExpiredParser"/> must be able to recognize it.
    /// </remarks>
    public Func<DateTime, string, byte[], string> NonceGenerator { get; set; }

    /// <summary>
    /// Gets or sets the function delegate for parsing nonce string values for expiration.
    /// </summary>
    /// <value>The function delegate for parsing nonce string values for expiration.</value>
    /// <remarks>
    /// Receives the value provided by <see cref="NonceGenerator"/> and the time that a nonce is expected to be valid.
    /// An <see cref="INonceTracker"/> is not required to remember a nonce for more than 5 minutes; hence a nonce of the default <see cref="NonceGenerator"/> is always rejected when it was issued more than 4 minutes ago.
    /// When <see cref="NonceGenerator"/> has been customized, this delegate is responsible for the same: it must return <c>true</c> for a value that was issued more than 4 minutes ago, or not by the server. Otherwise, a request can be repeated.
    /// </remarks>
    public Func<string, TimeSpan, bool> NonceExpiredParser { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the server should bypass the calculation of HA1 password representation.
    /// </summary>
    /// <value><c>true</c> if the server should bypass the calculation of HA1 password representation; otherwise, <c>false</c>.</value>
    /// <remarks>When enabled, the server reads the HA1 value directly from a secured storage, hence this cannot be used in combination with session variants of <see cref="DigestCryptoAlgorithm"/>.</remarks>
    public bool UseServerSideHa1Storage { get; set; }

    internal bool HasCustomNonceGenerator => !ReferenceEquals(NonceGenerator, DefaultNonceGenerator);

    internal DateTime UtcNow => (TimeProvider ?? TimeProvider.System).GetUtcNow().UtcDateTime;

    /// <summary>
    /// Determines whether the public read-write properties of this instance are in a valid state.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// <seealso cref="Authenticator"/> cannot be null - or -
    /// <seealso cref="NonceExpiredParser"/> cannot be null - or -
    /// <seealso cref="NonceGenerator"/> cannot be null - or -
    /// <seealso cref="NonceSecret"/> cannot be null - or -
    /// <seealso cref="OpaqueGenerator"/> cannot be null - or -
    /// <seealso cref="Realm"/> cannot be null, empty or consist only of white-space characters.
    /// </exception>
    /// <remarks>This method is expected to throw exceptions when one or more conditions fails to be in a valid state.</remarks>
    public override void ValidateOptions()
    {
        Validator.ThrowIfInvalidState(Authenticator == null);
        Validator.ThrowIfInvalidState(string.IsNullOrWhiteSpace(Realm));
        Validator.ThrowIfInvalidState(NonceExpiredParser == null);
        Validator.ThrowIfInvalidState(NonceGenerator == null);
        Validator.ThrowIfInvalidState(NonceSecret == null);
        Validator.ThrowIfInvalidState(OpaqueGenerator == null);
        base.ValidateOptions();
    }
}
