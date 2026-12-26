using System.IO;
using System.Text;
using System.Threading.Tasks;
using Cuemon.AspNetCore.Mvc.Formatters;
using Cuemon.Extensions.AspNetCore.Text.Json.Converters;
using Cuemon.Extensions.Text.Json.Formatters;
using Cuemon.IO;
using Microsoft.AspNetCore.Mvc.Formatters;

namespace Cuemon.Extensions.AspNetCore.Mvc.Formatters.Text.Json;
/// <summary>
/// This class handles serialization of objects to JSON using <see cref="JsonFormatter"/>.
/// </summary>
public class JsonSerializationOutputFormatter : StreamOutputFormatter<JsonFormatter, JsonFormatterOptions>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="JsonSerializationOutputFormatter"/> class.
    /// </summary>
    /// <param name="options">The <see cref="JsonFormatterOptions"/> which need to be configured.</param>
    public JsonSerializationOutputFormatter(JsonFormatterOptions options) : base(options)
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
        using (var textWriter = context.WriterFactory(context.HttpContext.Response.Body, selectedEncoding))
        {
            var formatter = new JsonFormatter(Options);
            using (var streamReader = new StreamReader(formatter.Serialize(value), Encoding.UTF8))
            {
                await Decorator.Enclose(streamReader).CopyToAsync(textWriter).ConfigureAwait(false);
            }
            await textWriter.FlushAsync().ConfigureAwait(false);
        }
    }
}
