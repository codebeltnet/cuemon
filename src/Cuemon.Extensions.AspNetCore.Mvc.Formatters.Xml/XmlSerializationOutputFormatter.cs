using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Xml;
using Cuemon.AspNetCore.Mvc.Formatters;
using Cuemon.Extensions.AspNetCore.Xml.Converters;
using Cuemon.Xml.Serialization.Formatters;
using Microsoft.AspNetCore.Mvc.Formatters;

namespace Cuemon.Extensions.AspNetCore.Mvc.Formatters.Xml;
/// <summary>
/// This class handles serialization of objects to XML using <see cref="XmlFormatter"/>.
/// </summary>
public class XmlSerializationOutputFormatter : StreamOutputFormatter<XmlFormatter, XmlFormatterOptions>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="XmlSerializationOutputFormatter"/> class.
    /// </summary>
    /// <param name="options">The <see cref="XmlFormatterOptions"/> which need to be configured.</param>
    public XmlSerializationOutputFormatter(XmlFormatterOptions options) : base(options)
    {
        options.Settings.Converters.AddHttpExceptionDescriptorConverter(o => o.SensitivityDetails = options.SensitivityDetails);
        foreach (var mediaType in options.SupportedMediaTypes)
        {
            SupportedMediaTypes.Add(mediaType.ToString());
        }
    }

    /// <summary>
    /// Writes the response body as an asynchronous operation.
    /// </summary>
    /// <param name="context">The formatter context associated with the call.</param>
    /// <param name="selectedEncoding">The <see cref="Encoding" /> that should be used to write the response.</param>
    /// <returns>A <see cref="Task" /> which can write the response body.</returns>
    public override async Task WriteResponseBodyAsync(OutputFormatterWriteContext context, Encoding selectedEncoding)
    {
        Validator.ThrowIfNull(context);
        Validator.ThrowIfNull(selectedEncoding);
        var value = context.Object;
        if (value == null) { return; }

        var charset = ResolveNegotiatedCharset(context, selectedEncoding);
        var isUtf16 = selectedEncoding.CodePage == Encoding.Unicode.CodePage || selectedEncoding.CodePage == Encoding.BigEndianUnicode.CodePage;
        var requiresUtf16Bom = isUtf16 && charset.Equals("utf-16", StringComparison.OrdinalIgnoreCase);
        var forbidsUtf16Bom = isUtf16 && (charset.Equals("utf-16le", StringComparison.OrdinalIgnoreCase) || charset.Equals("utf-16be", StringComparison.OrdinalIgnoreCase));
        var writerEncoding = forbidsUtf16Bom && selectedEncoding.GetPreamble().Length > 0
            ? new UnicodeEncoding(selectedEncoding.CodePage == Encoding.BigEndianUnicode.CodePage, false)
            : selectedEncoding;

        var xmlEncoding = isUtf16 && !charset.Equals(selectedEncoding.WebName, StringComparison.OrdinalIgnoreCase)
            ? new NamedUnicodeEncoding(selectedEncoding.CodePage == Encoding.BigEndianUnicode.CodePage, charset)
            : selectedEncoding;

        var formatter = new XmlFormatter(Options);
        var writerSettings = Options.Settings.Writer?.Clone() ?? new XmlWriterSettings();
        writerSettings.Encoding = xmlEncoding;
        writerSettings.CloseOutput = false;
        writerSettings.Async = false;

        string xmlText;
        using (var buffer = new MemoryStream())
        {
            using (var xmlWriter = XmlWriter.Create(buffer, writerSettings))
            {
                formatter.SerializeToWriter(xmlWriter, value, value.GetType());
                xmlWriter.Flush();
            }

            var preamble = xmlEncoding.GetPreamble();
            var rawBuffer = buffer.GetBuffer();
            var rawLength = (int)buffer.Length;
            var offset = StartsWithPreamble(rawBuffer, rawLength, preamble) ? preamble.Length : 0;
            xmlText = xmlEncoding.GetString(rawBuffer, offset, rawLength - offset);
        }

        using (var textWriter = context.WriterFactory(context.HttpContext.Response.Body, writerEncoding))
        {
            if (requiresUtf16Bom && !WriterEmitsPreamble(textWriter))
            {
                await textWriter.WriteAsync('\uFEFF').ConfigureAwait(false);
            }
            await textWriter.WriteAsync(xmlText.AsMemory(), context.HttpContext.RequestAborted).ConfigureAwait(false);
            await textWriter.FlushAsync().ConfigureAwait(false);
        }
    }

    private static string ResolveNegotiatedCharset(OutputFormatterWriteContext context, Encoding selectedEncoding)
    {
        if (context.ContentType.HasValue)
        {
            var mediaType = new MediaType(context.ContentType);
            if (mediaType.Charset.HasValue)
            {
                return mediaType.Charset.Value;
            }
        }

        var responseContentType = context.HttpContext?.Response?.ContentType;
        if (!string.IsNullOrEmpty(responseContentType))
        {
            var mediaType = new MediaType(responseContentType);
            if (mediaType.Charset.HasValue)
            {
                return mediaType.Charset.Value;
            }
        }

        return selectedEncoding.WebName;
    }

    private static bool StartsWithPreamble(byte[] buffer, int length, byte[] preamble)
    {
        if (preamble.Length == 0 || length < preamble.Length) { return false; }
        for (var i = 0; i < preamble.Length; i++)
        {
            if (buffer[i] != preamble[i]) { return false; }
        }
        return true;
    }

    private static bool WriterEmitsPreamble(TextWriter textWriter)
    {
        return textWriter is StreamWriter && textWriter.Encoding.GetPreamble().Length > 0;
    }

    private sealed class NamedUnicodeEncoding : UnicodeEncoding
    {
        public NamedUnicodeEncoding(bool bigEndian, string webName) : base(bigEndian, false)
        {
            WebName = webName;
        }

        public override string WebName { get; }
    }
}
