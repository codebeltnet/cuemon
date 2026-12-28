using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit;
using Cuemon.Net.Http;
using Xunit;

namespace Cuemon.Net.Http;
/// <summary>
/// Tests for the <see cref="HttpWatcher"/> class.
/// </summary>
public class HttpWatcherTest : Test
{
    public HttpWatcherTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public async Task HttpWatcher_ShouldReactToChecksumEntityTagAndLastModifiedChanges()
    {
        var bodyHandler = new SequenceHttpMessageHandler(_ => ResponseWithBody("first"), _ => ResponseWithBody("second"));
        var bodyWatcher = new TestHttpWatcher(new Uri("https://example.com/body"), o =>
        {
            o.ReadResponseBody = true;
            o.ClientFactory = () => new HttpClient(bodyHandler, false);
            o.DueTime = Timeout.InfiniteTimeSpan;
            o.Period = Timeout.InfiniteTimeSpan;
        });
        var bodyChanges = 0;
        bodyWatcher.Changed += (_, _) => bodyChanges++;

        await bodyWatcher.SignalAsync();
        await bodyWatcher.SignalAsync();

        Assert.NotNull(bodyWatcher.Checksum);
        Assert.Equal(1, bodyChanges);
        Assert.All(bodyHandler.Requests, request => Assert.True(request.Headers.Contains("Listener-Object")));

        var etagHandler = new SequenceHttpMessageHandler(_ => ResponseWithHeaders("\"v1\"", null), _ => ResponseWithHeaders("\"v2\"", null));
        var etagWatcher = new TestHttpWatcher(new Uri("https://example.com/etag"), o =>
        {
            o.ClientFactory = () => new HttpClient(etagHandler, false);
            o.DueTime = Timeout.InfiniteTimeSpan;
            o.Period = Timeout.InfiniteTimeSpan;
        });
        var etagChanges = 0;
        etagWatcher.Changed += (_, _) => etagChanges++;

        await etagWatcher.SignalAsync();
        await etagWatcher.SignalAsync();

        Assert.Equal(1, etagChanges);

        var expectedUtc = DateTimeOffset.UtcNow.AddMinutes(-5);
        var lastModifiedHandler = new SequenceHttpMessageHandler(_ => ResponseWithHeaders(null, expectedUtc));
        var lastModifiedWatcher = new TestHttpWatcher(new Uri("https://example.com/head"), o =>
        {
            o.ClientFactory = () => new HttpClient(lastModifiedHandler, false);
            o.DueTime = Timeout.InfiniteTimeSpan;
            o.Period = Timeout.InfiniteTimeSpan;
        });
        var lastModifiedChanges = 0;
        lastModifiedWatcher.Changed += (_, _) => lastModifiedChanges++;

        await lastModifiedWatcher.SignalAsync();

        Assert.Equal(0, lastModifiedChanges); // the first response is a baseline
        Assert.Equal(expectedUtc.UtcDateTime, lastModifiedWatcher.UtcLastModified);

        var invalidHandler = new SequenceHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(System.Array.Empty<byte>()) });
        var invalidWatcher = new TestHttpWatcher(new Uri("https://example.com/invalid"), o =>
        {
            o.ClientFactory = () => new HttpClient(invalidHandler, false);
            o.DueTime = Timeout.InfiniteTimeSpan;
            o.Period = Timeout.InfiniteTimeSpan;
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() => invalidWatcher.SignalAsync());
        Assert.Throws<ArgumentNullException>(() => new HttpWatcher(null));
    }

    [Theory] // a response is "minute/entity tag", where "-" is a missing header; expected is the accumulated number of changes
    [InlineData("1/-  1/-  2/-  2/-  1/-", "0 0 1 1 2")] // earlier is also a change, e.g. a restored resource
    [InlineData("-/a  -/a  -/b  -/b  -/a", "0 0 1 1 2")]
    [InlineData("1/a  1/a  2/b  2/b", "0 0 1 1")]
    [InlineData("1/a  2/a  2/a", "0 1 1")]
    [InlineData("1/a  1/b  1/b", "0 1 1")] // changed within the same second
    [InlineData("-/a  -/A  -/A", "0 1 1")] // an entity tag is case-sensitive
    [InlineData("-/a  -/Wa  -/a", "0 0 0")] // weak comparison, e.g. a proxy that compresses
    [InlineData("-/a  1/a  1/a  2/a", "0 0 0 1")] // a header that appears is a baseline
    [InlineData("1/-  1/a  1/a  1/b", "0 0 0 1")]
    [InlineData("1/a  -/a  1/a", "0 0 0")] // a header that disappears is not a change
    [InlineData("1/a  1/-  1/a", "0 0 0")]
    [InlineData("1/a  -/a  2/a", "0 0 1")] // the last known value is still compared
    [InlineData("1/a  1/-  1/b", "0 0 1")]
    [InlineData("1/a  -/b  2/b", "0 1 1")] // the same change is not raised again when the missing header returns
    [InlineData("1/a  2/-  2/b", "0 1 1")]
    public async Task HttpWatcher_ShouldOnlySignalChange_WhenHeadersAreDifferentFromPreviousResponse(string responses, string expected)
    {
        var handler = new SequenceHttpMessageHandler(responses.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(ParseResponse).ToArray());
        using (var watcher = CreateWatcher(handler))
        {
            var changes = new List<int>();
            var changed = 0;
            watcher.Changed += (_, _) => changed++;

            while (handler.Remaining > 0)
            {
                await watcher.SignalAsync();
                changes.Add(changed);
            }

            Assert.Equal(expected, string.Join(" ", changes));
            Assert.Equal(changes.Count, handler.Requests.Count);
            Assert.All(handler.Requests, request => Assert.Equal(HttpMethod.Head, request.Method));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HttpWatcher_ShouldKeepBaseline_WhenRequestFails(bool readResponseBody)
    {
        Func<HttpRequestMessage, HttpResponseMessage> first = _ => readResponseBody ? ResponseWithBody("first") : ParseResponse("1/a").Invoke(null);
        Func<HttpRequestMessage, HttpResponseMessage> second = _ => readResponseBody ? ResponseWithBody("second") : ParseResponse("2/b").Invoke(null);
        Func<HttpRequestMessage, HttpResponseMessage> failure = _ => throw new HttpRequestException();
        using (var watcher = CreateWatcher(new SequenceHttpMessageHandler(failure, first, failure, first, failure, second, second), o => o.ReadResponseBody = readResponseBody))
        {
            var changed = 0;
            watcher.Changed += (_, _) => changed++;

            await Assert.ThrowsAsync<HttpRequestException>(() => watcher.SignalAsync());
            await watcher.SignalAsync();
            await Assert.ThrowsAsync<HttpRequestException>(() => watcher.SignalAsync());
            await watcher.SignalAsync();
            Assert.Equal(0, changed);

            await Assert.ThrowsAsync<HttpRequestException>(() => watcher.SignalAsync());
            await watcher.SignalAsync();
            await watcher.SignalAsync();
            Assert.Equal(1, changed);
        }
    }

    [Fact]
    public async Task HttpWatcher_ShouldKeepBaselineAndDisposeResponse_WhenHeadersAreMissing()
    {
        var content = new DisposableContent();
        using (var watcher = CreateWatcher(new SequenceHttpMessageHandler(ParseResponse("1/a"), _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = content }, ParseResponse("1/a"), ParseResponse("2/a"))))
        {
            var changed = 0;
            watcher.Changed += (_, _) => changed++;

            await watcher.SignalAsync();
            await Assert.ThrowsAsync<InvalidOperationException>(() => watcher.SignalAsync());
            Assert.True(content.IsDisposed);

            await watcher.SignalAsync();
            Assert.Equal(0, changed);

            await watcher.SignalAsync();
            Assert.Equal(1, changed);
        }
    }

    [Fact]
    public async Task HttpWatcher_ShouldSignalChangeAgain_WhenSubscriberFails()
    {
        using (var watcher = CreateWatcher(new SequenceHttpMessageHandler(ParseResponse("1/a"), ParseResponse("2/b"), ParseResponse("2/b"), ParseResponse("2/b"))))
        {
            var changed = 0;
            watcher.Changed += (_, _) =>
            {
                if (++changed == 1) { throw new ArithmeticException(); }
            };

            await watcher.SignalAsync();
            await Assert.ThrowsAsync<ArithmeticException>(() => watcher.SignalAsync());
            await watcher.SignalAsync();
            await watcher.SignalAsync();

            Assert.Equal(2, changed);
        }
    }

    [Fact]
    public async Task HttpWatcher_ShouldSignalChangeOnce_WhenSignalsOverlap()
    {
        var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var handler = new SequenceHttpMessageHandler(ParseResponse("1/a"), ParseResponse("2/b"), ParseResponse("2/b"));
        using (var watcher = CreateWatcher(handler))
        {
            var changed = 0;
            watcher.Changed += (_, _) => changed++;
            await watcher.SignalAsync();

            handler.Gate = gate.Task;
            var second = watcher.SignalAsync();
            var third = watcher.SignalAsync();
            Assert.Equal(2, handler.Requests.Count); // the third signal awaits the second
            Assert.False(third.IsCompleted);

            gate.SetResult(true);
            await Task.WhenAll(second, third);

            Assert.Equal(3, handler.Requests.Count);
            Assert.Equal(1, changed);
        }
    }

    [Fact]
    public async Task HttpWatcher_ShouldNotResumeOnCapturedContext()
    {
        var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var context = new CountingSynchronizationContext();
        using (var watcher = CreateWatcher(new SequenceHttpMessageHandler(ParseResponse("1/a"), ParseResponse("1/a")) { Gate = gate.Task }))
        {
            Task signals;
            var previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(context);
            try
            {
                signals = Task.WhenAll(watcher.SignalAsync(), watcher.SignalAsync());
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }
            gate.SetResult(true);
            await signals;

            Assert.Equal(0, context.Posts);
        }
    }

    [Fact]
    public async Task HttpWatcher_ShouldNotBreakTieOfDependency_BeforeResourceHasChanged()
    {
        using (var watcher = CreateWatcher(new SequenceHttpMessageHandler(ParseResponse("1/-"), ParseResponse("1/-"), ParseResponse("2/-"))))
        {
            var dependency = new HttpDependency(new Lazy<HttpWatcher>(() => watcher), true);
            await dependency.StartAsync();

            await watcher.SignalAsync();
            await watcher.SignalAsync();
            Assert.False(dependency.HasChanged);
            Assert.False(watcher.Disposed);

            await watcher.SignalAsync();
            Assert.True(dependency.HasChanged);
            Assert.True(watcher.Disposed);
        }
    }

    private static TestHttpWatcher CreateWatcher(HttpMessageHandler handler, Action<HttpWatcherOptions> setup = null)
    {
        return new TestHttpWatcher(new Uri("https://example.com/head"), o =>
        {
            o.ClientFactory = () => new HttpClient(handler, false);
            o.DueTime = Timeout.InfiniteTimeSpan;
            o.Period = Timeout.InfiniteTimeSpan;
            setup?.Invoke(o);
        });
    }

    private static Func<HttpRequestMessage, HttpResponseMessage> ParseResponse(string value)
    {
        var headers = value.Split('/');
        var lastModified = headers[0] == "-" ? (DateTimeOffset?)null : new DateTimeOffset(2024, 1, 1, 0, int.Parse(headers[0]), 0, TimeSpan.Zero);
        return _ =>
        {
            var response = ResponseWithHeaders(null, lastModified);
            if (headers[1] != "-") { response.Headers.ETag = new EntityTagHeaderValue($"\"{headers[1].TrimStart('W')}\"", headers[1].StartsWith("W", StringComparison.Ordinal)); }
            return response;
        };
    }

    private static HttpResponseMessage ResponseWithBody(string value)
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes(value))
        };
    }

    private static HttpResponseMessage ResponseWithHeaders(string entityTag, DateTimeOffset? lastModified)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(System.Array.Empty<byte>())
        };
        if (entityTag != null) { response.Headers.ETag = new EntityTagHeaderValue(entityTag); }
        if (lastModified.HasValue) { response.Content.Headers.LastModified = lastModified; }
        return response;
    }

    private sealed class SequenceHttpMessageHandler : HttpMessageHandler
    {
        private readonly Queue<Func<HttpRequestMessage, HttpResponseMessage>> _responses;

        public SequenceHttpMessageHandler(params Func<HttpRequestMessage, HttpResponseMessage>[] responses)
        {
            _responses = new Queue<Func<HttpRequestMessage, HttpResponseMessage>>(responses);
        }

        public List<HttpRequestMessage> Requests { get; } = new List<HttpRequestMessage>();

        public int Remaining => _responses.Count;

        public Task Gate { get; set; } = Task.CompletedTask;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            await Gate.ConfigureAwait(false);
            return _responses.Dequeue().Invoke(request);
        }
    }

    private sealed class DisposableContent : ByteArrayContent
    {
        public DisposableContent() : base(System.Array.Empty<byte>())
        {
        }

        public bool IsDisposed { get; private set; }

        protected override void Dispose(bool disposing)
        {
            IsDisposed = true;
            base.Dispose(disposing);
        }
    }

    private sealed class CountingSynchronizationContext : SynchronizationContext
    {
        private int _posts;

        public int Posts => _posts;

        public override void Post(SendOrPostCallback d, object state)
        {
            Interlocked.Increment(ref _posts);
            base.Post(d, state);
        }
    }

    private sealed class TestHttpWatcher : HttpWatcher
    {
        public TestHttpWatcher(Uri location, Action<HttpWatcherOptions> setup = null) : base(location, setup)
        {
        }

        public Task SignalAsync()
        {
            return HandleSignalingAsync();
        }
    }
}
