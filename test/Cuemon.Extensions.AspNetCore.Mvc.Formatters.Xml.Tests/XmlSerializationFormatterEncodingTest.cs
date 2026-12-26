using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;
using Codebelt.Extensions.Xunit;
using Codebelt.Extensions.Xunit.Hosting.AspNetCore;
using Cuemon.AspNetCore.Diagnostics;
using Cuemon.Xml.Serialization.Formatters;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Formatters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using Xunit;

namespace Cuemon.Extensions.AspNetCore.Mvc.Formatters.Xml;
public class XmlSerializationFormatterEncodingTest : Test
{
    private const string NonAsciiValue = "bl\u00E5b\u00E6r";

    public XmlSerializationFormatterEncodingTest(ITestOutputHelper output) : base(output)
    {
    }

    [Theory]
    [InlineData("utf-8", "<?xml version=\"1.0\" encoding=\"utf-8\"?><XmlFormatterEchoMessage><Text>bl\u00E5b\u00E6r</Text></XmlFormatterEchoMessage>")]
    [InlineData("utf-16", "<?xml version=\"1.0\" encoding=\"utf-16\"?><XmlFormatterEchoMessage><Text>bl\u00E5b\u00E6r</Text></XmlFormatterEchoMessage>")]
    [InlineData("utf-16", "<XmlFormatterEchoMessage><Text>bl\u00E5b\u00E6r</Text></XmlFormatterEchoMessage>")]
    [InlineData("utf-16", "<?xml version=\"1.0\"?><XmlFormatterEchoMessage><Text>bl\u00E5b\u00E6r</Text></XmlFormatterEchoMessage>")]
    public async Task Formatters_ShouldHonorEncoding(string charset, string body)
    {
        using (var filter = CreateTestHost())
        {
            var encoding = Encoding.GetEncoding(charset);
            var request = new HttpRequestMessage(HttpMethod.Post, "/xml-formatter-echo")
            {
                Content = new StringContent(body, encoding, "application/xml")
            };
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/xml"));
            request.Headers.AcceptCharset.Add(new StringWithQualityHeaderValue(charset));

            var response = await filter.Host.GetTestClient().SendAsync(request);
            var rawBytes = await response.Content.ReadAsByteArrayAsync();
            var actual = encoding.GetString(rawBytes);

            Assert.True(response.IsSuccessStatusCode);
            Assert.Equal("application/xml", response.Content.Headers.ContentType.MediaType);
            Assert.Equal(charset, response.Content.Headers.ContentType.CharSet);
            Assert.Contains(NonAsciiValue, actual);
            Assert.True(ContainsSequence(rawBytes, encoding.GetBytes(NonAsciiValue)));
            Assert.Equal(rawBytes, encoding.GetBytes(actual));
            AssertXmlConsistentAndParseable(rawBytes, actual, charset);
        }
    }

