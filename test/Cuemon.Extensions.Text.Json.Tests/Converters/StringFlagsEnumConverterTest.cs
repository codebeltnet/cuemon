using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Extensions.Text.Json.Converters;
public class StringFlagsEnumConverterTest : Test
{
    public StringFlagsEnumConverterTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void Write_ShouldWriteNullArray_WhenValueIsNull()
    {
        var sut = new StringFlagsEnumConverter();
        var options = new JsonSerializerOptions()
        {
            PropertyNamingPolicy = null
        };
        var converter = sut.CreateConverter(typeof(GuidFormats), options);

        var json = InvokeWrite(converter, null, options);

        Assert.Equal("[null]", json);
    }

    [Fact]
    public void Write_ShouldWriteNothing_WhenEnumDoesNotHaveFlagsAttribute()
    {
        var sut = new StringFlagsEnumConverter();
        var options = new JsonSerializerOptions()
        {
            PropertyNamingPolicy = null
        };
        var converter = sut.CreateConverter(typeof(DayOfWeek), options);

        var json = InvokeWrite(converter, DayOfWeek.Friday, options);

        Assert.False(sut.CanConvert(typeof(DayOfWeek)));
        Assert.Equal(string.Empty, json);
    }

    private static string InvokeWrite(JsonConverter converter, Enum value, JsonSerializerOptions options)
    {
        using (var stream = new MemoryStream())
        {
            using (var writer = new Utf8JsonWriter(stream))
            {
                var method = converter.GetType().GetMethod("Write", BindingFlags.Instance | BindingFlags.Public);
                method.Invoke(converter, new object[] { writer, value, options });
                writer.Flush();
            }
            return Encoding.UTF8.GetString(stream.ToArray());
        }
    }

    [Fact]
    public void Read_ShouldOnlyReadItsOwnArray_WhenPartOfAnObject()
    {
        foreach (var policy in new[] { null, JsonNamingPolicy.CamelCase, JsonNamingPolicy.SnakeCaseLower })
        {
            var options = new JsonSerializerOptions() { PropertyNamingPolicy = policy };
            options.Converters.Add(new StringFlagsEnumConverter());
            var expected = new Permissions() { Before = "x", Access = WideAccess.ReadOnly | WideAccess.TopSecret, Scope = WideAccess.None, After = "y" };

            var json = JsonSerializer.Serialize(expected, options);
            TestOutput.WriteLine(json);
            var actual = JsonSerializer.Deserialize<Permissions>(json, options);

            Assert.Equal(expected.Before, actual.Before);
            Assert.Equal(expected.Access, actual.Access);
            Assert.Equal(expected.Scope, actual.Scope);
            Assert.Equal(expected.After, actual.After);
        }
    }

    [Fact]
    public void Read_ShouldNotReadNextProperty_WhenUnderlyingTypeIsInt32() // isolates the position of the reader from the size of the underlying type
    {
        var options = new JsonSerializerOptions();
        options.Converters.Add(new StringFlagsEnumConverter());

        var actual = JsonSerializer.Deserialize<Dictionary<string, Int32Flags>>("""{"first":["Low"],"second":["Low","High"],"third":[]}""", options);

        Assert.Equal(Int32Flags.Low, actual["first"]);
        Assert.Equal(Int32Flags.Low | Int32Flags.High, actual["second"]);
        Assert.Equal((Int32Flags)0, actual["third"]);
    }

    [Theory]
    [InlineData("[]", WideAccess.None)]
    [InlineData("[\"readonly\"]", WideAccess.ReadOnly)]
    [InlineData("[\"ReadOnly\",\"TopSecret\"]", WideAccess.ReadOnly | WideAccess.TopSecret)]
    [InlineData("\"ReadOnly, TopSecret\"", WideAccess.ReadOnly | WideAccess.TopSecret)]
    public void Read_ShouldCombineFlags(string json, WideAccess expected)
    {
        var options = new JsonSerializerOptions();
        options.Converters.Add(new StringFlagsEnumConverter());

        Assert.Equal(expected, JsonSerializer.Deserialize<WideAccess>(json, options));
    }

