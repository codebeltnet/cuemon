using System.IO;
using System.Text;
using System.Threading.Tasks;
using Cuemon.AspNetCore.Diagnostics;
using Cuemon.AspNetCore.Mvc.Formatters;
using Cuemon.Extensions.AspNetCore.Xml.Converters;
using Cuemon.Text;
using Cuemon.Xml.Serialization.Formatters;
using Microsoft.AspNetCore.Mvc.Formatters;

namespace Cuemon.Extensions.AspNetCore.Mvc.Formatters.Xml;
/// <summary>
/// This class handles deserialization of XML to objects using <see cref="XmlFormatter"/>.
/// </summary>
public class XmlSerializationInputFormatter : StreamInputFormatter<XmlFormatter, XmlFormatterOptions>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="XmlSerializationInputFormatter" /> class.
    /// </summary>
    /// <param name="options">The <see cref="XmlFormatterOptions"/> which need to be configured.</param>
    public XmlSerializationInputFormatter(XmlFormatterOptions options) : base(options)
    {
        options.Settings.Converters.AddHttpExceptionDescriptorConverter(o => o.SensitivityDetails = options.SensitivityDetails);
        foreach (var mediaType in options.SupportedMediaTypes)
        {
            SupportedMediaTypes.Add(mediaType.ToString());
        }
    }

    /// <summary>
    /// Reads an object from the request body.
    /// </summary>
    /// <param name="context">The <see cref="InputFormatterContext" />.</param>
    /// <param name="encoding">The <see cref="Encoding" /> used to read the request body.</param>
    /// <returns>A <see cref="Task" /> that on completion deserializes the request body.</returns>
    public override async Task<InputFormatterResult> ReadRequestBodyAsync(InputFormatterContext context, Encoding encoding)
    {
        Validator.ThrowIfNull(context);
        var requestBody = new MemoryStream();
        await context.HttpContext.Request.BodyReader.CopyToAsync(requestBody).ConfigureAwait(false);
        requestBody.Position = 0;

        var preparedBody = await PrepareXmlBodyAsync(requestBody, context, encoding).ConfigureAwait(false);
        if (!ReferenceEquals(preparedBody, requestBody))
        {
            await requestBody.DisposeAsync().ConfigureAwait(false);
            requestBody = preparedBody;
        }

        var formatter = new XmlFormatter(Options);
        var deserializedObject = formatter.Deserialize(requestBody, context.ModelType);
        context.HttpContext.Items[HttpRequestEvidence.HttpContextItemsKeyForCapturedRequestBody] = requestBody;
        return await InputFormatterResult.SuccessAsync(deserializedObject).ConfigureAwait(false);
    }

    private static async Task<MemoryStream> PrepareXmlBodyAsync(MemoryStream requestBody, InputFormatterContext context, Encoding encoding)
    {
        if (requestBody.Length == 0) { return requestBody; }

        var hasBom = ByteOrderMark.TryDetectEncoding(requestBody, out var bomEncoding);
        var hasExplicitCharset = HasExplicitCharset(context);
        if (!hasBom && !hasExplicitCharset && (encoding == null || encoding.CodePage == Encoding.UTF8.CodePage))
        {
            return requestBody;
        }

        var sourceEncoding = hasBom ? bomEncoding : encoding;
        if (sourceEncoding == null) { return requestBody; }

        if (hasBom)
        {
            var preambleLength = bomEncoding.GetPreamble().Length;
            if (requestBody.Length >= preambleLength)
            {
                requestBody.Position = preambleLength;
            }
        }

        var strictEncoding = (Encoding)sourceEncoding.Clone();
        strictEncoding.DecoderFallback = DecoderFallback.ExceptionFallback;

        string text;
        try
        {
            using (var reader = new StreamReader(requestBody, strictEncoding, detectEncodingFromByteOrderMarks: false, bufferSize: 1024, leaveOpen: true))
            {
                text = await reader.ReadToEndAsync().ConfigureAwait(false);
            }
        }
        catch (DecoderFallbackException ex)
        {
            throw new InputFormatterException(ex.Message, ex);
        }

        var utf8Preamble = Encoding.UTF8.GetPreamble();
        var utf8Bytes = Encoding.UTF8.GetBytes(text);
        var preparedBytes = new byte[utf8Preamble.Length + utf8Bytes.Length];
        System.Buffer.BlockCopy(utf8Preamble, 0, preparedBytes, 0, utf8Preamble.Length);
        System.Buffer.BlockCopy(utf8Bytes, 0, preparedBytes, utf8Preamble.Length, utf8Bytes.Length);
        return new MemoryStream(preparedBytes, 0, preparedBytes.Length, false, true);
    }

    private static bool HasExplicitCharset(InputFormatterContext context)
    {
        var contentType = context.HttpContext?.Request?.ContentType;
        if (string.IsNullOrEmpty(contentType)) { return false; }
        var mediaType = new MediaType(contentType);
        return mediaType.Charset.HasValue;
    }
}
