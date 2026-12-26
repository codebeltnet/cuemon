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
    }

    private string RenderReplacement()
    {
        if (Comparison is StringComparison.Ordinal or StringComparison.OrdinalIgnoreCase)
        {
            return RenderOrdinalReplacement();
        }

        return RenderCultureReplacement();
    }

    private string RenderCultureReplacement()
    {
        var pairs = ReplacePairs as IReadOnlyList<StringReplacePair> ?? new List<StringReplacePair>(ReplacePairs);
        var pairCount = pairs.Count;
        if (pairCount == 0) { return Value; }

        GetCultureComparison(Comparison, out var compareInfo, out var compareOptions);

        if (pairCount == 1)
        {
            return RenderSingleCultureReplacement(pairs[0].OldValue, pairs[0].NewValue, compareInfo, compareOptions);
        }

        var nextMatches = new int[pairCount];
        var nextLengths = new int[pairCount];
        var hasEmptyPattern = false;
        for (var i = 0; i < pairCount; i++)
        {
            var oldValue = pairs[i].OldValue;
            if (oldValue.Length == 0) { hasEmptyPattern = true; }
            nextMatches[i] = FindCultureMatch(compareInfo, compareOptions, oldValue, 0, out nextLengths[i]);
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
                var matchIndex = nextMatches[i];
                if (matchIndex >= 0 && matchIndex < pos)
                {
                    matchIndex = FindCultureMatch(compareInfo, compareOptions, pairs[i].OldValue, pos, out nextLengths[i]);
                    nextMatches[i] = matchIndex;
                }

                if (matchIndex >= 0 && matchIndex < bestIndex)
                {
                    bestIndex = matchIndex;
                    bestLength = nextLengths[i];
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

    private string RenderSingleCultureReplacement(string oldValue, string newValue, CompareInfo compareInfo, CompareOptions compareOptions)
    {
        if (oldValue.Length == 0)
        {
            return RenderEmptyPatternReplacement(newValue);
        }

        var index = FindCultureMatch(compareInfo, compareOptions, oldValue, 0, out var matchLength);
        if (index < 0) { return Value; }

        var builder = new StringBuilder(Value.Length);
        var lastAppend = 0;
        while (index >= 0)
        {
            builder.Append(Value, lastAppend, index - lastAppend);
            builder.Append(newValue);
            lastAppend = index + matchLength;
            var nextPos = matchLength > 0 ? lastAppend : index + 1;
            index = FindCultureMatch(compareInfo, compareOptions, oldValue, nextPos, out matchLength);
        }

        if (lastAppend < Value.Length)
        {
            builder.Append(Value, lastAppend, Value.Length - lastAppend);
        }
        return builder.ToString();
    }

    private int FindCultureMatch(CompareInfo compareInfo, CompareOptions compareOptions, string oldValue, int startIndex, out int matchLength)
    {
        if (oldValue.Length == 0)
        {
            matchLength = 0;
            return startIndex <= Value.Length ? startIndex : -1;
        }

        if (startIndex >= Value.Length)
        {
            matchLength = 0;
            return -1;
        }

#if NET5_0_OR_GREATER
        var relativeIndex = compareInfo.IndexOf(Value.AsSpan(startIndex), oldValue.AsSpan(), compareOptions, out matchLength);
        return relativeIndex < 0 ? -1 : startIndex + relativeIndex;
#else
        var index = compareInfo.IndexOf(Value, oldValue, startIndex, Value.Length - startIndex, compareOptions);
        if (index < 0)
        {
            matchLength = 0;
            return -1;
        }

        matchLength = ResolveCultureMatchLength(compareInfo, compareOptions, index, oldValue);
        return index;
#endif
    }

#if !NET5_0_OR_GREATER
    private int ResolveCultureMatchLength(CompareInfo compareInfo, CompareOptions compareOptions, int index, string oldValue)
    {
        var maxLength = Value.Length - index;
        var candidateLength = oldValue.Length;
        if (candidateLength > 0 && candidateLength <= maxLength &&
            compareInfo.Compare(Value, index, candidateLength, oldValue, 0, oldValue.Length, compareOptions) == 0 &&
            (candidateLength == 1 || compareInfo.Compare(Value, index, candidateLength - 1, oldValue, 0, oldValue.Length, compareOptions) != 0))
        {
            return candidateLength;
        }

        for (var length = 0; length <= maxLength; length++)
        {
            if (compareInfo.Compare(Value, index, length, oldValue, 0, oldValue.Length, compareOptions) == 0)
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

    private string RenderOrdinalReplacement()
    {
        var pairs = ReplacePairs as IReadOnlyList<StringReplacePair> ?? new List<StringReplacePair>(ReplacePairs);
        var pairCount = pairs.Count;
        if (pairCount == 0) { return Value; }

        if (pairCount == 1)
        {
            return RenderSingleOrdinalReplacement(pairs[0].OldValue, pairs[0].NewValue);
        }

        var nextMatches = new int[pairCount];
        var hasEmptyPattern = false;
        for (var i = 0; i < pairCount; i++)
        {
            var oldValue = pairs[i].OldValue;
            if (oldValue.Length == 0) { hasEmptyPattern = true; }
            nextMatches[i] = Value.IndexOf(oldValue, 0, Comparison);
        }

        StringBuilder builder = null;
        var pos = 0;
        var lastAppend = 0;
        var limit = hasEmptyPattern ? Value.Length : Value.Length - 1;

        while (pos <= limit)
        {
            var bestIndex = int.MaxValue;
            var bestPair = -1;

            for (var i = 0; i < pairCount; i++)
            {
                var matchIndex = nextMatches[i];
                if (matchIndex >= 0 && matchIndex < pos)
                {
                    matchIndex = Value.IndexOf(pairs[i].OldValue, pos, Comparison);
                    nextMatches[i] = matchIndex;
                }

                if (matchIndex >= 0 && matchIndex < bestIndex)
                {
                    bestIndex = matchIndex;
                    bestPair = i;
                    if (bestIndex == pos) { break; }
                }
            }

            if (bestPair < 0) { break; }

            builder ??= new StringBuilder(Value.Length);
            builder.Append(Value, lastAppend, bestIndex - lastAppend);
            builder.Append(pairs[bestPair].NewValue);

            var matchLength = pairs[bestPair].OldValue.Length;
            lastAppend = bestIndex + matchLength;
            pos = matchLength > 0 ? lastAppend : bestIndex + 1;
        }

        if (builder == null) { return Value; }
        if (lastAppend < Value.Length)
        {
            builder.Append(Value, lastAppend, Value.Length - lastAppend);
        }
        return builder.ToString();
    }

    private string RenderSingleOrdinalReplacement(string oldValue, string newValue)
    {
        if (oldValue.Length == 0)
        {
            return RenderEmptyPatternReplacement(newValue);
        }

        var index = Value.IndexOf(oldValue, 0, Comparison);
        if (index < 0) { return Value; }

        var builder = new StringBuilder(Value.Length);
        var lastAppend = 0;
        while (index >= 0)
        {
            builder.Append(Value, lastAppend, index - lastAppend);
            builder.Append(newValue);
            lastAppend = index + oldValue.Length;
            index = Value.IndexOf(oldValue, lastAppend, Comparison);
        }

        if (lastAppend < Value.Length)
        {
            builder.Append(Value, lastAppend, Value.Length - lastAppend);
        }
        return builder.ToString();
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

    private StringComparison Comparison { get; set; }

    private IEnumerable<StringReplacePair> ReplacePairs { get; set; }

    private string Value { get; set; }

    public override string ToString()
    {
        return RenderReplacement();
    }
}
