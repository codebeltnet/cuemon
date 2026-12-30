using System;
using System.Buffers;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Cuemon.AspNetCore.Authentication.Digest;
/// <summary>
/// Adds proof of origin and time of issue to the value provided by <see cref="DigestAuthenticationOptions.NonceGenerator"/>, so that a nonce is only accepted from a server that knows <see cref="DigestAuthenticationOptions.NonceSecret"/>, and only while a repeated nonce count can be detected.
/// </summary>
/// <remarks>A custom <see cref="DigestAuthenticationOptions.NonceGenerator"/> decides what is sent to a client; hence its value is left as is, and <see cref="DigestAuthenticationOptions.NonceExpiredParser"/> is responsible for the verification. Otherwise, the format is <c>{nonce}.{token}</c> where the token is the hexadecimal representation of the time of issue, a random value and the HMAC (SHA-256) of these, the realm and the nonce.</remarks>
internal static class DigestNonce
{
    private const string Separator = ".";
    private const int TimestampSize = sizeof(long);
    private const int EntropySize = 16;
    private const int SignedSize = TimestampSize + EntropySize;
    private const int TokenSize = SignedSize + HMACSHA256.HashSizeInBytes;

    /// <summary>
    /// The time an <see cref="INonceTracker"/> must remember a nonce count.
    /// </summary>
    internal static readonly TimeSpan TrackingPeriod = TimeSpan.FromMinutes(5);

    /// <summary>
    /// The time a nonce can appear to be issued in the future, as the clock of another instance can be ahead.
    /// </summary>
    internal static readonly TimeSpan MaximumClockSkew = TimeSpan.FromMinutes(1);

    private static readonly TimeSpan MaximumLifetime = TrackingPeriod - MaximumClockSkew; // a nonce that is used as early as possible is still remembered when it expires

    internal static string Create(DigestAuthenticationOptions options, string entityTag)
    {
        var utcNow = options.UtcNow;
        var secret = options.HasCustomNonceGenerator ? options.NonceSecret() : GetSecret(options);
        var nonce = options.NonceGenerator(utcNow, entityTag, secret);
        if (options.HasCustomNonceGenerator) { return nonce; }

        Span<byte> token = stackalloc byte[TokenSize];
        BinaryPrimitives.WriteInt64BigEndian(token, utcNow.Ticks);
        RandomNumberGenerator.Fill(token.Slice(TimestampSize, EntropySize)); // two clients that are challenged at the same time must not share a nonce
        ComputeHash(secret, token.Slice(0, SignedSize), options.Realm, nonce, token.Slice(SignedSize));
        return string.Concat(nonce, Separator, Convert.ToHexStringLower(token));
    }

    internal static bool TryValidate(DigestAuthenticationOptions options, string value, out string nonce)
    {
        nonce = null;
        if (options.HasCustomNonceGenerator)
        {
            nonce = value;
            return !string.IsNullOrEmpty(value);
        }

        var separator = value?.LastIndexOf(Separator, StringComparison.Ordinal) ?? -1;
        if (separator < 0 || value.Length - separator - Separator.Length != TokenSize * 2) { return false; }

        Span<byte> token = stackalloc byte[TokenSize];
        if (Convert.FromHexString(value.AsSpan(separator + Separator.Length), token, out _, out _) != OperationStatus.Done) { return false; }

        var candidate = value.Substring(0, separator);
        Span<byte> hash = stackalloc byte[HMACSHA256.HashSizeInBytes];
        ComputeHash(GetSecret(options), token.Slice(0, SignedSize), options.Realm, candidate, hash);
        if (!CryptographicOperations.FixedTimeEquals(hash, token.Slice(SignedSize))) { return false; }

        var age = TimeSpan.FromTicks(options.UtcNow.Ticks - BinaryPrimitives.ReadInt64BigEndian(token));
        if (age < -MaximumClockSkew || age > MaximumLifetime) { return false; }

        nonce = candidate;
        return true;
    }

    private static byte[] GetSecret(DigestAuthenticationOptions options)
    {
        var secret = options.NonceSecret();
        if (secret == null || secret.Length == 0) { throw new InvalidOperationException(FormattableString.Invariant($"The {nameof(options.NonceSecret)} delegate cannot provide an empty secret.")); }
        return secret;
    }

    private static void ComputeHash(byte[] secret, ReadOnlySpan<byte> token, string realm, string nonce, Span<byte> destination)
    {
        var realmBytes = Encoding.UTF8.GetBytes(realm);
        Span<byte> realmSize = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32BigEndian(realmSize, realmBytes.Length); // preserves the boundary between realm and nonce

        using (var hmac = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, secret))
        {
            hmac.AppendData(token);
            hmac.AppendData(realmSize);
            hmac.AppendData(realmBytes);
            hmac.AppendData(Encoding.UTF8.GetBytes(nonce));
            hmac.GetHashAndReset(destination);
        }
    }
}
