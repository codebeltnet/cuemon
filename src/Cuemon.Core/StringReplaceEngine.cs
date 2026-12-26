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
        var pairCount = pairs.Count;
        var nextMatches = new int[pairCount];
        var nextLengths = new int[pairCount];
        var hasEmptyPattern = false;
        for (var i = 0; i < pairCount; i++)
        {
            var oldValue = pairs[i].OldValue;
            if (oldValue.Length == 0) { hasEmptyPattern = true; }
            nextMatches[i] = FindMatch(oldValue, 0, out nextLengths[i]);
        }

        StringBuilder builder = null;
        var pos = 0;
        var lastAppend = 0;
        var limit = hasEmptyPattern ? Value.Length : Value.Length - 1;

        while (pos <= limit)
        {
            var bestIndex = int.MaxValue;
            var bestLength = 0;
            var bestPair = -1;

            for (var i = 0; i < pairCount; i++)
            {
                var oldValue = pairs[i].OldValue;
                var matchIndex = nextMatches[i];
                var matchLength = nextLengths[i];

                if (matchIndex >= 0 && matchIndex < pos)
                {
                    matchIndex = FindMatch(oldValue, pos, out matchLength);
                    nextMatches[i] = matchIndex;
                    nextLengths[i] = matchLength;
                }
                else if (!IsOrdinal && pos > 0 && oldValue.Length > 0 && matchIndex != pos && TryMatchCulturePrefix(oldValue, pos, out var prefixLength))
                {
                    matchIndex = pos;
                    matchLength = prefixLength;
                }

                if (matchIndex >= 0 && matchIndex < bestIndex)
                {
                    bestIndex = matchIndex;
                    bestLength = matchLength;
                    bestPair = i;
                    if (bestIndex == pos) { break; }
                }
            }

            if (bestPair < 0) { break; }

            builder ??= new StringBuilder(Value.Length);
            builder.Append(Value, lastAppend, bestIndex - lastAppend);
            builder.Append(pairs[bestPair].NewValue);

            lastAppend = bestIndex + bestLength;
            pos = bestLength > 0 ? lastAppend : bestIndex + 1;
        }

        if (builder == null) { return Value; }
        if (lastAppend < Value.Length)
        {
            builder.Append(Value, lastAppend, Value.Length - lastAppend);
        }
        return builder.ToString();
    }

    private string RenderSingleReplacement(string oldValue, string newValue)
    {
        if (oldValue.Length == 0)
        {
            return RenderEmptyPatternReplacement(newValue);
        }

        var index = FindMatch(oldValue, 0, out var matchLength);
        if (index < 0) { return Value; }

        var builder = new StringBuilder(Value.Length);
        var lastAppend = 0;
        while (index >= 0)
        {
            builder.Append(Value, lastAppend, index - lastAppend);
            builder.Append(newValue);
            lastAppend = index + matchLength;
            index = FindMatch(oldValue, lastAppend, out matchLength);
        }

        if (lastAppend < Value.Length)
        {
            builder.Append(Value, lastAppend, Value.Length - lastAppend);
        }
        return builder.ToString();
    }

    private int FindMatch(string oldValue, int startIndex, out int matchLength)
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

        if (startIndex >= Value.Length)
        {
            matchLength = 0;
            return -1;
        }

#if NET5_0_OR_GREATER
        var relativeIndex = CompareInfo.IndexOf(Value.AsSpan(startIndex), oldValue.AsSpan(), CompareOptions, out matchLength);
        if (relativeIndex < 0 || matchLength == 0)
        {
            matchLength = 0;
            return -1;
        }
        return startIndex + relativeIndex;
#else
        var index = CompareInfo.IndexOf(Value, oldValue, startIndex, Value.Length - startIndex, CompareOptions);
        if (index < 0)
        {
            matchLength = 0;
            return -1;
        }

        matchLength = ResolveCultureMatchLength(index, oldValue);
        if (matchLength == 0)
        {
            return -1;
        }
        return index;
#endif
    }

    private bool TryMatchCulturePrefix(string oldValue, int startIndex, out int matchLength)
    {
        if (startIndex >= Value.Length)
        {
            matchLength = 0;
            return false;
        }

#if NET5_0_OR_GREATER
        if (CompareInfo.IsPrefix(Value.AsSpan(startIndex), oldValue.AsSpan(), CompareOptions, out matchLength) && matchLength > 0)
        {
            return true;
        }
        matchLength = 0;
        return false;
#else
        if (CompareInfo.IsPrefix(Value.Substring(startIndex), oldValue, CompareOptions))
        {
            matchLength = ResolveCultureMatchLength(startIndex, oldValue);
            return matchLength > 0;
        }
        matchLength = 0;
        return false;
#endif
    }

#if !NET5_0_OR_GREATER
    private int ResolveCultureMatchLength(int index, string oldValue)
    {
        var maxLength = Value.Length - index;
        var candidateLength = oldValue.Length;
        if (candidateLength > 0 && candidateLength <= maxLength &&
            CompareInfo.Compare(Value, index, candidateLength, oldValue, 0, oldValue.Length, CompareOptions) == 0 &&
            (candidateLength == 1 || CompareInfo.Compare(Value, index, candidateLength - 1, oldValue, 0, oldValue.Length, CompareOptions) != 0))
        {
            return candidateLength;
        }

        for (var length = 0; length <= maxLength; length++)
        {
            if (CompareInfo.Compare(Value, index, length, oldValue, 0, oldValue.Length, CompareOptions) == 0)
            {
                return length;
            }
        }

        return Math.Min(oldValue.Length, maxLength);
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
