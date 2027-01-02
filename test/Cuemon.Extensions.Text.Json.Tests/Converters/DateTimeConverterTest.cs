using System;
using System.Globalization;
using System.Text.Json;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Extensions.Text.Json.Converters;

public class DateTimeConverterTest : Test
{
    public DateTimeConverterTest(ITestOutputHelper output) : base(output)
    {
    }

    [Theory]
    [InlineData("dd/MM/yyyy", "\"03/04/2021\"")]
    [InlineData("yyyyMMdd", "\"20210403\"")]
    [InlineData("dd-MM-yyyy", "\"03-04-2021\"")]
    [InlineData("O", "\"2021-04-03T00:00:00.0000000\"")]
    [InlineData("s", "\"2021-04-03T00:00:00\"")]
    public void Read_ShouldRestoreWhatWasWritten_ForAmbiguousDate(string format, string expectedJson)
    {
        var sut = new JsonSerializerOptions();
        sut.Converters.Add(new DateTimeConverter(format, CultureInfo.InvariantCulture));
        var expected = new DateTime(2021, 4, 3);

        var json = JsonSerializer.Serialize(expected, sut);
        TestOutput.WriteLine(json);

        Assert.Equal(expectedJson, json);
        var actual = JsonSerializer.Deserialize<DateTime>(json, sut);
        Assert.Equal(expected, actual);
        Assert.Equal(DateTimeKind.Unspecified, actual.Kind);
    }

    [Theory]
    [InlineData("dd/MM/yyyy", "\"25/04/2021\"")]
    [InlineData("yyyyMMdd", "\"20210425\"")]
    [InlineData("dd.MM.yyyy", "\"25.04.2021\"")]
    public void Read_ShouldRestoreWhatWasWritten_ForUnambiguousCustomDate(string format, string expectedJson)
    {
        var sut = new JsonSerializerOptions();
        sut.Converters.Add(new DateTimeConverter(format, CultureInfo.InvariantCulture));
        var expected = new DateTime(2021, 4, 25);

        var json = JsonSerializer.Serialize(expected, sut);
        TestOutput.WriteLine(json);

        Assert.Equal(expectedJson, json);
        Assert.Equal(expected, JsonSerializer.Deserialize<DateTime>(json, sut));
    }

    [Theory]
    [InlineData("en-US", "dd/MM/yyyy", 2021, 4, 3, "\"03/04/2021\"")]
    [InlineData("en-US", "dd/MM/yyyy", 2021, 4, 25, "\"25/04/2021\"")]
    [InlineData("fr-FR", "MM/dd/yyyy", 2021, 4, 3, "\"04/03/2021\"")]
    [InlineData("fr-FR", "dd/MM/yyyy", 2026, 6, 16, "\"16/06/2026\"")]
    [InlineData("de-DE", "dd/MM/yyyy", 2021, 4, 3, "\"03.04.2021\"")]
    public void Read_ShouldHonorConfiguredFormat_AcrossCultures(string cultureName, string format, int year, int month, int day, string expectedJson)
    {
        var culture = CultureInfo.GetCultureInfo(cultureName);
        var sut = new JsonSerializerOptions();
        sut.Converters.Add(new DateTimeConverter(format, culture));
        var expected = new DateTime(year, month, day);

        var json = JsonSerializer.Serialize(expected, sut);
        TestOutput.WriteLine($"{cultureName} ({format}): {json}");

        Assert.Equal(expectedJson, json);
        Assert.Equal(expected, JsonSerializer.Deserialize<DateTime>(json, sut));
    }

    [Fact]
    public void Read_ShouldHonorLocalizedMonthNameFormat()
    {
        var culture = CultureInfo.GetCultureInfo("fr-FR");
        var sut = new JsonSerializerOptions();
        sut.Converters.Add(new DateTimeConverter("dd MMM yyyy", culture));
        var expected = new DateTime(2021, 4, 3);

        var json = JsonSerializer.Serialize(expected, sut);
        TestOutput.WriteLine(json);

        Assert.Equal(expected, JsonSerializer.Deserialize<DateTime>(json, sut));
    }

