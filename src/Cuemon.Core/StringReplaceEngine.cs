using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Cuemon;
internal sealed class StringReplaceEngine
{
    internal StringReplaceEngine(string value, IEnumerable<StringReplacePair> replacePairs, StringComparison comparison)
    {
        Value = value;
        ReplacePairs = replacePairs;
        Comparison = comparison;
        IsOrdinal = comparison is StringComparison.Ordinal or StringComparison.OrdinalIgnoreCase;
        if (!IsOrdinal)
        {
            GetCultureComparison(comparison, out var compareInfo, out var compareOptions);
            CompareInfo = compareInfo;
            CompareOptions = compareOptions;
        }
    }

    private string RenderReplacement()
    {
        var pairs = ReplacePairs as IReadOnlyList<StringReplacePair> ?? new List<StringReplacePair>(ReplacePairs);
        var pairCount = pairs.Count;
        if (pairCount == 0) { return Value; }

        if (pairCount == 1)
        {
            return RenderSingleReplacement(pairs[0].OldValue, pairs[0].NewValue);
        }

        return RenderMultiReplacement(pairs);
    }

    private string RenderMultiReplacement(IReadOnlyList<StringReplacePair> pairs)
    {
        var emptyPair = IndexOfEmptyPattern(pairs);
        var nextMatches = new int[pairs.Count];
        var nextLengths = new int[pairs.Count];

        // An empty pattern matches at every position, including positions inside a collation element, so a match found from an earlier position may not apply to the current one.
        var significantOffsets = !IsOrdinal && emptyPair > 0 ? GetSignificantOffsets() : null;
        if (significantOffsets == null)
        {
            for (var i = 0; i < pairs.Count; i++)
            {
                nextMatches[i] = FindMatch(pairs[i].OldValue, 0, Value.Length, out nextLengths[i]);
            }
        }

        StringBuilder builder = null;
        var pos = 0;
        var lastAppend = 0;
        var limit = emptyPair >= 0 ? Value.Length : Value.Length - 1;

        while (pos <= limit)
        {
            int matchIndex;
            int matchLength;
            var matchPair = significantOffsets == null
                ? FindEarliestPair(pairs, nextMatches, nextLengths, pos, out matchIndex, out matchLength)
                : FindPairAt(pairs, emptyPair, significantOffsets, pos, out matchIndex, out matchLength);

            if (matchPair < 0) { break; }

            builder ??= new StringBuilder(Value.Length);
            builder.Append(Value, lastAppend, matchIndex - lastAppend);
            builder.Append(pairs[matchPair].NewValue);

            lastAppend = matchIndex + matchLength;
            pos = matchLength > 0 ? lastAppend : matchIndex + 1;
        }

        if (builder == null) { return Value; }
        if (lastAppend < Value.Length)
        {
            builder.Append(Value, lastAppend, Value.Length - lastAppend);
        }
        return builder.ToString();
    }

    private static int IndexOfEmptyPattern(IReadOnlyList<StringReplacePair> pairs)
    {
        for (var i = 0; i < pairs.Count; i++)
        {
            if (pairs[i].OldValue.Length == 0) { return i; }
        }
        return -1;
    }

    /// <summary>
    /// Finds the pair with the earliest match at or after <paramref name="pos"/>; the first pair wins a tie.
    /// </summary>
    /// <remarks>
    /// Without a culture-aware empty pattern, <paramref name="pos"/> is either zero or the end of a match, which the runtime is expected to report on the boundary of a collation element.
    /// A match (or miss) found from an earlier position is therefore reused until it has been passed. This was verified empirically for ICU and Windows NLS; it is not a documented guarantee of either.
    /// </remarks>
    private int FindEarliestPair(IReadOnlyList<StringReplacePair> pairs, int[] nextMatches, int[] nextLengths, int pos, out int matchIndex, out int matchLength)
    {
        var matchPair = -1;
        matchIndex = int.MaxValue;
        matchLength = 0;
        for (var i = 0; i < pairs.Count && matchIndex != pos; i++)
        {
            if (nextMatches[i] >= 0 && nextMatches[i] < pos)
            {
                nextMatches[i] = FindMatch(pairs[i].OldValue, pos, Value.Length, out nextLengths[i]);
            }

            if (nextMatches[i] >= 0 && nextMatches[i] < matchIndex)
            {
                matchIndex = nextMatches[i];
                matchLength = nextLengths[i];
                matchPair = i;
            }
        }
        return matchPair;
    }

