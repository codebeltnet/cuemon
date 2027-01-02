using System;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cuemon.Extensions.Text.Json.Converters;
/// <summary>
/// Provides a <see cref="DateTime"/> converter that can be configured like the Newtonsoft.JSON equivalent.
/// </summary>
/// <seealso cref="JsonConverter{DateTime}" />
public class DateTimeConverter : JsonConverter<DateTime>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DateTimeConverter"/> class.
    /// </summary>
    /// <param name="format">A standard or custom date and time format string.</param>
    /// <param name="provider">An object that supplies culture-specific formatting information.</param>
    public DateTimeConverter(string format = "O", CultureInfo provider = null)
    {
        Format = format;
        Provider = provider;
    }

    private string Format { get; }

    private CultureInfo Provider { get; }

    /// <summary>
    /// Reads and converts the JSON to <see cref="DateTime"/>.
    /// </summary>
    /// <param name="reader">The <see cref="Utf8JsonReader"/> to read from.</param>
    /// <param name="typeToConvert">The <see cref="Type"/> being converted.</param>
    /// <param name="options">The <see cref="JsonSerializerOptions"/> being used.</param>
    /// <returns>The converted value.</returns>
    public override DateTime Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var text = reader.GetString();
        var isDateTime = DateTime.TryParse(text, Provider, DateTimeStyles.RoundtripKind, out var value);
        if (isDateTime && !string.Equals(Format, "U", StringComparison.Ordinal) && MatchesFormat(value, text)) { return value; }
        if (DateTime.TryParseExact(text, Format, Provider, DateTimeStyles.RoundtripKind, out var exactValue)) { return exactValue; } // what was written by this converter takes precedence over other interpretations
        return isDateTime
            ? value
            : reader.GetDateTime(); // official fallback incl. possible thrown exceptions
    }

    private bool MatchesFormat(DateTime value, string text)
    {
        var calendar = DateTimeFormatInfo.GetInstance(Provider).Calendar;
        if (value < calendar.MinSupportedDateTime || value > calendar.MaxSupportedDateTime) { return false; }
        return string.Equals(value.ToString(Format, Provider), text, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Write the value as JSON.
    /// </summary>
    /// <param name="writer">The <see cref="Utf8JsonWriter"/> to write to.</param>
    /// <param name="value">The value to convert.</param>
    /// <param name="options">The <see cref="JsonSerializerOptions"/> being used.</param>
    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(value.ToString(Format, Provider));
    }
}
