using System;

namespace Cuemon.AspNetCore.Authentication;
/// <summary>
/// Represents tracking of server-generated nonce values.
/// </summary>
/// <remarks>
/// A request is accepted when <see cref="TryGetEntry"/> fails and <see cref="TryAddEntry"/> succeeds; hence an implementation must guarantee that an identifier can be added only once, also for concurrent requests. When an application runs on more than one instance, a shared implementation is needed to detect a request that is repeated on another instance.
/// The identifier is opaque and of constant size; it is derived from the nonce and the nonce count of a request with valid credentials. An entry can be removed after 5 minutes.
/// </remarks>
/// <seealso cref="IDisposable" />
public interface INonceTracker
{
    /// <summary>
    /// Attempts to get the <see cref="NonceTrackerEntry"/> associated with the specified <paramref name="nonce"/> from the tracker.
    /// </summary>
    /// <param name="nonce">The unique identifier of the tracker.</param>
    /// <param name="entry">When this method returns, contains the entry associated with the specified <paramref name="nonce"/>, or <c>null</c> if the operation failed.</param>
    /// <returns><c>true</c> if the <paramref name="entry"/> was found in the tracker; otherwise, <c>false</c>.</returns>
    bool TryGetEntry(string nonce, out NonceTrackerEntry entry);

    /// <summary>
    /// Attempts to insert a <see cref="NonceTrackerEntry"/> into the tracker.
    /// </summary>
    /// <param name="nonce">The unique identifier of the tracker.</param>
    /// <param name="count">The number or bit string that should be used only once.</param>
    /// <returns><c>true</c> if insertion succeeded; otherwise, <c>false</c> when there is already an entry in the tracker with the same key.</returns>
    bool TryAddEntry(string nonce, int count);

    /// <summary>
    /// Attempts to remove an entry from the tracker.
    /// </summary>
    /// <param name="nonce">The unique identifier of the tracker.</param>
    /// <returns><c>true</c> if the entry is removed from the tracker; otherwise, <c>false</c>.</returns>
    bool TryRemoveEntry(string nonce);
}