    /// <summary>
    /// Finds the first pair that matches exactly at <paramref name="pos"/>, which is the empty pattern unless a preceding pair matches.
    /// </summary>
    private int FindPairAt(IReadOnlyList<StringReplacePair> pairs, int emptyPair, int[] significantOffsets, int pos, out int matchIndex, out int matchLength)
    {
        matchIndex = pos;
        var rank = Array.BinarySearch(significantOffsets, pos);
        var isIgnorable = rank < 0;
        if (isIgnorable) { rank = ~rank; }
        for (var i = 0; i < emptyPair && pos < Value.Length; i++)
        {
            var oldValue = pairs[i].OldValue;
            if (isIgnorable && oldValue[0] != Value[pos]) { continue; } // a match starts at a significant character unless the pattern literally starts with the ignorable one
            var endRank = rank + GetMaxSignificantLength(oldValue);
            var endIndex = endRank < significantOffsets.Length ? significantOffsets[(int)endRank] : Value.Length;
            if (FindMatch(oldValue, pos, endIndex, out matchLength) == pos) { return i; }
        }
        matchLength = 0;
        return emptyPair;
    }

    /// <summary>
    /// Gets the offsets of all characters that, on their own, carry weight in a culture-aware comparison.
    /// </summary>
    private int[] GetSignificantOffsets()
    {
        var offsets = new List<int>(Value.Length);
        for (var i = 0; i < Value.Length; i++)
        {
            if (!IsIgnorable(i)) { offsets.Add(i); }
        }
        return offsets.ToArray();
    }

    private bool IsIgnorable(int index)
    {
        return CompareInfo.Compare(Value, index, 1, string.Empty, 0, 0, CompareOptions) == 0;
    }

    /// <summary>
    /// Gets the number of significant characters to search when deciding whether <paramref name="oldValue"/> matches at a given position.
    /// </summary>
    /// <remarks>
    /// This is an empirically derived search window, not a guaranteed upper bound for every globalization implementation.
    /// It allows 18 characters per non-ASCII character, the longest compatibility decomposition (U+FDFA; https://www.unicode.org/reports/tr15/), and two per ASCII character to cover compressed contractions (e.g., Hungarian "zzs" equals "zszs").
    /// The two additional characters expose the context that follows a match, e.g., a combining mark.
    /// Windows NLS may equate unusually long sequences of combining marks with far shorter ones; a match that depends on more marks than the window holds can be missed or misjudged.
    /// </remarks>
    private static long GetMaxSignificantLength(string oldValue)
    {
        var length = 2L;
        foreach (var c in oldValue)
        {
            length += c < 0x80 ? 2 : 18;
        }
        return length;
    }

    private string RenderSingleReplacement(string oldValue, string newValue)
    {
        if (oldValue.Length == 0)
        {
            return RenderEmptyPatternReplacement(newValue);
        }

        var index = FindMatch(oldValue, 0, Value.Length, out var matchLength);
        if (index < 0) { return Value; }

        var builder = new StringBuilder(Value.Length);
        var lastAppend = 0;
        while (index >= 0)
        {
            builder.Append(Value, lastAppend, index - lastAppend);
            builder.Append(newValue);
            lastAppend = index + matchLength;
            index = FindMatch(oldValue, lastAppend, Value.Length, out matchLength);
        }

        if (lastAppend < Value.Length)
        {
            builder.Append(Value, lastAppend, Value.Length - lastAppend);
        }
        return builder.ToString();
    }

