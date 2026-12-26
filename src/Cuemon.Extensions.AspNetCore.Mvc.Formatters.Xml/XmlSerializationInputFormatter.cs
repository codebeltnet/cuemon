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

        var preparedBody = EnsureEncodingPreamble(requestBody, encoding);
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

    private static MemoryStream EnsureEncodingPreamble(MemoryStream requestBody, Encoding encoding)
    {
        if (requestBody.Length == 0 || encoding == null || encoding.CodePage == Encoding.UTF8.CodePage) { return requestBody; }
        if (ByteOrderMark.TryDetectEncoding(requestBody, out _)) { return requestBody; }

        var preamble = encoding.GetPreamble();
        if (preamble.Length == 0) { return requestBody; }

        var prefixed = new MemoryStream(checked((int)(preamble.Length + requestBody.Length)));
        prefixed.Write(preamble, 0, preamble.Length);
        requestBody.CopyTo(prefixed);
        prefixed.Position = 0;
        return prefixed;
    }
}