    [Fact]
    public void Read_ShouldUseCurrentCulture_WhenProviderIsNull()
    {
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
            var sut = new JsonSerializerOptions();
            sut.Converters.Add(new DateTimeConverter("dd/MM/yyyy"));
            var expected = new DateTime(2021, 4, 3);

            var json = JsonSerializer.Serialize(expected, sut);
            TestOutput.WriteLine(json);

            Assert.Equal("\"03/04/2021\"", json);
            Assert.Equal(expected, JsonSerializer.Deserialize<DateTime>(json, sut));
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Theory]
    [InlineData(DateTimeKind.Utc)]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public void Read_ShouldPreserveKindAndTickPrecision_ForDefaultRoundtripFormat(DateTimeKind kind)
    {
        var sut = new JsonSerializerOptions();
        sut.Converters.Add(new DateTimeConverter());
        var expected = new DateTime(2021, 4, 3, 10, 20, 30, kind).AddTicks(1234567);

        var json = JsonSerializer.Serialize(expected, sut);
        TestOutput.WriteLine($"{kind}: {json}");

        var actual = JsonSerializer.Deserialize<DateTime>(json, sut);
        Assert.Equal(expected, actual);
        Assert.Equal(expected.Ticks, actual.Ticks);
        Assert.Equal(kind, actual.Kind);
    }

    [Theory]
    [InlineData(DateTimeKind.Utc)]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public void Read_ShouldPreserveKindAndMillisecondPrecision_ForCustomFormatWithKindSpecifier(DateTimeKind kind)
    {
        var sut = new JsonSerializerOptions();
        sut.Converters.Add(new DateTimeConverter("yyyy-MM-ddTHH:mm:ss.fffK", CultureInfo.InvariantCulture));
        var expected = new DateTime(2021, 4, 3, 10, 20, 30, 456, kind);

        var json = JsonSerializer.Serialize(expected, sut);
        TestOutput.WriteLine($"{kind}: {json}");

        var actual = JsonSerializer.Deserialize<DateTime>(json, sut);
        Assert.Equal(expected, actual);
        Assert.Equal(kind, actual.Kind);
    }

    [Theory]
    [InlineData("u")]
    [InlineData("R")]
    [InlineData("r")]
    [InlineData("U")]
    public void Read_ShouldPreserveUtcKind_ForUniversalStandardFormats(string format)
    {
        var sut = new JsonSerializerOptions();
        sut.Converters.Add(new DateTimeConverter(format, CultureInfo.InvariantCulture));
        var expected = new DateTime(2021, 4, 3, 10, 20, 30, DateTimeKind.Utc);

        var json = JsonSerializer.Serialize(expected, sut);
        TestOutput.WriteLine($"{format}: {json}");

        var actual = JsonSerializer.Deserialize<DateTime>(json, sut);
        Assert.Equal(expected, actual);
        Assert.Equal(DateTimeKind.Utc, actual.Kind);
    }

    [Theory]
    [InlineData("R", "\"Sat, 03 apr 2021 10:20:30 GMT\"")]
    [InlineData("r", "\"Sat, 03 apr 2021 10:20:30 gmt\"")]
    [InlineData("u", "\"2021-04-03 10:20:30z\"")]
    public void Read_ShouldPreserveUtcKind_ForCaseVariedUniversalStandardFormats(string format, string json)
    {
        var sut = new JsonSerializerOptions();
        sut.Converters.Add(new DateTimeConverter(format, CultureInfo.InvariantCulture));
        var expected = new DateTime(2021, 4, 3, 10, 20, 30, DateTimeKind.Utc);

        var actual = JsonSerializer.Deserialize<DateTime>(json, sut);
        Assert.Equal(expected, actual);
        Assert.Equal(DateTimeKind.Utc, actual.Kind);
    }

    [Fact]
    public void Read_ShouldFallbackCleanly_WhenParsedDateIsOutsideConfiguredCalendarRange()
    {
        var sut = new JsonSerializerOptions();
        sut.Converters.Add(new DateTimeConverter("dd/MM/yyyy", CultureInfo.GetCultureInfo("ar-SA")));

        var actual = JsonSerializer.Deserialize<DateTime>("\"1800-04-03T10:20:30Z\"", sut);

        Assert.Equal(new DateTime(1800, 4, 3, 10, 20, 30, DateTimeKind.Utc), actual);
        Assert.Equal(DateTimeKind.Utc, actual.Kind);
    }