    [Fact]
    public async Task XmlOutputFormatter_ShouldHonorUtf16_WhenXmlWriterOmitsUtf8Bom()
    {
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddControllers()
                .AddApplicationPart(typeof(XmlFormatterEchoController).Assembly)
                .AddXmlFormatters(o => o.Settings.Writer.Encoding = new UTF8Encoding(false));
        }, app =>
        {
            app.UseRouting();
            app.UseEndpoints(routes => { routes.MapControllers(); });
        }))
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "/xml-formatter-echo/sample");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/xml"));
            request.Headers.AcceptCharset.Add(new StringWithQualityHeaderValue("utf-16"));

            var response = await filter.Host.GetTestClient().SendAsync(request);
            var rawBytes = await response.Content.ReadAsByteArrayAsync();
            var actual = Encoding.Unicode.GetString(rawBytes);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("application/xml", response.Content.Headers.ContentType.MediaType);
            Assert.Equal("utf-16", response.Content.Headers.ContentType.CharSet);
            Assert.Contains(NonAsciiValue, actual);
            Assert.True(ContainsSequence(rawBytes, Encoding.Unicode.GetBytes(NonAsciiValue)));
            AssertXmlConsistentAndParseable(rawBytes, actual, "utf-16");
        }
    }

    [Theory]
    [InlineData("utf-16")]
    [InlineData("utf-8")]
    public async Task XmlOutputFormatter_ShouldHonorBomlessUtf16WriterEncoding_IndependentlyOfHttpTransportEncoding(string acceptCharset)
    {
        var transportEncoding = Encoding.GetEncoding(acceptCharset);
        var configuredWriterEncoding = new UnicodeEncoding(false, false);
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddControllers()
                .AddApplicationPart(typeof(XmlFormatterEchoController).Assembly)
                .AddXmlFormatters(o => o.Settings.Writer.Encoding = configuredWriterEncoding);
        }, app =>
        {
            app.UseRouting();
            app.UseEndpoints(routes => { routes.MapControllers(); });
        }))
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "/xml-formatter-echo/sample");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/xml"));
            request.Headers.AcceptCharset.Add(new StringWithQualityHeaderValue(acceptCharset));

            var response = await filter.Host.GetTestClient().SendAsync(request);
            var rawBytes = await response.Content.ReadAsByteArrayAsync();
            var actual = transportEncoding.GetString(rawBytes);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("application/xml", response.Content.Headers.ContentType.MediaType);
            Assert.Equal(acceptCharset, response.Content.Headers.ContentType.CharSet);
            Assert.Contains(NonAsciiValue, actual);
            Assert.True(ContainsSequence(rawBytes, transportEncoding.GetBytes(NonAsciiValue)));
            Assert.Equal(rawBytes, transportEncoding.GetBytes(actual));
            AssertXmlConsistentAndParseable(rawBytes, actual, acceptCharset);

            if (acceptCharset == "utf-8")
            {
                Assert.Equal((byte)'<', rawBytes[0]);
            }

            var options = filter.Host.Services.GetRequiredService<IOptions<XmlFormatterOptions>>().Value;
            Assert.Same(configuredWriterEncoding, options.Settings.Writer.Encoding);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task XmlOutputFormatter_ShouldHonorBomlessUtf16BigEndianAndLatin1WriterEncodings(bool useUtf16BigEndian)
    {
        var writerEncoding = useUtf16BigEndian ? (Encoding)new UnicodeEncoding(true, false) : Encoding.Latin1;
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddControllers()
                .AddApplicationPart(typeof(XmlFormatterEchoController).Assembly)
                .AddXmlFormatters(o => o.Settings.Writer.Encoding = writerEncoding);
        }, app =>
        {
            app.UseRouting();
            app.UseEndpoints(routes => { routes.MapControllers(); });
        }))
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "/xml-formatter-echo/sample");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/xml"));
            request.Headers.AcceptCharset.Add(new StringWithQualityHeaderValue("utf-16"));

            var response = await filter.Host.GetTestClient().SendAsync(request);
            var rawBytes = await response.Content.ReadAsByteArrayAsync();
            var actual = Encoding.Unicode.GetString(rawBytes);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("utf-16", response.Content.Headers.ContentType.CharSet);
            Assert.Contains(NonAsciiValue, actual);
            Assert.True(ContainsSequence(rawBytes, Encoding.Unicode.GetBytes(NonAsciiValue)));
            AssertXmlConsistentAndParseable(rawBytes, actual, "utf-16");
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task XmlOutputFormatter_ShouldPreserveUnrepresentableCharactersAsNumericCharacterReferences_WhenEncodingIsLatin1(bool strictFallback)
    {
        var latin1 = strictFallback
            ? Encoding.GetEncoding("iso-8859-1", EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback)
            : Encoding.Latin1;
        var dto = new XmlFormatterEchoMessage() { Text = "\u6F22" };
        var formatter = new XmlSerializationOutputFormatter(new XmlFormatterOptions());

        var rawBytes = await WriteXmlDirectlyAsync(formatter, dto, "application/xml; charset=iso-8859-1", latin1, (s, e) => new HttpResponseStreamWriter(s, e));
        var decoded = latin1.GetString(rawBytes);

        Assert.Contains("&#x6F22;", decoded, StringComparison.OrdinalIgnoreCase);
        AssertXmlConsistentAndParseable(rawBytes, decoded, "iso-8859-1", "\u6F22");
    }

    [Theory]
    [InlineData("iso-8859-1")]
    [InlineData("utf-16BE")]
    public async Task Formatters_ShouldHonorAlternativeConfiguredEncoding(string charset)
    {
        var alternativeEncoding = Encoding.GetEncoding(charset);
        using (var filter = CreateTestHost(options =>
        {
            foreach (var formatter in options.InputFormatters)
            {
                if (formatter is TextInputFormatter textInput)
                {
                    textInput.SupportedEncodings.Add(alternativeEncoding);
                }
            }
            foreach (var formatter in options.OutputFormatters)
            {
                if (formatter is TextOutputFormatter textOutput)
                {
                    textOutput.SupportedEncodings.Add(alternativeEncoding);
                }
            }
        }))
        {
            var body = "<?xml version=\"1.0\" encoding=\"" + alternativeEncoding.WebName + "\"?><XmlFormatterEchoMessage><Text>" + NonAsciiValue + "</Text></XmlFormatterEchoMessage>";
            var content = new ByteArrayContent(alternativeEncoding.GetBytes(body));
            content.Headers.ContentType = new MediaTypeHeaderValue("application/xml") { CharSet = alternativeEncoding.WebName };

            var request = new HttpRequestMessage(HttpMethod.Post, "/xml-formatter-echo")
            {
                Content = content
            };
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/xml"));
            request.Headers.AcceptCharset.Add(new StringWithQualityHeaderValue(alternativeEncoding.WebName));

            var response = await filter.Host.GetTestClient().SendAsync(request);
            var rawBytes = await response.Content.ReadAsByteArrayAsync();
            var actual = alternativeEncoding.GetString(rawBytes);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(alternativeEncoding.WebName, response.Content.Headers.ContentType.CharSet, ignoreCase: true);
            Assert.Contains(NonAsciiValue, actual);
            Assert.True(ContainsSequence(rawBytes, alternativeEncoding.GetBytes(NonAsciiValue)));
            AssertXmlConsistentAndParseable(rawBytes, actual, alternativeEncoding.WebName);
        }
    }

    [Fact]
    public async Task XmlInputFormatter_ShouldHonorConfiguredEncoding_WhenXmlDeclarationIsOmitted()
    {
        var metadataProvider = new EmptyModelMetadataProvider();
        var body = "<XmlFormatterEchoMessage><Text>" + NonAsciiValue + "</Text></XmlFormatterEchoMessage>";

        var latin1Context = new DefaultHttpContext();
        latin1Context.Request.ContentType = "application/xml; charset=iso-8859-1";
        latin1Context.Request.Body = new MemoryStream(Encoding.Latin1.GetBytes(body));

        var formatter = new XmlSerializationInputFormatter(new XmlFormatterOptions());
        var latin1FormatterContext = new InputFormatterContext(
            latin1Context,
            string.Empty,
            new ModelStateDictionary(),
            metadataProvider.GetMetadataForType(typeof(XmlFormatterEchoMessage)),
            (stream, encoding) => new StreamReader(stream, encoding));

        var latin1Result = await formatter.ReadRequestBodyAsync(latin1FormatterContext, Encoding.Latin1);
        Assert.True(latin1Result.IsModelSet);
        Assert.Equal(NonAsciiValue, ((XmlFormatterEchoMessage)latin1Result.Model).Text);

        var bomlessUtf16 = new UnicodeEncoding(false, false);
        var utf16Context = new DefaultHttpContext();
        utf16Context.Request.ContentType = "application/xml; charset=utf-16";
        utf16Context.Request.Body = new MemoryStream(bomlessUtf16.GetBytes(body));

        var utf16FormatterContext = new InputFormatterContext(
            utf16Context,
            string.Empty,
            new ModelStateDictionary(),
            metadataProvider.GetMetadataForType(typeof(XmlFormatterEchoMessage)),
            (stream, encoding) => new StreamReader(stream, encoding));

        var utf16Result = await formatter.ReadRequestBodyAsync(utf16FormatterContext, bomlessUtf16);
        Assert.True(utf16Result.IsModelSet);
        Assert.Equal(NonAsciiValue, ((XmlFormatterEchoMessage)utf16Result.Model).Text);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task XmlInputFormatter_ShouldRejectMalformedUtf16_WithoutSilentReplacement(bool includeDeclaration)
    {
        var metadataProvider = new EmptyModelMetadataProvider();
        var httpContext = new DefaultHttpContext();
        httpContext.Request.ContentType = "application/xml; charset=utf-16";
        httpContext.Request.Body = new MemoryStream(CreateMalformedUtf16XmlPayload(includeBom: false, includeDeclaration: includeDeclaration));

        var formatter = new XmlSerializationInputFormatter(new XmlFormatterOptions());
        var formatterContext = new InputFormatterContext(
            httpContext,
            string.Empty,
            new ModelStateDictionary(),
            metadataProvider.GetMetadataForType(typeof(XmlFormatterEchoMessage)),
            (stream, encoding) => new StreamReader(stream, encoding));

        var exception = await Assert.ThrowsAsync<InputFormatterException>(() => formatter.ReadRequestBodyAsync(formatterContext, Encoding.Unicode));
        Assert.IsType<DecoderFallbackException>(exception.InnerException);
    }

    [Theory]
    [InlineData("utf-16", false, false)]
    [InlineData("utf-16", false, true)]
    [InlineData("utf-16", true, false)]
    [InlineData("utf-16", true, true)]
    [InlineData(null, true, false)]
    [InlineData(null, true, true)]
    public async Task XmlInputFormatter_EndToEnd_ShouldReturnBadRequest_WhenUtf16PayloadIsMalformed(string declaredCharset, bool includeBom, bool includeDeclaration)
    {
        var actionExecuted = false;
        var invalidModelStateObserved = false;
        var modelErrorCount = 0;
        var recordedErrorMessages = new List<string>();

        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddSingleton(new XmlActionExecutionTracker(() => actionExecuted = true));
            services.AddControllers()
                .AddApplicationPart(typeof(XmlFormatterEchoController).Assembly)
                .AddXmlFormatters();
            services.Configure<ApiBehaviorOptions>(options =>
            {
                var defaultFactory = options.InvalidModelStateResponseFactory;
                options.InvalidModelStateResponseFactory = context =>
                {
                    invalidModelStateObserved = !context.ModelState.IsValid;
                    modelErrorCount = context.ModelState.ErrorCount;
                    foreach (var entry in context.ModelState.Values)
                    {
                        foreach (var error in entry.Errors)
                        {
                            if (!string.IsNullOrEmpty(error.ErrorMessage))
                            {
                                recordedErrorMessages.Add(error.ErrorMessage);
                            }
                        }
                    }
                    return defaultFactory(context);
                };
            });
        }, app =>
        {
            app.UseRouting();
            app.UseEndpoints(routes => { routes.MapControllers(); });
        }))
        {
            var payload = CreateMalformedUtf16XmlPayload(includeBom, includeDeclaration);
            var content = new ByteArrayContent(payload);
            content.Headers.ContentType = declaredCharset == null
                ? new MediaTypeHeaderValue("application/xml")
                : new MediaTypeHeaderValue("application/xml") { CharSet = declaredCharset };

            var request = new HttpRequestMessage(HttpMethod.Post, "/xml-formatter-echo")
            {
                Content = content
            };
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/xml"));

            var response = await filter.Host.GetTestClient().SendAsync(request);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.False(actionExecuted);
            Assert.True(invalidModelStateObserved);
            Assert.True(modelErrorCount > 0);
            Assert.Contains(recordedErrorMessages, message => message.Contains("Unable to translate bytes", StringComparison.Ordinal));
        }
    }

    private static byte[] CreateMalformedUtf16XmlPayload(bool includeBom, bool includeDeclaration)
    {
        var prefixText = includeDeclaration
            ? "<?xml version=\"1.0\" encoding=\"utf-16\"?><XmlFormatterEchoMessage><Text>"
            : "<XmlFormatterEchoMessage><Text>";
        var prefix = Encoding.Unicode.GetBytes(prefixText);
        var unpairedSurrogate = new byte[] { 0x00, 0xD8 };
        var suffix = Encoding.Unicode.GetBytes("</Text></XmlFormatterEchoMessage>");
        var bom = includeBom ? Encoding.Unicode.GetPreamble() : Array.Empty<byte>();
        var payload = new byte[bom.Length + prefix.Length + unpairedSurrogate.Length + suffix.Length];
        var offset = 0;
        Buffer.BlockCopy(bom, 0, payload, offset, bom.Length);
        offset += bom.Length;
        Buffer.BlockCopy(prefix, 0, payload, offset, prefix.Length);
        offset += prefix.Length;
        Buffer.BlockCopy(unpairedSurrogate, 0, payload, offset, unpairedSurrogate.Length);
        offset += unpairedSurrogate.Length;
        Buffer.BlockCopy(suffix, 0, payload, offset, suffix.Length);
        return payload;
    }

    [Fact]
    public async Task XmlInputFormatter_ShouldCaptureReadableRequestBodyForHttpRequestEvidence()
    {
        var metadataProvider = new EmptyModelMetadataProvider();
        var xmlContext = new DefaultHttpContext();
        var xmlInput = "<XmlFormatterEchoMessage><Text>" + NonAsciiValue + "</Text></XmlFormatterEchoMessage>";
        xmlContext.Request.ContentType = "application/xml; charset=utf-16";
        xmlContext.Request.Body = new MemoryStream(Encoding.Unicode.GetBytes(xmlInput));

        var xmlFormatter = new XmlSerializationInputFormatter(new XmlFormatterOptions());
        var xmlFormatterContext = new InputFormatterContext(
            xmlContext,
            string.Empty,
            new ModelStateDictionary(),
            metadataProvider.GetMetadataForType(typeof(XmlFormatterEchoMessage)),
            (stream, encoding) => new StreamReader(stream, encoding));

        var xmlResult = await xmlFormatter.ReadRequestBodyAsync(xmlFormatterContext, Encoding.Unicode);
        Assert.True(xmlResult.IsModelSet);
        Assert.Equal(NonAsciiValue, ((XmlFormatterEchoMessage)xmlResult.Model).Text);
        Assert.Contains(NonAsciiValue, new HttpRequestEvidence(xmlContext.Request).Body);
    }

    [Fact]
    public async Task XmlFormatters_ShouldHandleConcurrentRequestsWithDifferentEncodings_WithoutSharedOptionsContamination()
    {
        var configuredXmlEncoding = new UnicodeEncoding(false, false);
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddControllers()
                .AddApplicationPart(typeof(XmlFormatterEchoController).Assembly)
                .AddXmlFormatters(o =>
                {
                    o.Settings.Writer.Encoding = configuredXmlEncoding;
                    o.Settings.Writer.Indent = true;
                });
        }, app =>
        {
            app.UseRouting();
            app.UseEndpoints(routes => { routes.MapControllers(); });
        }))
        {
            var client = filter.Host.GetTestClient();
            var tasks = new List<Task>();

            for (var i = 0; i < 16; i++)
            {
                var charset = (i % 2 == 0) ? "utf-16" : "utf-8";
                tasks.Add(Task.Run(async () =>
                {
                    var encoding = Encoding.GetEncoding(charset);
                    var request = new HttpRequestMessage(HttpMethod.Get, "/xml-formatter-echo/sample");
                    request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/xml"));
                    request.Headers.AcceptCharset.Add(new StringWithQualityHeaderValue(charset));

                    var response = await client.SendAsync(request);
                    var rawBytes = await response.Content.ReadAsByteArrayAsync();
                    var actual = encoding.GetString(rawBytes);

                    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                    Assert.Equal("application/xml", response.Content.Headers.ContentType.MediaType);
                    Assert.Equal(charset, response.Content.Headers.ContentType.CharSet);
                    Assert.Contains(NonAsciiValue, actual);
                    Assert.True(ContainsSequence(rawBytes, encoding.GetBytes(NonAsciiValue)));
                    AssertXmlConsistentAndParseable(rawBytes, actual, charset);
                }));
            }

            await Task.WhenAll(tasks);

            var xmlOptions = filter.Host.Services.GetRequiredService<IOptions<XmlFormatterOptions>>().Value;
            Assert.Same(configuredXmlEncoding, xmlOptions.Settings.Writer.Encoding);
            Assert.True(xmlOptions.Settings.Writer.Indent);
        }
    }

    [Theory]
    [InlineData("utf-8")]
    [InlineData("utf-16")]
    public async Task XmlOutputFormatter_ShouldRespectDisallowedSynchronousIo_AndInvokeWriterFactory(string charset)
    {
        var encoding = Encoding.GetEncoding(charset);
        var largeMessage = new XmlFormatterEchoMessage() { Text = string.Concat(new string('a', 24000), NonAsciiValue) };

        var xmlContext = new DefaultHttpContext();
        var xmlResponseStream = new AsyncOnlyMemoryStream();
        xmlContext.Response.Body = xmlResponseStream;
        var xmlWriterFactoryInvoked = false;
        var xmlOutputContext = new OutputFormatterWriteContext(
            xmlContext,
            (stream, enc) =>
            {
                xmlWriterFactoryInvoked = true;
                return new HttpResponseStreamWriter(stream, enc);
            },
            typeof(XmlFormatterEchoMessage),
            largeMessage);

        var xmlFormatter = new XmlSerializationOutputFormatter(new XmlFormatterOptions());
        await xmlFormatter.WriteResponseBodyAsync(xmlOutputContext, encoding);

        Assert.True(xmlWriterFactoryInvoked);
        var xmlBytes = xmlResponseStream.ToArray();
        var xmlText = encoding.GetString(xmlBytes);
        Assert.Contains(NonAsciiValue, xmlText);
        Assert.True(ContainsSequence(xmlBytes, encoding.GetBytes(NonAsciiValue)));
        AssertXmlConsistentAndParseable(xmlBytes, xmlText, charset, largeMessage.Text);
    }

    [Fact]
    public async Task XmlOutputFormatter_ShouldHonorRfc7303BomRules_AcrossUtf16VariantsAndWriterFactories()
    {
        var dto = new XmlFormatterEchoMessage() { Text = NonAsciiValue };
        var formatter = new XmlSerializationOutputFormatter(new XmlFormatterOptions());

        var hrswUtf16 = await WriteXmlDirectlyAsync(formatter, dto, "application/xml; charset=utf-16", Encoding.Unicode, (s, e) => new HttpResponseStreamWriter(s, e));
        Assert.Equal(new byte[] { 0xFF, 0xFE, 0x3C, 0x00 }, SlicePrefix(hrswUtf16, 4));
        AssertXmlConsistentAndParseable(hrswUtf16, Encoding.Unicode.GetString(hrswUtf16), "utf-16");

        var swUtf16 = await WriteXmlDirectlyAsync(formatter, dto, "application/xml; charset=utf-16", Encoding.Unicode, (s, e) => new StreamWriter(s, e, 1024, leaveOpen: true));
        Assert.Equal(new byte[] { 0xFF, 0xFE, 0x3C, 0x00 }, SlicePrefix(swUtf16, 4));
        AssertXmlConsistentAndParseable(swUtf16, Encoding.Unicode.GetString(swUtf16), "utf-16");

        var hrswUtf16BeLabelledGeneric = await WriteXmlDirectlyAsync(formatter, dto, "application/xml; charset=utf-16", Encoding.BigEndianUnicode, (s, e) => new HttpResponseStreamWriter(s, e));
        Assert.Equal(new byte[] { 0xFE, 0xFF, 0x00, 0x3C }, SlicePrefix(hrswUtf16BeLabelledGeneric, 4));
        AssertXmlConsistentAndParseable(hrswUtf16BeLabelledGeneric, Encoding.BigEndianUnicode.GetString(hrswUtf16BeLabelledGeneric), "utf-16");

        var hrswUtf16Le = await WriteXmlDirectlyAsync(formatter, dto, "application/xml; charset=utf-16LE", Encoding.Unicode, (s, e) => new HttpResponseStreamWriter(s, e));
        Assert.Equal(new byte[] { 0x3C, 0x00, 0x3F, 0x00 }, SlicePrefix(hrswUtf16Le, 4));
        AssertXmlConsistentAndParseable(hrswUtf16Le, Encoding.Unicode.GetString(hrswUtf16Le), "utf-16LE");

        var swUtf16Le = await WriteXmlDirectlyAsync(formatter, dto, "application/xml; charset=utf-16LE", Encoding.Unicode, (s, e) => new StreamWriter(s, e, 1024, leaveOpen: true));
        Assert.Equal(new byte[] { 0x3C, 0x00, 0x3F, 0x00 }, SlicePrefix(swUtf16Le, 4));
        AssertXmlConsistentAndParseable(swUtf16Le, Encoding.Unicode.GetString(swUtf16Le), "utf-16LE");

        var hrswUtf16Be = await WriteXmlDirectlyAsync(formatter, dto, "application/xml; charset=utf-16BE", Encoding.BigEndianUnicode, (s, e) => new HttpResponseStreamWriter(s, e));
        Assert.Equal(new byte[] { 0x00, 0x3C, 0x00, 0x3F }, SlicePrefix(hrswUtf16Be, 4));
        AssertXmlConsistentAndParseable(hrswUtf16Be, Encoding.BigEndianUnicode.GetString(hrswUtf16Be), "utf-16BE");

        var swUtf16Be = await WriteXmlDirectlyAsync(formatter, dto, "application/xml; charset=utf-16BE", Encoding.BigEndianUnicode, (s, e) => new StreamWriter(s, e, 1024, leaveOpen: true));
        Assert.Equal(new byte[] { 0x00, 0x3C, 0x00, 0x3F }, SlicePrefix(swUtf16Be, 4));
        AssertXmlConsistentAndParseable(swUtf16Be, Encoding.BigEndianUnicode.GetString(swUtf16Be), "utf-16BE");

        var utf16LeEncoding = new ExplicitUtf16LittleEndianEncoding();
        using (var filter = CreateTestHost(options =>
        {
            foreach (var outputFormatter in options.OutputFormatters)
            {
                if (outputFormatter is XmlSerializationOutputFormatter xmlOutput)
                {
                    xmlOutput.SupportedEncodings.Add(utf16LeEncoding);
                }
            }
        }))
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "/xml-formatter-echo/sample");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/xml"));
            request.Headers.AcceptCharset.Add(new StringWithQualityHeaderValue("utf-16LE"));

            var response = await filter.Host.GetTestClient().SendAsync(request);
            var rawBytes = await response.Content.ReadAsByteArrayAsync();
            var actual = utf16LeEncoding.GetString(rawBytes);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("utf-16LE", response.Content.Headers.ContentType.CharSet, ignoreCase: true);
            Assert.Equal(new byte[] { 0x3C, 0x00, 0x3F, 0x00 }, SlicePrefix(rawBytes, 4));
            AssertXmlConsistentAndParseable(rawBytes, actual, "utf-16LE");
        }
    }

    private static void AssertXmlConsistentAndParseable(byte[] rawBytes, string decodedText, string expectedCharset, string expectedText = NonAsciiValue)
    {
        AssertXmlWirePrefix(rawBytes, expectedCharset);
        Assert.Contains("encoding=\"" + expectedCharset + "\"", decodedText, StringComparison.OrdinalIgnoreCase);
        using (var reader = XmlReader.Create(new MemoryStream(rawBytes)))
        {
            var document = XDocument.Load(reader);
            Assert.Equal(expectedText, document.Root.Element("Text").Value);
        }
    }

    private static void AssertXmlWirePrefix(byte[] rawBytes, string expectedCharset)
    {
        if (expectedCharset.Equals("utf-16", StringComparison.OrdinalIgnoreCase))
        {
            Assert.True(rawBytes.Length >= 4);
            var isLeBomThenXml = rawBytes[0] == 0xFF && rawBytes[1] == 0xFE && rawBytes[2] == 0x3C && rawBytes[3] == 0x00;
            var isBeBomThenXml = rawBytes[0] == 0xFE && rawBytes[1] == 0xFF && rawBytes[2] == 0x00 && rawBytes[3] == 0x3C;
            Assert.True(isLeBomThenXml || isBeBomThenXml);
        }
        else if (expectedCharset.Equals("utf-16le", StringComparison.OrdinalIgnoreCase))
        {
            Assert.True(rawBytes.Length >= 4);
            Assert.Equal(0x3C, rawBytes[0]);
            Assert.Equal(0x00, rawBytes[1]);
            Assert.Equal(0x3F, rawBytes[2]);
            Assert.Equal(0x00, rawBytes[3]);
        }
        else if (expectedCharset.Equals("utf-16be", StringComparison.OrdinalIgnoreCase))
        {
            Assert.True(rawBytes.Length >= 4);
            Assert.Equal(0x00, rawBytes[0]);
            Assert.Equal(0x3C, rawBytes[1]);
            Assert.Equal(0x00, rawBytes[2]);
            Assert.Equal(0x3F, rawBytes[3]);
        }
        else if (expectedCharset.Equals("utf-8", StringComparison.OrdinalIgnoreCase))
        {
            Assert.True(rawBytes.Length >= 2);
            Assert.Equal(0x3C, rawBytes[0]);
            Assert.Equal(0x3F, rawBytes[1]);
        }
    }

    private static async Task<byte[]> WriteXmlDirectlyAsync(
        XmlSerializationOutputFormatter formatter,
        object value,
        string contentType,
        Encoding selectedEncoding,
        Func<Stream, Encoding, TextWriter> writerFactory)
    {
        var httpContext = new DefaultHttpContext();
        var body = new MemoryStream();
        httpContext.Response.Body = body;
        var outputContext = new OutputFormatterWriteContext(httpContext, writerFactory, value.GetType(), value);
        outputContext.ContentType = new StringSegment(contentType);
        await formatter.WriteResponseBodyAsync(outputContext, selectedEncoding);
        return body.ToArray();
    }

    private static byte[] SlicePrefix(byte[] source, int length)
    {
        var result = new byte[length];
        Buffer.BlockCopy(source, 0, result, 0, length);
        return result;
    }

    private sealed class ExplicitUtf16LittleEndianEncoding : UnicodeEncoding
    {
        public ExplicitUtf16LittleEndianEncoding() : base(false, false)
        {
        }

        public override string WebName
        {
            get { return "utf-16LE"; }
        }
    }

    private static IWebHostTest CreateTestHost(Action<MvcOptions> mvcSetup = null)
    {
        return WebHostTestFactory.Create(services =>
        {
            services.AddControllers()
                .AddApplicationPart(typeof(XmlFormatterEchoController).Assembly)
                .AddXmlFormatters();
            if (mvcSetup != null)
            {
                services.PostConfigure(mvcSetup);
            }
        }, app =>
        {
            app.UseRouting();
            app.UseEndpoints(routes => { routes.MapControllers(); });
        });
    }

    private static bool ContainsSequence(byte[] haystack, byte[] needle)
    {
        if (needle.Length == 0 || needle.Length > haystack.Length) { return false; }
        for (var i = 0; i <= haystack.Length - needle.Length; i++)
        {
            var matched = true;
            for (var j = 0; j < needle.Length; j++)
            {
                if (haystack[i + j] != needle[j])
                {
                    matched = false;
                    break;
                }
            }
            if (matched) { return true; }
        }
        return false;
    }

    private sealed class AsyncOnlyMemoryStream : Stream
    {
        private readonly MemoryStream _inner = new MemoryStream();

        public override bool CanRead { get { return false; } }
        public override bool CanSeek { get { return false; } }
        public override bool CanWrite { get { return true; } }
        public override long Length { get { return _inner.Length; } }
        public override long Position
        {
            get { return _inner.Position; }
            set { throw new NotSupportedException(); }
        }

        public byte[] ToArray()
        {
            return _inner.ToArray();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new InvalidOperationException("Synchronous operations are disallowed.");
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            throw new InvalidOperationException("Synchronous operations are disallowed.");
        }

        public override void WriteByte(byte value)
        {
            throw new InvalidOperationException("Synchronous operations are disallowed.");
        }

        public override void Flush()
        {
            throw new InvalidOperationException("Synchronous operations are disallowed.");
        }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            _inner.Write(buffer.Span);
            return ValueTask.CompletedTask;
        }

        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            _inner.Write(buffer, offset, count);
            return Task.CompletedTask;
        }

        public override Task FlushAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _inner.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}

[ApiController]
[Route("xml-formatter-echo")]
public class XmlFormatterEchoController : ControllerBase
{
    private readonly XmlActionExecutionTracker _tracker;

    public XmlFormatterEchoController(XmlActionExecutionTracker tracker = null)
    {
        _tracker = tracker;
    }

    [HttpPost]
    public ActionResult<XmlFormatterEchoMessage> Echo([FromBody] XmlFormatterEchoMessage message)
    {
        _tracker?.MarkExecuted();
        return Ok(message);
    }

    [HttpGet("sample")]
    public ActionResult<XmlFormatterEchoMessage> Sample()
    {
        return Ok(new XmlFormatterEchoMessage() { Text = "bl\u00E5b\u00E6r" });
    }
}

public sealed class XmlActionExecutionTracker
{
    private readonly Action _onExecuted;

    public XmlActionExecutionTracker(Action onExecuted)
    {
        _onExecuted = onExecuted;
    }

    public void MarkExecuted()
    {
        _onExecuted?.Invoke();
    }
}

public class XmlFormatterEchoMessage
{
    public string Text { get; set; }
}
