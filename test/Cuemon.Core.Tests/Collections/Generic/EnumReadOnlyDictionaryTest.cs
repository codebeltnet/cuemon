using System;
using System.Linq;
using System.Net;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Collections.Generic;
/// <summary>
/// Tests for the <see cref="EnumReadOnlyDictionary{TEnum}"/> class.
/// </summary>
public class EnumReadOnlyDictionaryTest : Test
{
    public EnumReadOnlyDictionaryTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void Ctor_ShouldMapIntegralsToNames()
    {
        var sut = new EnumReadOnlyDictionary<DayOfWeek>();

        Assert.Equal(7, sut.Count);
        Assert.Equal("Sunday", sut[0]);
        Assert.Equal("Saturday", sut[6]);
    }

    [Fact]
    public void Ctor_ShouldIncludeAllNames_WhenSeveralNamesShareValue()
    {
        var sut = new EnumReadOnlyDictionary<HttpStatusCode>();

        Assert.Equal(Enum.GetValues(typeof(HttpStatusCode)).Cast<HttpStatusCode>().Distinct().Count(), sut.Count);
        Assert.Equal("OK", sut[200]);
        Assert.Equal("Ambiguous,MultipleChoices", sut[300]);
        Assert.Equal("Moved,MovedPermanently", sut[301]);
        Assert.Equal("Found,Redirect", sut[302]);
        Assert.Equal(Enum.GetNames(typeof(HttpStatusCode)).OrderBy(name => name, StringComparer.Ordinal), sut.Values.SelectMany(value => value.Split(',')).OrderBy(name => name, StringComparer.Ordinal));
    }

    [Fact]
    public void Ctor_ShouldOrderNamesOrdinally_WhenSeveralNamesShareValue()
    {
        var sut = new EnumReadOnlyDictionary<UnorderedNames>();

        Assert.Equal(2, sut.Count);
        Assert.Equal("Zulu,_underscore,alpha", sut[1]); // neither the declared nor a linguistic order
        Assert.Equal("Single", sut[2]);
    }

    [Fact]
    public void Ctor_ShouldUseDeclaredNames_WhenEnumerationHasFlags()
    {
        var sut = new EnumReadOnlyDictionary<Permissions>();

        Assert.Equal(new[] { 0, 1, 2, 3 }, sut.Keys.Select(key => key.ToInt32(null)));
        Assert.Equal(new[] { "None", "Read", "Write", "All,ReadWrite" }, sut.Values); // a combination is not split into its parts
    }

    [Fact]
    public void Ctor_ShouldSupportAllUnderlyingTypes()
    {
        AssertNames<SByteValues, sbyte>(sbyte.MinValue, sbyte.MaxValue);
        AssertNames<ByteValues, byte>(byte.MinValue, byte.MaxValue);
        AssertNames<Int16Values, short>(short.MinValue, short.MaxValue);
        AssertNames<UInt16Values, ushort>(ushort.MinValue, ushort.MaxValue);
        AssertNames<Int32Values, int>(int.MinValue, int.MaxValue);
        AssertNames<UInt32Values, uint>(uint.MinValue, uint.MaxValue);
        AssertNames<Int64Values, long>(long.MinValue, long.MaxValue);
        AssertNames<UInt64Values, ulong>(ulong.MinValue, ulong.MaxValue);
    }

    [Fact]
    public void Ctor_ShouldBeEmpty_WhenEnumerationHasNoMembers()
    {
        Assert.Empty(new EnumReadOnlyDictionary<NoValues>());
    }

    [Fact]
    public void Ctor_ShouldThrowTypeArgumentException_WhenTypeIsNotAnEnumeration()
    {
        Assert.Throws<TypeArgumentException>(() => new EnumReadOnlyDictionary<int>());
    }

    private static void AssertNames<TEnum, TIntegral>(TIntegral min, TIntegral max) where TEnum : struct, IConvertible where TIntegral : struct, IConvertible
    {
        var sut = new EnumReadOnlyDictionary<TEnum>();

        Assert.Equal(2, sut.Count);
        Assert.All(sut.Keys, key => Assert.IsType<TIntegral>(key));
        Assert.Equal("Min", sut[min]);
        Assert.Equal("Max,Maximum", sut[max]);
    }

    private enum UnorderedNames
    {
        alpha = 1,
        Zulu = 1,
        _underscore = 1,
        Single = 2
    }

    [Flags]
    private enum Permissions
    {
        None = 0,
        Read = 1,
        Write = 2,
        ReadWrite = Read | Write,
        All = ReadWrite
    }

    private enum NoValues
    {
    }

    private enum SByteValues : sbyte
    {
        Maximum = sbyte.MaxValue,
        Max = sbyte.MaxValue,
        Min = sbyte.MinValue
    }

    private enum ByteValues : byte
    {
        Maximum = byte.MaxValue,
        Max = byte.MaxValue,
        Min = byte.MinValue
    }

    private enum Int16Values : short
    {
        Maximum = short.MaxValue,
        Max = short.MaxValue,
        Min = short.MinValue
    }

    private enum UInt16Values : ushort
    {
        Maximum = ushort.MaxValue,
        Max = ushort.MaxValue,
        Min = ushort.MinValue
    }

    private enum Int32Values : int
    {
        Maximum = int.MaxValue,
        Max = int.MaxValue,
        Min = int.MinValue
    }

    private enum UInt32Values : uint
    {
        Maximum = uint.MaxValue,
        Max = uint.MaxValue,
        Min = uint.MinValue
    }

    private enum Int64Values : long
    {
        Maximum = long.MaxValue,
        Max = long.MaxValue,
        Min = long.MinValue
    }

    private enum UInt64Values : ulong
    {
        Maximum = ulong.MaxValue,
        Max = ulong.MaxValue,
        Min = ulong.MinValue
    }
}