    private int FindMatch(string oldValue, int startIndex, int endIndex, out int matchLength)
    {
        if (oldValue.Length == 0)
        {
            matchLength = 0;
            return startIndex;
        }

        if (IsOrdinal)
        {
            matchLength = oldValue.Length;
            return Value.IndexOf(oldValue, startIndex, Comparison);
        }

        return FindCultureMatch(oldValue, startIndex, endIndex, out matchLength);
    }

#if NET5_0_OR_GREATER
    private int FindCultureMatch(string oldValue, int startIndex, int endIndex, out int matchLength)
    {
        var index = CompareInfo.IndexOf(Value.AsSpan(startIndex, endIndex - startIndex), oldValue.AsSpan(), CompareOptions, out matchLength);
        return index < 0 || matchLength == 0 ? -1 : startIndex + index;
    }
#else
    private int FindCultureMatch(string oldValue, int startIndex, int endIndex, out int matchLength)
    {
        matchLength = 0;
        while (startIndex < endIndex)
        {
            var index = CompareInfo.IndexOf(Value, oldValue, startIndex, endIndex - startIndex, CompareOptions);
            if (index < 0 || IsIgnorablePattern(oldValue)) { break; }
            if (TryResolveMatchLength(oldValue, index, endIndex, out matchLength)) { return index; }
            startIndex = index + 1; // the match is a fraction of a collation element, hence no source range can be replaced
        }
        return -1;
    }

    /// <summary>
    /// Determines whether <paramref name="oldValue"/> carries no weight at all, in which case it is found in any text without consuming any of it.
    /// </summary>
    private bool IsIgnorablePattern(string oldValue)
    {
        return CompareInfo.Compare(oldValue, string.Empty, CompareOptions) == 0 && CompareInfo.IndexOf(" ", oldValue, CompareOptions) == 0; // NLS compares, but does not search, U+0000 as ignorable
    }

    /// <summary>
    /// Resolves the source range at <paramref name="index"/> that equals <paramref name="oldValue"/>, which is either a literal occurrence or the shortest equivalent.
    /// </summary>
    private bool TryResolveMatchLength(string oldValue, int index, int endIndex, out int matchLength)
    {
        matchLength = oldValue.Length;
        if (string.CompareOrdinal(Value, index, oldValue, 0, oldValue.Length) == 0) { return true; }

        var significantLength = GetMaxSignificantLength(oldValue);
        for (matchLength = 1; matchLength <= endIndex - index && significantLength > 0; matchLength++)
        {
            if (CompareInfo.Compare(Value, index, matchLength, oldValue, 0, oldValue.Length, CompareOptions) == 0) { return true; }
            if (!IsIgnorable(index + matchLength - 1)) { significantLength--; }
        }
        matchLength = 0;
        return false;
    }
#endif

    private static void GetCultureComparison(StringComparison comparison, out CompareInfo compareInfo, out CompareOptions compareOptions)
    {
        switch (comparison)
        {
            case StringComparison.InvariantCulture:
                compareInfo = CultureInfo.InvariantCulture.CompareInfo;
                compareOptions = CompareOptions.None;
                break;
            case StringComparison.InvariantCultureIgnoreCase:
                compareInfo = CultureInfo.InvariantCulture.CompareInfo;
                compareOptions = CompareOptions.IgnoreCase;
                break;
            case StringComparison.CurrentCultureIgnoreCase:
                compareInfo = CultureInfo.CurrentCulture.CompareInfo;
                compareOptions = CompareOptions.IgnoreCase;
                break;
            default:
                compareInfo = CultureInfo.CurrentCulture.CompareInfo;
                compareOptions = CompareOptions.None;
                break;
        }
    }

    private string RenderEmptyPatternReplacement(string newValue)
    {
        var emptyBuilder = new StringBuilder(Value.Length + ((newValue?.Length ?? 0) * (Value.Length + 1)));
        for (var i = 0; i < Value.Length; i++)
        {
            emptyBuilder.Append(newValue);
            emptyBuilder.Append(Value[i]);
        }
        emptyBuilder.Append(newValue);
        return emptyBuilder.ToString();
    }

    private StringComparison Comparison { get; }

    private bool IsOrdinal { get; }

    private CompareInfo CompareInfo { get; }

    private CompareOptions CompareOptions { get; }

    private IEnumerable<StringReplacePair> ReplacePairs { get; }

    private string Value { get; }

    public override string ToString()
    {
        return RenderReplacement();
    }
}
