using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit;
using Cuemon.AspNetCore.Diagnostics;
using Cuemon.Configuration;
using Cuemon.Runtime.Serialization.Formatters;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Formatters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;
using Xunit;

namespace Cuemon.AspNetCore.Mvc.Formatters;
public class StreamFormatterEncodingTest : Test
{
    private const string NonAsciiValue = "bl\u00E5b\u00E6r";

    public StreamFormatterEncodingTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public async Task CustomGenericStreamFormatters_ShouldPreserveHistoricalBaseClassContract()
    {
        var context = new DefaultHttpContext();
        var inputFormatter = new CustomUtf16StreamInputFormatter(new CustomFormatterOptions());
        var outputFormatter = new CustomUtf16StreamOutputFormatter(new CustomFormatterOptions());
        var metadataProvider = new EmptyModelMetadataProvider();

        context.Request.ContentType = "text/plain; charset=utf-8";
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(NonAsciiValue));

        var inputContext = new InputFormatterContext(
            context,
            string.Empty,
            new ModelStateDictionary(),
            metadataProvider.GetMetadataForType(typeof(string)),
            (stream, encoding) => new StreamReader(stream, encoding));

        var inputResult = await inputFormatter.ReadRequestBodyAsync(inputContext, Encoding.UTF8);
        Assert.True(inputResult.IsModelSet);
        Assert.Equal(NonAsciiValue, inputResult.Model);
        Assert.Equal(NonAsciiValue, new HttpRequestEvidence(context.Request).Body);

        var responseStream = new MemoryStream();
        context.Response.Body = responseStream;
        var outputContext = new OutputFormatterWriteContext(
            context,
            (stream, encoding) => new HttpResponseStreamWriter(stream, encoding),
            typeof(string),
            NonAsciiValue);
        outputContext.ContentType = new StringSegment("text/plain");

        await outputFormatter.WriteResponseBodyAsync(outputContext, Encoding.Unicode);

        var rawBytes = responseStream.ToArray();
        Assert.Equal(NonAsciiValue, Encoding.Unicode.GetString(rawBytes));
        Assert.Equal(Encoding.Unicode.GetBytes(NonAsciiValue), rawBytes);
    }

    private sealed class CustomFormatterOptions : IParameterObject
    {
    }

    private sealed class CustomUtf16StreamInputFormatter : StreamInputFormatter<CustomUtf16StreamFormatter, CustomFormatterOptions>
    {
        public CustomUtf16StreamInputFormatter(CustomFormatterOptions options) : base(options)
        {
            SupportedMediaTypes.Add(MediaTypeHeaderValue.Parse("text/plain"));
        }

        protected override bool CanReadType(Type type)
        {
            return type == typeof(string);
        }
    }

    private sealed class CustomUtf16StreamOutputFormatter : StreamOutputFormatter<CustomUtf16StreamFormatter, CustomFormatterOptions>
    {
        public CustomUtf16StreamOutputFormatter(CustomFormatterOptions options) : base(options)
        {
            SupportedMediaTypes.Add(MediaTypeHeaderValue.Parse("text/plain"));
        }

        protected override bool CanWriteType(Type type)
        {
            return type == typeof(string);
        }
    }

    private sealed class CustomUtf16StreamFormatter : StreamFormatter<CustomFormatterOptions>
    {
        public CustomUtf16StreamFormatter(CustomFormatterOptions options) : base(options)
        {
        }

        public override object Deserialize(Stream value, Type objectType)
        {
            value.Position = 0;
            using (var reader = new StreamReader(value, Encoding.UTF8, true, 1024, true))
            {
                return reader.ReadToEnd();
            }
        }

        public override Stream Serialize(object source, Type objectType)
        {
            return new MemoryStream(new UnicodeEncoding(false, false).GetBytes(source?.ToString() ?? string.Empty));
        }
    }
}
