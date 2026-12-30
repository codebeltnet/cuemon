using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Cuemon.Collections.Generic;
/// <summary>
/// Represents a read-only collection of key/value pairs that provides information about the specified <typeparamref name="TEnum"/>.
/// Implements the <see cref="ReadOnlyDictionary{TKey, TValue}" />
/// </summary>
/// <typeparam name="TEnum">The type of the enumeration.</typeparam>
/// <remarks>Each key is a distinct underlying value of <typeparamref name="TEnum"/>. When several names share the same underlying value, all of them are included, in ordinal order and separated by a comma, e.g., <c>Ambiguous,MultipleChoices</c>.</remarks>
/// <seealso cref="ReadOnlyDictionary{TKey, TValue}" />
public class EnumReadOnlyDictionary<TEnum> : ReadOnlyDictionary<IConvertible, string> where TEnum : struct, IConvertible
{
    /// <summary>
    /// Initializes a new instance of the <see cref="EnumReadOnlyDictionary{TEnum}"/> class.
    /// </summary>
    /// <exception cref="TypeArgumentException">
    /// <typeparamref name="TEnum"/> does not represents an enumeration.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// <typeparamref name="TEnum"/> is a type from an assembly loaded in a reflection-only context.
    /// </exception>
    public EnumReadOnlyDictionary() : base(Initialize())
    {
    }

    private static IDictionary<IConvertible, string> Initialize()
    {
        Validator.ThrowIfNotEnumType<TEnum>(nameof(TEnum));
        var dictionary = new Dictionary<IConvertible, string>();
        var names = Enum.GetNames(typeof(TEnum));
        var values = (TEnum[])Enum.GetValues(typeof(TEnum)); // same order as names; equal values are adjacent
        var integral = Enum.GetUnderlyingType(typeof(TEnum));
        var index = 0;
        while (index < values.Length)
        {
            var count = 1;
            while (index + count < values.Length && EqualityComparer<TEnum>.Default.Equals(values[index], values[index + count])) { count++; }
            var name = names[index];
            if (count > 1)
            {
                Array.Sort(names, index, count, StringComparer.Ordinal);
                name = DelimitedString.Create(new ArraySegment<string>(names, index, count));
            }
            dictionary.Add((IConvertible)Decorator.Enclose<object>(values[index]).ChangeType(integral), name);
            index += count;
        }
        return dictionary;
    }
}
