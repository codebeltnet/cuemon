using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Cuemon;
internal sealed class StringReplaceEngine
{
    internal StringReplaceEngine(string value, IEnumerable<StringReplacePair> replacePairs, StringComparison comparison)
    {
        Value = value;
        ReplacePairs = replacePairs;
        Comparison = comparison;
        LastStartIndex = -1;
        LastLength = -1;
        ReplaceCoordinates = new List<StringReplaceCoordinate>();
    }

    private static RegexOptions ToRegExOptions(StringComparison comparison)
    {
        switch (comparison)
        {
            case StringComparison.InvariantCulture:
                return RegexOptions.CultureInvariant;
            case StringComparison.InvariantCultureIgnoreCase:
                return RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
            case StringComparison.CurrentCultureIgnoreCase:
                return RegexOptions.IgnoreCase;
            default:
                return RegexOptions.None;
        }
    }

    private static string ToRegExPattern(IEnumerable<StringReplacePair> replacePairs, out IList<string> replacements) // the group of a match is the position of its replacement, as the matched text may have another casing than the text to find
    {
        replacements = new List<string>();
        var pattern = new StringBuilder();
        foreach (var replacePair in replacePairs)
        {
            if (pattern.Length > 0) { pattern.Append('|'); }
            pattern.Append('(');
            foreach (var character in replacePair.OldValue)
            {
                pattern.Append(@"\u")
                    .Append(ToLowerHexChar((character >> 12) & 0xF))
                    .Append(ToLowerHexChar((character >> 8) & 0xF))
                    .Append(ToLowerHexChar((character >> 4) & 0xF))
                    .Append(ToLowerHexChar(character & 0xF));
            }
            pattern.Append(')');
            replacements.Add(replacePair.NewValue);
        }
        return pattern.ToString();
    }

    private string RenderReplacement()
    {
        if (Comparison is StringComparison.Ordinal or StringComparison.OrdinalIgnoreCase)
        {
            return RenderOrdinalReplacement();
        }

        var pattern = ToRegExPattern(ReplacePairs, out var replacements);
        if (replacements.Count == 0) { return Value; }
        var regex = new Regex(pattern, ToRegExOptions(Comparison), TimeSpan.FromSeconds(2));
        var matches = regex.Matches(Value);
        foreach (Match match in matches)
        {
            var pair = 0;
            while (!match.Groups[pair + 1].Success) { pair++; }
            ReplaceCoordinates.Add(new StringReplaceCoordinate(match.Index, match.Length, replacements[pair]));
        }

        var startIndex = 0;
        if (ReplaceCoordinates.Count == 0) { return Value; }
        var builder = new StringBuilder();
        foreach (var replaceCoordinate in ReplaceCoordinates)
        {
            var currentIndex = replaceCoordinate.StartIndex;
            var currentLength = replaceCoordinate.Length;

            if (LastStartIndex == -1)
            {
                builder.Append(Value, startIndex, currentIndex);
            }
            else
            {
                if (currentIndex > LastStartIndex)
                {
                    var lastPosition = LastStartIndex + LastLength;
                    builder.Append(Value, lastPosition, currentIndex - lastPosition);
                }
            }
            builder.Append(replaceCoordinate.Value);
            LastLength = currentLength;
            LastStartIndex = currentIndex;
        }

        startIndex = LastStartIndex + LastLength;
        if (startIndex < Value.Length)
        {
            builder.Append(Value, startIndex, Value.Length - startIndex);
        }

        return builder.ToString();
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
            var emptyBuilder = new StringBuilder(Value.Length + ((newValue?.Length ?? 0) * (Value.Length + 1)));
            for (var i = 0; i < Value.Length; i++)
            {
                emptyBuilder.Append(newValue);
                emptyBuilder.Append(Value[i]);
            }
            emptyBuilder.Append(newValue);
            return emptyBuilder.ToString();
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

    private static char ToLowerHexChar(int value)
    {
        return (char)(value < 10 ? '0' + value : 'a' + (value - 10));
    }

    private StringComparison Comparison { get; set; }

    private IEnumerable<StringReplacePair> ReplacePairs { get; set; }

    private List<StringReplaceCoordinate> ReplaceCoordinates { get; set; }

    private int LastStartIndex { get; set; }

    private int LastLength { get; set; }

    private string Value { get; set; }

    public override string ToString()
    {
        return RenderReplacement();
    }
}
