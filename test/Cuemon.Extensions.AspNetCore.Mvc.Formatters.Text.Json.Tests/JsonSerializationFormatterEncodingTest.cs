using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit;
using Codebelt.Extensions.Xunit.Hosting.AspNetCore;
using Cuemon.AspNetCore.Diagnostics;
using Cuemon.Extensions.Text.Json.Formatters;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Formatters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Cuemon.Extensions.AspNetCore.Mvc.Formatters.Text.Json;
public class JsonSerializationFormatterEncodingTest : Test
{
    private const string NonAsciiValue = "bl\u00E5b\u00E6r";

    public JsonSerializationFormatterEncodingTest(ITestOutputHelper output) : base(output)
    {
    }

    [Theory]
    [InlineData("utf-8")]
    [InlineData("utf-16")]
    public async Task Formatters_ShouldHonorEncoding(string charset)
    {
        using (var filter = CreateTestHost())
        {
            var encoding = Encoding.GetEncoding(charset);
            var request = new HttpRequestMessage(HttpMethod.Post, "/json-formatter-echo")
            {
                Content = new StringContent("{\"text\":\"" + NonAsciiValue + "\"}", encoding, "application/json")
            };
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Headers.AcceptCharset.Add(new StringWithQualityHeaderValue(charset));

            var response = await filter.Host.GetTestClient().SendAsync(request);
            var rawBytes = await response.Content.ReadAsByteArrayAsync();
            var actual = encoding.GetString(rawBytes);

            Assert.True(response.IsSuccessStatusCode);
            Assert.Equal("application/json", response.Content.Headers.ContentType.MediaType);
            Assert.Equal(charset, response.Content.Headers.ContentType.CharSet);
            Assert.Contains(NonAsciiValue, actual);
            Assert.True(ContainsSequence(rawBytes, encoding.GetBytes(NonAsciiValue)));
            Assert.Equal(rawBytes, encoding.GetBytes(actual));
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

            var request = new HttpRequestMessage(HttpMethod.Post, "/json-formatter-echo")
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
    [InlineData(null, "utf-8")]
    [InlineData(null, "utf-16")]
    [InlineData(null, "utf-16BE")]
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
            content.Headers.ContentType = declaredCharset == null
                ? new MediaTypeHeaderValue("application/json")
                : new MediaTypeHeaderValue("application/json") { CharSet = declaredCharset };

            var request = new HttpRequestMessage(HttpMethod.Post, "/json-formatter-echo")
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task JsonInputFormatter_ShouldRejectMalformedUtf16_WithoutSilentReplacement(bool includeBom)
    {
        var metadataProvider = new EmptyModelMetadataProvider();
        var httpContext = new DefaultHttpContext();
        httpContext.Request.ContentType = "application/json; charset=utf-16";
        httpContext.Request.Body = new MemoryStream(CreateMalformedUtf16JsonPayload(includeBom));

        var formatter = new JsonSerializationInputFormatter(new JsonFormatterOptions());
        var formatterContext = new InputFormatterContext(
            httpContext,
            string.Empty,
            new ModelStateDictionary(),
            metadataProvider.GetMetadataForType(typeof(JsonFormatterEchoMessage)),
            (stream, encoding) => new StreamReader(stream, encoding));

        var exception = await Assert.ThrowsAsync<InputFormatterException>(() => formatter.ReadRequestBodyAsync(formatterContext, Encoding.Unicode));
        Assert.IsType<DecoderFallbackException>(exception.InnerException);
    }

    [Theory]
    [InlineData("utf-16", false)]
    [InlineData("utf-16", true)]
    [InlineData(null, true)]
    public async Task JsonInputFormatter_EndToEnd_ShouldReturnBadRequest_WhenUtf16PayloadIsMalformed(string declaredCharset, bool includeBom)
    {
        var actionExecuted = false;
        var invalidModelStateObserved = false;
        var modelErrorCount = 0;
        var recordedErrorMessages = new List<string>();

        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddSingleton(new ActionExecutionTracker(() => actionExecuted = true));
            services.AddControllers()
                .AddApplicationPart(typeof(JsonFormatterEchoController).Assembly)
                .AddJsonFormatters();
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
            var payload = CreateMalformedUtf16JsonPayload(includeBom);
            var content = new ByteArrayContent(payload);
            content.Headers.ContentType = declaredCharset == null
                ? new MediaTypeHeaderValue("application/json")
                : new MediaTypeHeaderValue("application/json") { CharSet = declaredCharset };

            var request = new HttpRequestMessage(HttpMethod.Post, "/json-formatter-echo")
            {
                Content = content
            };
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            var response = await filter.Host.GetTestClient().SendAsync(request);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.False(actionExecuted);
            Assert.True(invalidModelStateObserved);
            Assert.True(modelErrorCount > 0);
            Assert.Contains(recordedErrorMessages, message => message.Contains("Unable to translate bytes", StringComparison.Ordinal));
        }
    }

    private static byte[] CreateMalformedUtf16JsonPayload(bool includeBom)
    {
        var prefix = Encoding.Unicode.GetBytes("{\"text\":\"");
        var suffix = Encoding.Unicode.GetBytes("\"}");
        var unpairedSurrogate = new byte[] { 0x00, 0xD8 };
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
            var body = "{\"text\":\"" + NonAsciiValue + "\"}";
            var content = new ByteArrayContent(alternativeEncoding.GetBytes(body));
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = alternativeEncoding.WebName };

            var request = new HttpRequestMessage(HttpMethod.Post, "/json-formatter-echo")
            {
                Content = content
            };
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Headers.AcceptCharset.Add(new StringWithQualityHeaderValue(alternativeEncoding.WebName));

            var response = await filter.Host.GetTestClient().SendAsync(request);
            var rawBytes = await response.Content.ReadAsByteArrayAsync();
            var actual = alternativeEncoding.GetString(rawBytes);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(alternativeEncoding.WebName, response.Content.Headers.ContentType.CharSet, ignoreCase: true);
            Assert.Contains(NonAsciiValue, actual);
            Assert.True(ContainsSequence(rawBytes, alternativeEncoding.GetBytes(NonAsciiValue)));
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
            var unsupportedRequest = new HttpRequestMessage(HttpMethod.Post, "/json-formatter-echo")
            {
                Content = unsupportedRequestContent
            };
            unsupportedRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            var unsupportedRequestResponse = await client.SendAsync(unsupportedRequest);
            Assert.Equal(HttpStatusCode.UnsupportedMediaType, unsupportedRequestResponse.StatusCode);

            var unsupportedAcceptCharsetRequest = new HttpRequestMessage(HttpMethod.Get, "/json-formatter-echo/sample");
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
    public async Task Formatters_ShouldRespectReturnHttpNotAcceptable_WhenAcceptMediaTypeIsUnsupported()
    {
        using (var filter = CreateTestHost(options => options.ReturnHttpNotAcceptable = true))
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "/json-formatter-echo/sample");
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/csv"));

            var response = await filter.Host.GetTestClient().SendAsync(request);

            Assert.Equal(HttpStatusCode.NotAcceptable, response.StatusCode);
        }
    }

    [Fact]
    public async Task JsonInputFormatter_ShouldCaptureReadableRequestBodyForHttpRequestEvidence()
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
            metadataProvider.GetMetadataForType(typeof(JsonFormatterEchoMessage)),
            (stream, encoding) => new StreamReader(stream, encoding));

        var jsonResult = await jsonFormatter.ReadRequestBodyAsync(jsonFormatterContext, Encoding.Unicode);
        Assert.True(jsonResult.IsModelSet);
        Assert.Equal(NonAsciiValue, ((JsonFormatterEchoMessage)jsonResult.Model).Text);
        Assert.Equal(jsonInput, new HttpRequestEvidence(jsonContext.Request).Body);
    }

    [Fact]
    public async Task JsonFormatters_ShouldHandleConcurrentRequestsWithDifferentEncodings()
    {
        using (var filter = CreateTestHost())
        {
            var client = filter.Host.GetTestClient();
            var tasks = new List<Task>();

            for (var i = 0; i < 16; i++)
            {
                var charset = (i % 2 == 0) ? "utf-16" : "utf-8";
                tasks.Add(Task.Run(async () =>
                {
                    var encoding = Encoding.GetEncoding(charset);
                    var request = new HttpRequestMessage(HttpMethod.Get, "/json-formatter-echo/sample");
                    request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                    request.Headers.AcceptCharset.Add(new StringWithQualityHeaderValue(charset));

                    var response = await client.SendAsync(request);
                    var rawBytes = await response.Content.ReadAsByteArrayAsync();
                    var actual = encoding.GetString(rawBytes);

                    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                    Assert.Equal("application/json", response.Content.Headers.ContentType.MediaType);
                    Assert.Equal(charset, response.Content.Headers.ContentType.CharSet);
                    Assert.Contains(NonAsciiValue, actual);
                    Assert.True(ContainsSequence(rawBytes, encoding.GetBytes(NonAsciiValue)));
                }));
            }

            await Task.WhenAll(tasks);
        }
    }

    [Theory]
    [InlineData("utf-8")]
    [InlineData("utf-16")]
    public async Task JsonOutputFormatter_ShouldRespectDisallowedSynchronousIo_AndInvokeWriterFactory(string charset)
    {
        var encoding = Encoding.GetEncoding(charset);
        var largeMessage = new JsonFormatterEchoMessage() { Text = string.Concat(new string('a', 24000), NonAsciiValue) };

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
            typeof(JsonFormatterEchoMessage),
            largeMessage);

        var jsonFormatter = new JsonSerializationOutputFormatter(new JsonFormatterOptions());
        await jsonFormatter.WriteResponseBodyAsync(jsonOutputContext, encoding);

        Assert.True(jsonWriterFactoryInvoked);
        var jsonBytes = jsonResponseStream.ToArray();
        Assert.Contains(NonAsciiValue, encoding.GetString(jsonBytes));
        Assert.True(ContainsSequence(jsonBytes, encoding.GetBytes(NonAsciiValue)));
    }

    private static IWebHostTest CreateTestHost(Action<MvcOptions> mvcSetup = null)
    {
        return WebHostTestFactory.Create(services =>
        {
            services.AddControllers()
                .AddApplicationPart(typeof(JsonFormatterEchoController).Assembly)
                .AddJsonFormatters();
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
[Route("json-formatter-echo")]
public class JsonFormatterEchoController : ControllerBase
{
    private readonly ActionExecutionTracker _tracker;

    public JsonFormatterEchoController(ActionExecutionTracker tracker = null)
    {
        _tracker = tracker;
    }

    [HttpPost]
    public ActionResult<JsonFormatterEchoMessage> Echo([FromBody] JsonFormatterEchoMessage message)
    {
        _tracker?.MarkExecuted();
        return Ok(message);
    }

    [HttpGet("sample")]
    public ActionResult<JsonFormatterEchoMessage> Sample()
    {
        return Ok(new JsonFormatterEchoMessage() { Text = "bl\u00E5b\u00E6r" });
    }
}

public sealed class ActionExecutionTracker
{
    private readonly Action _onExecuted;

    public ActionExecutionTracker(Action onExecuted)
    {
        _onExecuted = onExecuted;
    }

    public void MarkExecuted()
    {
        _onExecuted?.Invoke();
    }
}

public class JsonFormatterEchoMessage
{
    public string Text { get; set; }
}