    [Fact]
    public void Read_ShouldConvertExplicitOffsetToLocalKind_ForCustomOffsetFormat()
    {
        var sut = new JsonSerializerOptions();
        sut.Converters.Add(new DateTimeConverter("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture));

        var actual = JsonSerializer.Deserialize<DateTime>("\"2021-04-03 10:20:30 +02:00\"", sut);

        Assert.Equal(DateTimeKind.Local, actual.Kind);
        Assert.Equal(new DateTime(2021, 4, 3, 8, 20, 30, DateTimeKind.Utc), actual.ToUniversalTime());
    }

    [Fact]
    public void Read_ShouldAcceptFallbackIso8601FormatsAndPreserveKind()
    {
        var sut = new JsonSerializerOptions();
        sut.Converters.Add(new DateTimeConverter("dd/MM/yyyy", CultureInfo.InvariantCulture));

        var utc = JsonSerializer.Deserialize<DateTime>("\"2021-04-03T10:20:30Z\"", sut);
        Assert.Equal(new DateTime(2021, 4, 3, 10, 20, 30, DateTimeKind.Utc), utc);
        Assert.Equal(DateTimeKind.Utc, utc.Kind);

        var utcWithFraction = JsonSerializer.Deserialize<DateTime>("\"2021-04-03T10:20:30.1234567Z\"", sut);
        Assert.Equal(new DateTime(2021, 4, 3, 10, 20, 30, DateTimeKind.Utc).AddTicks(1234567), utcWithFraction);
        Assert.Equal(DateTimeKind.Utc, utcWithFraction.Kind);

        var offset = JsonSerializer.Deserialize<DateTime>("\"2021-04-03T10:20:30+02:00\"", sut);
        Assert.Equal(DateTimeKind.Local, offset.Kind);
        Assert.Equal(new DateTime(2021, 4, 3, 8, 20, 30, DateTimeKind.Utc), offset.ToUniversalTime());

        var unspecified = JsonSerializer.Deserialize<DateTime>("\"2021-04-03T10:20:30\"", sut);
        Assert.Equal(new DateTime(2021, 4, 3, 10, 20, 30, DateTimeKind.Unspecified), unspecified);
        Assert.Equal(DateTimeKind.Unspecified, unspecified.Kind);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Read_ShouldFallbackToTryParse_WhenFormatIsNullOrEmpty(string format)
    {
        var sut = new JsonSerializerOptions();
        sut.Converters.Add(new DateTimeConverter(format, CultureInfo.InvariantCulture));
        var expected = new DateTime(2021, 4, 3, 10, 20, 30, DateTimeKind.Unspecified);

        var json = JsonSerializer.Serialize(expected, sut);
        TestOutput.WriteLine(json);

        Assert.Equal(expected, JsonSerializer.Deserialize<DateTime>(json, sut));
    }

    [Theory]
    [InlineData("\"unknown\"")]
    [InlineData("\"\"")]
    [InlineData("\"   \"")]
    [InlineData("\"32/04/2021\"")]
    public void Read_ShouldThrowJsonExceptionWithFormatInnerException_ForInvalidDateString(string invalidJson)
    {
        var sut = new JsonSerializerOptions();
        sut.Converters.Add(new DateTimeConverter("dd/MM/yyyy", CultureInfo.InvariantCulture));

        var ex = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<DateTime>(invalidJson, sut));
        Assert.IsType<FormatException>(ex.InnerException);
    }

    [Fact]
    public void Read_ShouldThrowJsonException_ForNullDateTime()
    {
        var sut = new JsonSerializerOptions();
        sut.Converters.Add(new DateTimeConverter("dd/MM/yyyy", CultureInfo.InvariantCulture));

        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<DateTime>("null", sut));
    }

    [Theory]
    [InlineData("123")]
    [InlineData("true")]
    [InlineData("{}")]
    public void Read_ShouldThrowJsonExceptionWithInvalidOperationInnerException_ForNonStringTokens(string nonStringJson)
    {
        var sut = new JsonSerializerOptions();
        sut.Converters.Add(new DateTimeConverter("dd/MM/yyyy", CultureInfo.InvariantCulture));

        var ex = Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<DateTime>(nonStringJson, sut));
        Assert.IsType<InvalidOperationException>(ex.InnerException);
    }

    [Fact]
    public void Read_ShouldReturnNull_ForNullableDateTimeWithNullJson()
    {
        var sut = new JsonSerializerOptions();
        sut.Converters.Add(new DateTimeConverter("dd/MM/yyyy", CultureInfo.InvariantCulture));

        var actual = JsonSerializer.Deserialize<DateTime?>("null", sut);

        Assert.Null(actual);
    }
}
