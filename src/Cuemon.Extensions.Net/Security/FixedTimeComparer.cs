using System;
#if NET10_0_OR_GREATER
using System.Runtime.InteropServices;
using System.Security.Cryptography;
#else
using System.Runtime.CompilerServices;
#endif

namespace Cuemon.Extensions.Net.Security;
internal static class FixedTimeComparer
{
    /// <summary>
    /// Determines whether two strings are identical (ordinal), in an amount of time that depends on their length, but not on their content.
    /// </summary>
    /// <param name="left">The first string to compare. Cannot be null.</param>
    /// <param name="right">The second string to compare. Cannot be null.</param>
    /// <returns><c>true</c> if both strings have the same length and the same content; otherwise, <c>false</c>.</returns>
#if NET10_0_OR_GREATER
    internal static bool AreEqual(string left, string right)
    {
        return CryptographicOperations.FixedTimeEquals(MemoryMarshal.AsBytes(left.AsSpan()), MemoryMarshal.AsBytes(right.AsSpan()));
    }
#else
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)] // equivalent of CryptographicOperations.FixedTimeEquals; neither inlining nor optimization may introduce an early exit
    internal static bool AreEqual(string left, string right)
    {
        if (left.Length != right.Length) { return false; }
        var difference = 0;
        for (var i = 0; i < left.Length; i++) { difference |= left[i] ^ right[i]; }
        return difference == 0;
    }
#endif
}