    [Theory]
    [InlineData("5")]
    [InlineData("true")]
    [InlineData("{}")]
    [InlineData("[5]")]
    [InlineData("[true]")]
    [InlineData("[{\"Name\":\"ReadOnly\"}]")]
    [InlineData("[[\"ReadOnly\"]]")]
    public void Read_ShouldThrowJsonException_WhenTokenIsNotAFlag(string json)
    {
        var options = new JsonSerializerOptions();
        options.Converters.Add(new StringFlagsEnumConverter());

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<WideAccess>(json, options));
        var exception = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Permissions>($"{{\"Access\":{json},\"After\":\"y\"}}", options));
        Assert.StartsWith("$.Access", exception.Path);
    }

    [Fact]
    public void Read_ShouldReadValue_WhenReaderIsNotYetPositioned()
    {
        var options = new JsonSerializerOptions();
        var converter = (JsonConverter<Enum>)new StringFlagsEnumConverter().CreateConverter(typeof(WideAccess), options);
        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes("[\"ReadOnly\",\"TopSecret\"]"));

        Assert.Equal(WideAccess.ReadOnly | WideAccess.TopSecret, converter.Read(ref reader, typeof(WideAccess), options));
        Assert.Equal(JsonTokenType.EndArray, reader.TokenType);
    }

    [Fact]
    public void Read_ShouldReturnZero_WhenArrayHoldsNull()
    {
        var options = new JsonSerializerOptions();
        options.Converters.Add(new StringFlagsEnumConverter());

        Assert.Equal(WideAccess.None, JsonSerializer.Deserialize<WideAccess>("[null]", options)); // the counterpart of Write_ShouldWriteNullArray_WhenValueIsNull
    }

    [Fact]
    public void Read_ShouldRestoreBoundaries_ForAnyUnderlyingType()
    {
        AssertRoundtrip(SByteFlags.High, SByteFlags.Low | SByteFlags.High, (SByteFlags)(-1), (SByteFlags)sbyte.MaxValue);
        AssertRoundtrip(ByteFlags.High, ByteFlags.Low | ByteFlags.High, (ByteFlags)byte.MaxValue);
        AssertRoundtrip(Int16Flags.High, Int16Flags.Low | Int16Flags.High, (Int16Flags)(-1), (Int16Flags)short.MaxValue);
        AssertRoundtrip(UInt16Flags.High, UInt16Flags.Low | UInt16Flags.High, (UInt16Flags)ushort.MaxValue);
        AssertRoundtrip(Int32Flags.High, Int32Flags.Low | Int32Flags.High, (Int32Flags)(-1), (Int32Flags)int.MaxValue);
        AssertRoundtrip(UInt32Flags.High, UInt32Flags.Low | UInt32Flags.High, (UInt32Flags)uint.MaxValue);
        AssertRoundtrip(Int64Flags.High, Int64Flags.Low | Int64Flags.High, (Int64Flags)(-1), (Int64Flags)long.MaxValue);
        AssertRoundtrip(UInt64Flags.High, UInt64Flags.Low | UInt64Flags.High, (UInt64Flags)ulong.MaxValue);
    }

    private void AssertRoundtrip<T>(params T[] values) where T : struct, Enum
    {
        foreach (var policy in new[] { null, JsonNamingPolicy.CamelCase, JsonNamingPolicy.SnakeCaseLower })
        {
            var options = new JsonSerializerOptions() { PropertyNamingPolicy = policy };
            options.Converters.Add(new StringFlagsEnumConverter());

            var json = JsonSerializer.Serialize(values, options);
            TestOutput.WriteLine($"{typeof(T).Name}: {json}");

            Assert.Equal(values, JsonSerializer.Deserialize<T[]>(json, options));
        }
    }

    [Fact]
    public void Read_ShouldPreferExactName_WhenNamesDifferByCaseOnly()
    {
        var options = new JsonSerializerOptions();
        options.Converters.Add(new StringFlagsEnumConverter());

        Assert.Equal(CaseVariants.readonlyaccess, JsonSerializer.Deserialize<CaseVariants>("[\"readonlyaccess\"]", options));
        Assert.Equal(CaseVariants.ReadOnlyAccess, JsonSerializer.Deserialize<CaseVariants>("[\"ReadOnlyAccess\"]", options));
        Assert.Equal(CaseVariants.readonlyaccess, JsonSerializer.Deserialize<CaseVariants>("[\"READONLYACCESS\"]", options));
    }

    [Fact]
    public void Read_ShouldMatchNameOfMember_WhenNamingPolicyMakesNamesCollide()
    {
        var options = new JsonSerializerOptions() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
        options.Converters.Add(new StringFlagsEnumConverter());

        Assert.Equal("[\"read_only\"]", JsonSerializer.Serialize(Ambiguous.ReadOnly, options));
        Assert.Equal("[\"read_only\"]", JsonSerializer.Serialize(Ambiguous.Read_Only, options));
        Assert.Equal(Ambiguous.Read_Only, JsonSerializer.Deserialize<Ambiguous>("[\"read_only\"]", options));
        Assert.Throws<ArgumentException>(() => JsonSerializer.Deserialize<Ambiguous>("[\"top_secret\"]", options));
    }

    [Flags]
    public enum SByteFlags : sbyte { Low = 1, High = sbyte.MinValue }

    [Flags]
    public enum ByteFlags : byte { Low = 1, High = 1 << 7 }

    [Flags]
    public enum Int16Flags : short { Low = 1, High = short.MinValue }

    [Flags]
    public enum UInt16Flags : ushort { Low = 1, High = 1 << 15 }

    [Flags]
    public enum Int32Flags { Low = 1, High = int.MinValue }

    [Flags]
    public enum UInt32Flags : uint { Low = 1, High = 1U << 31 }

    [Flags]
    public enum Int64Flags : long { Low = 1, High = long.MinValue }

    [Flags]
    public enum UInt64Flags : ulong { Low = 1, High = 1UL << 63 }

    [Flags]
    public enum CaseVariants
    {
        readonlyaccess = 1,
        ReadOnlyAccess = 2
    }

    [Flags]
    public enum Ambiguous
    {
        ReadOnly = 1,
        Read_Only = 2,
        TopSecret = 4,
        TopSECRET = 8
    }

    [Flags]
    public enum WideAccess : long
    {
        None = 0,
        ReadOnly = 1,
        TopSecret = 1L << 40
    }

    public class Permissions
    {
        public string Before { get; set; }

        public WideAccess Access { get; set; }

        public WideAccess Scope { get; set; }

        public string After { get; set; }
    }
}
