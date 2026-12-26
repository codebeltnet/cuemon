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
using Cuemon.Configuration;
using Cuemon.Extensions.AspNetCore.Mvc.Formatters.Text.Json;
using Cuemon.Extensions.AspNetCore.Mvc.Formatters.Xml;
using Cuemon.Extensions.Text.Json.Formatters;
using Cuemon.Runtime.Serialization.Formatters;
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

namespace Cuemon.AspNetCore.Mvc.Formatters;
public class StreamFormatterEncodingTest : Test
{
    private const string NonAsciiValue = "bl\u00E5b\u00E6r";

    public StreamFormatterEncodingTest(ITestOutputHelper output) : base(output)
    {
    }

    [Theory]
    [InlineData("application/json", "utf-8", "{\"text\":\"bl\u00E5b\u00E6r\"}")]
    [InlineData("application/json", "utf-16", "{\"text\":\"bl\u00E5b\u00E6r\"}")]
    [InlineData("application/xml", "utf-8", "<?xml version=\"1.0\" encoding=\"utf-8\"?><StreamFormatterEchoMessage><Text>bl\u00E5b\u00E6r</Text></StreamFormatterEchoMessage>")]
    [InlineData("application/xml", "utf-16", "<?xml version=\"1.0\" encoding=\"utf-16\"?><StreamFormatterEchoMessage><Text>bl\u00E5b\u00E6r</Text></StreamFormatterEchoMessage>")]
    [InlineData("application/xml", "utf-16", "<StreamFormatterEchoMessage><Text>bl\u00E5b\u00E6r</Text></StreamFormatterEchoMessage>")]
    [InlineData("application/xml", "utf-16", "<?xml version=\"1.0\"?><StreamFormatterEchoMessage><Text>bl\u00E5b\u00E6r</Text></StreamFormatterEchoMessage>")]
    public async Task Formatters_ShouldHonorEncoding(string mediaType, string charset, string body)
    {
        using (var filter = CreateTestHost())
        {
            var encoding = Encoding.GetEncoding(charset);
            var request = new HttpRequestMessage(HttpMethod.Post, "/stream-formatter-echo")
            {
                Content = new StringContent(body, encoding, mediaType)
            };
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(mediaType));
            request.Headers.AcceptCharset.Add(new StringWithQualityHeaderValue(charset));

            var response = await filter.Host.GetTestClient().SendAsync(request);
            var rawBytes = await response.Content.ReadAsByteArrayAsync();
            var actual = encoding.GetString(rawBytes);

            TestOutput.WriteLine(response.Content.Headers.ContentType?.ToString());
            TestOutput.WriteLine(actual);

            Assert.True(response.IsSuccessStatusCode);
            Assert.Equal(mediaType, response.Content.Headers.ContentType.MediaType);
            Assert.Equal(charset, response.Content.Headers.ContentType.CharSet);
            Assert.Contains(NonAsciiValue, actual);
            Assert.True(ContainsSequence(rawBytes, encoding.GetBytes(NonAsciiValue)));
            Assert.Equal(rawBytes, encoding.GetBytes(actual));

            if (mediaType == "application/xml")
            {
                AssertXmlConsistentAndParseable(rawBytes, actual, charset);
            }
        }
    }

    [Fact]
    public async Task Formatters_ShouldDefaultToUtf8_WhenRequestCharsetAndAcceptCharsetAreMissing()
    {
        using (var filter = CreateTestHost())
        {
            var payload = Encoding.UTF8.GetBytes("{\"text\":\"" + NonAsciiValue + "\"}");
            var content = new ByteArrayContent(payload);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

            var request = new HttpRequestMessage(HttpMethod.Post, "/stream-formatter-echo")
            {
                Content = content
            };
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            var response = await filter.Host.GetTestClient().SendAsync(request);
            var rawBytes = await response.Content.ReadAsByteArrayAsync();
            var actual = Encoding.UTF8.GetString(rawBytes);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("application/json", response.Content.Headers.ContentType.MediaType);
            Assert.Equal("utf-8", response.Content.Headers.ContentType.CharSet);
            Assert.Contains(NonAsciiValue, actual);
            Assert.True(ContainsSequence(rawBytes, Encoding.UTF8.GetBytes(NonAsciiValue)));
        }
    }

    [Theory]
    [InlineData("utf-8", "utf-8")]
    [InlineData("utf-16", "utf-16")]
    [InlineData("utf-16", "utf-16BE")]
    public async Task JsonInputFormatter_ShouldHonorByteOrderMark(string declaredCharset, string wireEncodingName)
    {
        using (var filter = CreateTestHost())
        {
            var wireEncoding = Encoding.GetEncoding(wireEncodingName);
            var preamble = wireEncoding.GetPreamble();
            var bodyBytes = wireEncoding.GetBytes("{\"text\":\"" + NonAsciiValue + "\"}");
            var combined = new byte[preamble.Length + bodyBytes.Length];
            Buffer.BlockCopy(preamble, 0, combined, 0, preamble.Length);
            Buffer.BlockCopy(bodyBytes, 0, combined, preamble.Length, bodyBytes.Length);

            var content = new ByteArrayContent(combined);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = declaredCharset };

            var request = new HttpRequestMessage(HttpMethod.Post, "/stream-formatter-echo")
            {
                Content = content
            };
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Headers.AcceptCharset.Add(new StringWithQualityHeaderValue("utf-8"));

            var response = await filter.Host.GetTestClient().SendAsync(request);
            var rawBytes = await response.Content.ReadAsByteArrayAsync();
            var actual = Encoding.UTF8.GetString(rawBytes);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains(NonAsciiValue, actual);
            Assert.True(ContainsSequence(rawBytes, Encoding.UTF8.GetBytes(NonAsciiValue)));
        }
    }

    [Fact]
    public async Task XmlOutputFormatter_ShouldHonorUtf16_WhenXmlWriterOmitsUtf8Bom()
    {
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddControllers()
                .AddApplicationPart(typeof(StreamFormatterEchoController).Assembly)
                .AddXmlFormatters(o => o.Settings.Writer.Encoding = new UTF8Encoding(false));
        }, app =>
        {
            app.UseRouting();
            app.UseEndpoints(routes => { routes.MapControllers(); });
        }))
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "/stream-formatter-echo/sample");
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
                .AddApplicationPart(typeof(StreamFormatterEchoController).Assembly)
                .AddXmlFormatters(o => o.Settings.Writer.Encoding = configuredWriterEncoding);
        }, app =>
        {
            app.UseRouting();
            app.UseEndpoints(routes => { routes.MapControllers(); });
        }))
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "/stream-formatter-echo/sample");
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
                .AddApplicationPart(typeof(StreamFormatterEchoController).Assembly)
                .AddXmlFormatters(o => o.Settings.Writer.Encoding = writerEncoding);
        }, app =>
        {
            app.UseRouting();
            app.UseEndpoints(routes => { routes.MapControllers(); });
        }))
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "/stream-formatter-echo/sample");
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
    [InlineData("application/json", "iso-8859-1")]
    [InlineData("application/json", "utf-16BE")]
    [InlineData("application/xml", "iso-8859-1")]
    [InlineData("application/xml", "utf-16BE")]
    public async Task Formatters_ShouldHonorAlternativeConfiguredEncoding(string mediaType, string charset)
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
            var body = mediaType == "application/json"
                ? "{\"text\":\"" + NonAsciiValue + "\"}"
                : "<?xml version=\"1.0\" encoding=\"" + alternativeEncoding.WebName + "\"?><StreamFormatterEchoMessage><Text>" + NonAsciiValue + "</Text></StreamFormatterEchoMessage>";
            var content = new ByteArrayContent(alternativeEncoding.GetBytes(body));
            content.Headers.ContentType = new MediaTypeHeaderValue(mediaType) { CharSet = alternativeEncoding.WebName };

            var request = new HttpRequestMessage(HttpMethod.Post, "/stream-formatter-echo")
            {
                Content = content
            };
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(mediaType));
            request.Headers.AcceptCharset.Add(new StringWithQualityHeaderValue(alternativeEncoding.WebName));

            var response = await filter.Host.GetTestClient().SendAsync(request);
            var rawBytes = await response.Content.ReadAsByteArrayAsync();
            var actual = alternativeEncoding.GetString(rawBytes);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(alternativeEncoding.WebName, response.Content.Headers.ContentType.CharSet, ignoreCase: true);
            Assert.Contains(NonAsciiValue, actual);
            Assert.True(ContainsSequence(rawBytes, alternativeEncoding.GetBytes(NonAsciiValue)));

            if (mediaType == "application/xml")
            {
                AssertXmlConsistentAndParseable(rawBytes, actual, alternativeEncoding.WebName);
            }
        }
    }

    [Fact]
    public async Task Formatters_ShouldRejectUnsupportedRequestCharset_AndFallbackUnsupportedAcceptCharset()
    {
        using (var filter = CreateTestHost())
        {
            var client = filter.Host.GetTestClient();

            var unsupportedRequestContent = new ByteArrayContent(Encoding.Latin1.GetBytes("{\"text\":\"" + NonAsciiValue + "\"}"));
            unsupportedRequestContent.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "iso-8859-1" };
            var unsupportedRequest = new HttpRequestMessage(HttpMethod.Post, "/stream-formatter-echo")
            {
                Content = unsupportedRequestContent
            };
            unsupportedRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            var unsupportedRequestResponse = await client.SendAsync(unsupportedRequest);
            Assert.Equal(HttpStatusCode.UnsupportedMediaType, unsupportedRequestResponse.StatusCode);

            var unsupportedAcceptCharsetRequest = new HttpRequestMessage(HttpMethod.Get, "/stream-formatter-echo/sample");
            unsupportedAcceptCharsetRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            unsupportedAcceptCharsetRequest.Headers.AcceptCharset.Add(new StringWithQualityHeaderValue("iso-8859-1"));

            var fallbackResponse = await client.SendAsync(unsupportedAcceptCharsetRequest);
            var rawBytes = await fallbackResponse.Content.ReadAsByteArrayAsync();
            var actual = Encoding.UTF8.GetString(rawBytes);

            Assert.Equal(HttpStatusCode.OK, fallbackResponse.StatusCode);
            Assert.Equal("utf-8", fallbackResponse.Content.Headers.ContentType.CharSet);
            Assert.Contains(NonAsciiValue, actual);
            Assert.True(ContainsSequence(rawBytes, Encoding.UTF8.GetBytes(NonAsciiValue)));
        }
    }

    [Fact]
    public async Task Formatters_ShouldSeparateRequestContentTypeFromResponseNegotiation()
    {
        using (var filter = CreateTestHost())
        {
            var client = filter.Host.GetTestClient();

            var jsonUtf16ToXmlUtf8 = new HttpRequestMessage(HttpMethod.Post, "/stream-formatter-echo")
            {
                Content = new StringContent("{\"text\":\"" + NonAsciiValue + "\"}", Encoding.Unicode, "application/json")
            };
            jsonUtf16ToXmlUtf8.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/xml"));
            jsonUtf16ToXmlUtf8.Headers.AcceptCharset.Add(new StringWithQualityHeaderValue("utf-8"));

            var xmlResponse = await client.SendAsync(jsonUtf16ToXmlUtf8);
            var xmlBytes = await xmlResponse.Content.ReadAsByteArrayAsync();
            var xmlText = Encoding.UTF8.GetString(xmlBytes);

            Assert.Equal(HttpStatusCode.OK, xmlResponse.StatusCode);
            Assert.Equal("application/xml", xmlResponse.Content.Headers.ContentType.MediaType);
            Assert.Equal("utf-8", xmlResponse.Content.Headers.ContentType.CharSet);
            Assert.Contains("<Text>" + NonAsciiValue + "</Text>", xmlText);
            Assert.True(ContainsSequence(xmlBytes, Encoding.UTF8.GetBytes(NonAsciiValue)));
            AssertXmlConsistentAndParseable(xmlBytes, xmlText, "utf-8");

            var xmlUtf8ToJsonUtf16 = new HttpRequestMessage(HttpMethod.Post, "/stream-formatter-echo")
            {
                Content = new StringContent("<?xml version=\"1.0\" encoding=\"utf-8\"?><StreamFormatterEchoMessage><Text>" + NonAsciiValue + "</Text></StreamFormatterEchoMessage>", Encoding.UTF8, "application/xml")
            };
            xmlUtf8ToJsonUtf16.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            xmlUtf8ToJsonUtf16.Headers.AcceptCharset.Add(new StringWithQualityHeaderValue("utf-16"));

            var jsonResponse = await client.SendAsync(xmlUtf8ToJsonUtf16);
            var jsonBytes = await jsonResponse.Content.ReadAsByteArrayAsync();
            var jsonText = Encoding.Unicode.GetString(jsonBytes);

            Assert.Equal(HttpStatusCode.OK, jsonResponse.StatusCode);
            Assert.Equal("application/json", jsonResponse.Content.Headers.ContentType.MediaType);
            Assert.Equal("utf-16", jsonResponse.Content.Headers.ContentType.CharSet);
            Assert.Contains(NonAsciiValue, jsonText);
            Assert.True(ContainsSequence(jsonBytes, Encoding.Unicode.GetBytes(NonAsciiValue)));
        }
    }

    [Theory]
    [InlineData("application/xml;q=0.5, application/json;q=0.9", "application/json")]
    [InlineData("application/json;q=0.5, application/xml;q=0.9", "application/xml")]
    [InlineData("*/*", "application/xml")]
    public async Task Formatters_ShouldNegotiateAcceptMediaTypesAndWildcards(string acceptHeader, string expectedMediaType)
    {
        using (var filter = CreateTestHost())
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "/stream-formatter-echo/sample");
            request.Headers.TryAddWithoutValidation("Accept", acceptHeader);

            var response = await filter.Host.GetTestClient().SendAsync(request);
            var rawBytes = await response.Content.ReadAsByteArrayAsync();
            var actual = Encoding.UTF8.GetString(rawBytes);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(expectedMediaType, response.Content.Headers.ContentType.MediaType);
            Assert.Contains(NonAsciiValue, actual);
        }
    }

    [Fact]
    public async Task Formatters_ShouldRespectReturnHttpNotAcceptable_WhenAcceptMediaTypeIsUnsupported()
    {
        using (var filter = CreateTestHost(options => options.ReturnHttpNotAcceptable = true))
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "/stream-formatter-echo/sample");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/csv"));

            var response = await filter.Host.GetTestClient().SendAsync(request);

            Assert.Equal(HttpStatusCode.NotAcceptable, response.StatusCode);
        }
    }

    [Fact]
    public async Task Formatters_ShouldUseFrameworkDefaults_WhenRequestContentTypeOrAcceptHeaderIsMissing()
    {
        using (var filter = CreateTestHost())
        {
            var client = filter.Host.GetTestClient();

            var missingContentTypeContent = new ByteArrayContent(Encoding.UTF8.GetBytes("{\"text\":\"" + NonAsciiValue + "\"}"));
            var missingContentTypeRequest = new HttpRequestMessage(HttpMethod.Post, "/stream-formatter-echo")
            {
                Content = missingContentTypeContent
            };
            var missingContentTypeResponse = await client.SendAsync(missingContentTypeRequest);
            Assert.Equal(HttpStatusCode.UnsupportedMediaType, missingContentTypeResponse.StatusCode);

            var missingAcceptRequest = new HttpRequestMessage(HttpMethod.Get, "/stream-formatter-echo/sample");
            var missingAcceptResponse = await client.SendAsync(missingAcceptRequest);
            var rawBytes = await missingAcceptResponse.Content.ReadAsByteArrayAsync();
            var actual = Encoding.UTF8.GetString(rawBytes);

            Assert.Equal(HttpStatusCode.OK, missingAcceptResponse.StatusCode);
            Assert.Equal("application/xml", missingAcceptResponse.Content.Headers.ContentType.MediaType);
            Assert.Equal("utf-8", missingAcceptResponse.Content.Headers.ContentType.CharSet);
            Assert.Contains(NonAsciiValue, actual);
            Assert.True(ContainsSequence(rawBytes, Encoding.UTF8.GetBytes(NonAsciiValue)));
            AssertXmlConsistentAndParseable(rawBytes, actual, "utf-8");
        }
    }

    [Fact]
    public async Task ConcreteInputFormatters_ShouldCaptureReadableRequestBodyForHttpRequestEvidence()
    {
        var metadataProvider = new EmptyModelMetadataProvider();

        var jsonContext = new DefaultHttpContext();
        var jsonInput = "{\"text\":\"" + NonAsciiValue + "\"}";
        jsonContext.Request.ContentType = "application/json; charset=utf-16";
        jsonContext.Request.Body = new MemoryStream(Encoding.Unicode.GetBytes(jsonInput));

        var jsonFormatter = new JsonSerializationInputFormatter(new JsonFormatterOptions());
        var jsonFormatterContext = new InputFormatterContext(
            jsonContext,
            string.Empty,
            new ModelStateDictionary(),
            metadataProvider.GetMetadataForType(typeof(StreamFormatterEchoMessage)),
            (stream, encoding) => new StreamReader(stream, encoding));

        var jsonResult = await jsonFormatter.ReadRequestBodyAsync(jsonFormatterContext, Encoding.Unicode);
        Assert.True(jsonResult.IsModelSet);
        Assert.Equal(NonAsciiValue, ((StreamFormatterEchoMessage)jsonResult.Model).Text);
        Assert.Equal(jsonInput, new HttpRequestEvidence(jsonContext.Request).Body);

        var xmlContext = new DefaultHttpContext();
        var xmlInput = "<StreamFormatterEchoMessage><Text>" + NonAsciiValue + "</Text></StreamFormatterEchoMessage>";
        xmlContext.Request.ContentType = "application/xml; charset=utf-16";
        xmlContext.Request.Body = new MemoryStream(Encoding.Unicode.GetBytes(xmlInput));

        var xmlFormatter = new XmlSerializationInputFormatter(new XmlFormatterOptions());
        var xmlFormatterContext = new InputFormatterContext(
            xmlContext,
            string.Empty,
            new ModelStateDictionary(),
            metadataProvider.GetMetadataForType(typeof(StreamFormatterEchoMessage)),
            (stream, encoding) => new StreamReader(stream, encoding));

        var xmlResult = await xmlFormatter.ReadRequestBodyAsync(xmlFormatterContext, Encoding.Unicode);
        Assert.True(xmlResult.IsModelSet);
        Assert.Equal(NonAsciiValue, ((StreamFormatterEchoMessage)xmlResult.Model).Text);
        Assert.Contains(NonAsciiValue, new HttpRequestEvidence(xmlContext.Request).Body);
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

    [Fact]
    public async Task Formatters_ShouldHandleConcurrentRequestsWithDifferentEncodings_WithoutSharedOptionsContamination()
    {
        var configuredXmlEncoding = new UnicodeEncoding(false, false);
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddControllers()
                .AddApplicationPart(typeof(StreamFormatterEchoController).Assembly)
                .AddJsonFormatters()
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

            for (var i = 0; i < 24; i++)
            {
                var mediaType = (i % 2 == 0) ? "application/xml" : "application/json";
                var charset = ((i / 2) % 2 == 0) ? "utf-16" : "utf-8";
                tasks.Add(Task.Run(async () =>
                {
                    var encoding = Encoding.GetEncoding(charset);
                    var request = new HttpRequestMessage(HttpMethod.Get, "/stream-formatter-echo/sample");
                    request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(mediaType));
                    request.Headers.AcceptCharset.Add(new StringWithQualityHeaderValue(charset));

                    var response = await client.SendAsync(request);
                    var rawBytes = await response.Content.ReadAsByteArrayAsync();
                    var actual = encoding.GetString(rawBytes);

                    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                    Assert.Equal(mediaType, response.Content.Headers.ContentType.MediaType);
                    Assert.Equal(charset, response.Content.Headers.ContentType.CharSet);
                    Assert.Contains(NonAsciiValue, actual);
                    Assert.True(ContainsSequence(rawBytes, encoding.GetBytes(NonAsciiValue)));

                    if (mediaType == "application/xml")
                    {
                        AssertXmlConsistentAndParseable(rawBytes, actual, charset);
                    }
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
    public async Task ConcreteOutputFormatters_ShouldRespectDisallowedSynchronousIo_AndInvokeWriterFactory(string charset)
    {
        var encoding = Encoding.GetEncoding(charset);
        var largeMessage = new StreamFormatterEchoMessage() { Text = string.Concat(new string('a', 24000), NonAsciiValue) };

        var jsonContext = new DefaultHttpContext();
        var jsonResponseStream = new AsyncOnlyMemoryStream();
        jsonContext.Response.Body = jsonResponseStream;
        var jsonWriterFactoryInvoked = false;
        var jsonOutputContext = new OutputFormatterWriteContext(
            jsonContext,
            (stream, enc) =>
            {
                jsonWriterFactoryInvoked = true;
                return new HttpResponseStreamWriter(stream, enc);
            },
            typeof(StreamFormatterEchoMessage),
            largeMessage);

        var jsonFormatter = new JsonSerializationOutputFormatter(new JsonFormatterOptions());
        await jsonFormatter.WriteResponseBodyAsync(jsonOutputContext, encoding);

        Assert.True(jsonWriterFactoryInvoked);
        var jsonBytes = jsonResponseStream.ToArray();
        Assert.Contains(NonAsciiValue, encoding.GetString(jsonBytes));
        Assert.True(ContainsSequence(jsonBytes, encoding.GetBytes(NonAsciiValue)));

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
            typeof(StreamFormatterEchoMessage),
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

    [Fact]
    public async Task XmlOutputFormatter_ShouldHonorRfc7303BomRules_AcrossUtf16VariantsAndWriterFactories()
    {
        var dto = new StreamFormatterEchoMessage() { Text = NonAsciiValue };
        var formatter = new XmlSerializationOutputFormatter(new XmlFormatterOptions());

        // 1. Generic utf-16 via HttpResponseStreamWriter -> exactly one FF FE BOM
        var hrswUtf16 = await WriteXmlDirectlyAsync(formatter, dto, "application/xml; charset=utf-16", Encoding.Unicode, (s, e) => new HttpResponseStreamWriter(s, e));
        Assert.Equal(new byte[] { 0xFF, 0xFE, 0x3C, 0x00 }, SlicePrefix(hrswUtf16, 4));
        AssertXmlConsistentAndParseable(hrswUtf16, Encoding.Unicode.GetString(hrswUtf16), "utf-16");

        // 2. Generic utf-16 via StreamWriter -> exactly one FF FE BOM (no duplicate BOM)
        var swUtf16 = await WriteXmlDirectlyAsync(formatter, dto, "application/xml; charset=utf-16", Encoding.Unicode, (s, e) => new StreamWriter(s, e, 1024, leaveOpen: true));
        Assert.Equal(new byte[] { 0xFF, 0xFE, 0x3C, 0x00 }, SlicePrefix(swUtf16, 4));
        AssertXmlConsistentAndParseable(swUtf16, Encoding.Unicode.GetString(swUtf16), "utf-16");

        // 3. Generic utf-16 with BigEndianUnicode -> exactly one FE FF BOM
        var hrswUtf16BeLabelledGeneric = await WriteXmlDirectlyAsync(formatter, dto, "application/xml; charset=utf-16", Encoding.BigEndianUnicode, (s, e) => new HttpResponseStreamWriter(s, e));
        Assert.Equal(new byte[] { 0xFE, 0xFF, 0x00, 0x3C }, SlicePrefix(hrswUtf16BeLabelledGeneric, 4));
        AssertXmlConsistentAndParseable(hrswUtf16BeLabelledGeneric, Encoding.BigEndianUnicode.GetString(hrswUtf16BeLabelledGeneric), "utf-16");

        // 4. Explicit utf-16LE (with Encoding.Unicode whose WebName is "utf-16") via HttpResponseStreamWriter AND StreamWriter -> NO BOM + encoding="utf-16LE"
        var hrswUtf16Le = await WriteXmlDirectlyAsync(formatter, dto, "application/xml; charset=utf-16LE", Encoding.Unicode, (s, e) => new HttpResponseStreamWriter(s, e));
        Assert.Equal(new byte[] { 0x3C, 0x00, 0x3F, 0x00 }, SlicePrefix(hrswUtf16Le, 4));
        AssertXmlConsistentAndParseable(hrswUtf16Le, Encoding.Unicode.GetString(hrswUtf16Le), "utf-16LE");

        var swUtf16Le = await WriteXmlDirectlyAsync(formatter, dto, "application/xml; charset=utf-16LE", Encoding.Unicode, (s, e) => new StreamWriter(s, e, 1024, leaveOpen: true));
        Assert.Equal(new byte[] { 0x3C, 0x00, 0x3F, 0x00 }, SlicePrefix(swUtf16Le, 4));
        AssertXmlConsistentAndParseable(swUtf16Le, Encoding.Unicode.GetString(swUtf16Le), "utf-16LE");

        // 5. Explicit utf-16BE via HttpResponseStreamWriter AND StreamWriter -> NO BOM + encoding="utf-16BE"
        var hrswUtf16Be = await WriteXmlDirectlyAsync(formatter, dto, "application/xml; charset=utf-16BE", Encoding.BigEndianUnicode, (s, e) => new HttpResponseStreamWriter(s, e));
        Assert.Equal(new byte[] { 0x00, 0x3C, 0x00, 0x3F }, SlicePrefix(hrswUtf16Be, 4));
        AssertXmlConsistentAndParseable(hrswUtf16Be, Encoding.BigEndianUnicode.GetString(hrswUtf16Be), "utf-16BE");

        var swUtf16Be = await WriteXmlDirectlyAsync(formatter, dto, "application/xml; charset=utf-16BE", Encoding.BigEndianUnicode, (s, e) => new StreamWriter(s, e, 1024, leaveOpen: true));
        Assert.Equal(new byte[] { 0x00, 0x3C, 0x00, 0x3F }, SlicePrefix(swUtf16Be, 4));
        AssertXmlConsistentAndParseable(swUtf16Be, Encoding.BigEndianUnicode.GetString(swUtf16Be), "utf-16BE");

        // 6. Explicit utf-16LE negotiated end-to-end over HTTP with a custom utf-16LE SupportedEncoding -> NO BOM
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
            var request = new HttpRequestMessage(HttpMethod.Get, "/stream-formatter-echo/sample");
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
                .AddApplicationPart(typeof(StreamFormatterEchoController).Assembly)
                .AddJsonFormatters()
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

    private sealed class CustomFormatterOptions : IParameterObject
    {
    }

    private sealed class CustomUtf16StreamInputFormatter : StreamInputFormatter<CustomUtf16StreamFormatter, CustomFormatterOptions>
    {
        public CustomUtf16StreamInputFormatter(CustomFormatterOptions options) : base(options)
        {
            SupportedMediaTypes.Add(Microsoft.Net.Http.Headers.MediaTypeHeaderValue.Parse("text/plain"));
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
            SupportedMediaTypes.Add(Microsoft.Net.Http.Headers.MediaTypeHeaderValue.Parse("text/plain"));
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

[ApiController]
[Route("stream-formatter-echo")]
public class StreamFormatterEchoController : ControllerBase
{
    [HttpPost]
    public ActionResult<StreamFormatterEchoMessage> Echo([FromBody] StreamFormatterEchoMessage message)
    {
        return Ok(message);
    }

    [HttpGet("sample")]
    public ActionResult<StreamFormatterEchoMessage> Sample()
    {
        return Ok(new StreamFormatterEchoMessage() { Text = "bl\u00E5b\u00E6r" });
    }
}

public class StreamFormatterEchoMessage
{
    public string Text { get; set; }
}
