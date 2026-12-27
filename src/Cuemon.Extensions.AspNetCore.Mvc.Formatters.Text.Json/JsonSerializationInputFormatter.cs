using System.IO;
using System.Text;
using System.Threading.Tasks;
using Cuemon.AspNetCore.Diagnostics;
using Cuemon.AspNetCore.Mvc.Formatters;
using Cuemon.Extensions.AspNetCore.Text.Json.Converters;
using Cuemon.Extensions.Text.Json.Formatters;
using Cuemon.Text;
using Microsoft.AspNetCore.Mvc.Formatters;

namespace Cuemon.Extensions.AspNetCore.Mvc.Formatters.Text.Json;
/// <summary>
/// This class handles deserialization of JSON to objects using <see cref="JsonFormatter"/>.
/// </summary>
public class JsonSerializationInputFormatter : StreamInputFormatter<JsonFormatter, JsonFormatterOptions>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="JsonSerializationInputFormatter" /> class.
    /// </summary>
    /// <param name="options">The <see cref="JsonFormatterOptions"/> which need to be configured.</param>
    public JsonSerializationInputFormatter(JsonFormatterOptions options) : base(options)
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

        var utf8Body = await ToUtf8WithoutBomAsync(requestBody, encoding).ConfigureAwait(false);
        if (!ReferenceEquals(utf8Body, requestBody))
        {
            await requestBody.DisposeAsync().ConfigureAwait(false);
            requestBody = utf8Body;
        }

        var formatter = new JsonFormatter(Options);
        var deserializedObject = formatter.Deserialize(requestBody, context.ModelType);
        context.HttpContext.Items[HttpRequestEvidence.HttpContextItemsKeyForCapturedRequestBody] = requestBody;
        return await InputFormatterResult.SuccessAsync(deserializedObject).ConfigureAwait(false);
    }

    private static async Task<MemoryStream> ToUtf8WithoutBomAsync(MemoryStream requestBody, Encoding encoding)
    {
        if (requestBody.Length == 0) { return requestBody; }
        var hasBom = ByteOrderMark.TryDetectEncoding(requestBody, out var bomEncoding);
        var sourceEncoding = hasBom ? bomEncoding : encoding;
        if (sourceEncoding == null) { return requestBody; }

        if (sourceEncoding.CodePage == Encoding.UTF8.CodePage)
        {
            return hasBom
                ? (MemoryStream)ByteOrderMark.Remove(requestBody, Encoding.UTF8, o => o.LeaveOpen = true)
                : requestBody;
        }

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

        var utf8Bytes = Encoding.UTF8.GetBytes(text);
        return new MemoryStream(utf8Bytes, 0, utf8Bytes.Length, false, true);
    }
}
