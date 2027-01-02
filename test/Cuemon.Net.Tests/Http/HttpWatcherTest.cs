using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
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

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, false)]
    [InlineData(HttpStatusCode.ServiceUnavailable, true)]
    [InlineData(HttpStatusCode.InternalServerError, false)]
    [InlineData(HttpStatusCode.InternalServerError, true)]
    [InlineData(HttpStatusCode.NotFound, false)]
    [InlineData(HttpStatusCode.NotFound, true)]
    [InlineData(HttpStatusCode.Gone, false)]
    [InlineData(HttpStatusCode.Gone, true)]
    [InlineData(HttpStatusCode.Found, false)]
    [InlineData(HttpStatusCode.Found, true)]
    public async Task HttpWatcher_ShouldThrowAndKeepBaseline_WhenResponseStatusIsNotSuccess(HttpStatusCode statusCode, bool readResponseBody)
    {
        var hashInvocations = 0;
        var errorContent1 = new DisposableContent("error page 1");
        var errorContent2 = new DisposableContent("error page 2");
        Func<HttpRequestMessage, HttpResponseMessage> first = _ => readResponseBody ? ResponseWithBody("first") : ParseResponse("1/a").Invoke(null);
        Func<HttpRequestMessage, HttpResponseMessage> second = _ => readResponseBody ? ResponseWithBody("second") : ParseResponse("2/b").Invoke(null);
        Func<HttpRequestMessage, HttpResponseMessage> error1 = _ => ResponseWithStatus(statusCode, errorContent1, "\"err1\"", new DateTimeOffset(2024, 1, 1, 0, 5, 0, TimeSpan.Zero));
        Func<HttpRequestMessage, HttpResponseMessage> error2 = _ => ResponseWithStatus(statusCode, errorContent2, "\"err2\"", new DateTimeOffset(2024, 1, 1, 0, 6, 0, TimeSpan.Zero));

        using (var watcher = CreateWatcher(new SequenceHttpMessageHandler(first, error1, first, error2, second, second), o =>
        {
            o.ReadResponseBody = readResponseBody;
            var defaultFactory = o.HashFactory;
            o.HashFactory = () =>
            {
                hashInvocations++;
                return defaultFactory();
            };
        }))
        {
            var changed = 0;
            watcher.Changed += (_, _) => changed++;

            await watcher.SignalAsync();
            var baselineChecksum = watcher.Checksum;
            var baselineModified = watcher.UtcLastModified;
            var hashCountAfterBaseline = hashInvocations;

            var firstError = await Assert.ThrowsAsync<HttpRequestException>(() => watcher.SignalAsync());
            AssertStatusCode(firstError, statusCode);
            Assert.True(errorContent1.IsDisposed);
            Assert.Equal(baselineChecksum, watcher.Checksum);
            Assert.Equal(baselineModified, watcher.UtcLastModified);
            Assert.Equal(hashCountAfterBaseline, hashInvocations);
            Assert.Equal(0, changed);

            await watcher.SignalAsync();
            Assert.Equal(0, changed);
            Assert.Equal(baselineChecksum, watcher.Checksum);
            Assert.Equal(baselineModified, watcher.UtcLastModified);

            var secondError = await Assert.ThrowsAsync<HttpRequestException>(() => watcher.SignalAsync());
            AssertStatusCode(secondError, statusCode);
            Assert.True(errorContent2.IsDisposed);
            Assert.Equal(0, changed);

            await watcher.SignalAsync();
            await watcher.SignalAsync();
            Assert.Equal(1, changed);
        }
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, false)]
    [InlineData(HttpStatusCode.ServiceUnavailable, true)]
    [InlineData(HttpStatusCode.NotFound, false)]
    [InlineData(HttpStatusCode.NotFound, true)]
    [InlineData(HttpStatusCode.Gone, false)]
    [InlineData(HttpStatusCode.Gone, true)]
    public async Task HttpWatcher_ShouldEstablishSilentBaselineAfterInitialErrorResponse(HttpStatusCode statusCode, bool readResponseBody)
    {
        var errorContent = new DisposableContent("initial error");
        Func<HttpRequestMessage, HttpResponseMessage> error = _ => ResponseWithStatus(statusCode, errorContent, "\"err\"", new DateTimeOffset(2024, 1, 1, 0, 5, 0, TimeSpan.Zero));
        Func<HttpRequestMessage, HttpResponseMessage> first = _ => readResponseBody ? ResponseWithBody("first") : ParseResponse("1/a").Invoke(null);
        Func<HttpRequestMessage, HttpResponseMessage> second = _ => readResponseBody ? ResponseWithBody("second") : ParseResponse("2/b").Invoke(null);

        using (var watcher = CreateWatcher(new SequenceHttpMessageHandler(error, first, first, second), o => o.ReadResponseBody = readResponseBody))
        {
            var changed = 0;
            watcher.Changed += (_, _) => changed++;
            var initialModified = watcher.UtcLastModified;

            var ex = await Assert.ThrowsAsync<HttpRequestException>(() => watcher.SignalAsync());
            AssertStatusCode(ex, statusCode);
            Assert.True(errorContent.IsDisposed);
            Assert.Null(watcher.Checksum);
            Assert.Equal(initialModified, watcher.UtcLastModified);
            Assert.Equal(0, changed);

            await watcher.SignalAsync();
            await watcher.SignalAsync();
            Assert.Equal(0, changed);

            await watcher.SignalAsync();
            Assert.Equal(1, changed);
        }
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.Gone)]
    public async Task HttpWatcher_ShouldThrowHttpRequestExceptionInsteadOfInvalidOperationException_WhenHeadErrorHasNoValidators(HttpStatusCode statusCode)
    {
        var errorContent = new DisposableContent();
        using (var watcher = CreateWatcher(new SequenceHttpMessageHandler(
            ParseResponse("1/a"),
            _ => new HttpResponseMessage(statusCode) { Content = errorContent },
            ParseResponse("1/a"),
            ParseResponse("2/a"))))
        {
            var changed = 0;
            watcher.Changed += (_, _) => changed++;

            await watcher.SignalAsync();
            var baselineModified = watcher.UtcLastModified;

            var ex = await Assert.ThrowsAsync<HttpRequestException>(() => watcher.SignalAsync());
            AssertStatusCode(ex, statusCode);
            Assert.True(errorContent.IsDisposed);
            Assert.Equal(baselineModified, watcher.UtcLastModified);
            Assert.Equal(0, changed);

            await watcher.SignalAsync();
            Assert.Equal(0, changed);

            await watcher.SignalAsync();
            Assert.Equal(1, changed);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HttpWatcher_ShouldTreatNotModifiedAsUnchangedAndKeepBaseline(bool readResponseBody)
    {
        var hashInvocations = 0;
        var notModifiedEmptyContent = new DisposableContent();
        var notModifiedWithPayload = new DisposableContent("unexpected body");
        Func<HttpRequestMessage, HttpResponseMessage> first = _ => readResponseBody ? ResponseWithBody("first") : ParseResponse("1/a").Invoke(null);
        Func<HttpRequestMessage, HttpResponseMessage> second = _ => readResponseBody ? ResponseWithBody("second") : ParseResponse("2/b").Invoke(null);

        using (var watcher = CreateWatcher(new SequenceHttpMessageHandler(
            first,
            _ => new HttpResponseMessage(HttpStatusCode.NotModified),
            _ => new HttpResponseMessage(HttpStatusCode.NotModified) { Content = notModifiedEmptyContent },
            _ => ResponseWithStatus(HttpStatusCode.NotModified, notModifiedWithPayload, "\"other\"", new DateTimeOffset(2024, 1, 1, 0, 9, 0, TimeSpan.Zero)),
            first,
            second,
            second), o =>
        {
            o.ReadResponseBody = readResponseBody;
            var defaultFactory = o.HashFactory;
            o.HashFactory = () =>
            {
                hashInvocations++;
                return defaultFactory();
            };
        }))
        {
            var changed = 0;
            watcher.Changed += (_, _) => changed++;

            await watcher.SignalAsync();
            var baselineChecksum = watcher.Checksum;
            var baselineModified = watcher.UtcLastModified;
            var hashCountAfterBaseline = hashInvocations;

            await watcher.SignalAsync();
            await watcher.SignalAsync();
            await watcher.SignalAsync();

            Assert.True(notModifiedEmptyContent.IsDisposed);
            Assert.True(notModifiedWithPayload.IsDisposed);
            Assert.Equal(baselineChecksum, watcher.Checksum);
            Assert.Equal(baselineModified, watcher.UtcLastModified);
            Assert.Equal(hashCountAfterBaseline, hashInvocations);
            Assert.Equal(0, changed);

            await watcher.SignalAsync();
            Assert.Equal(0, changed);

            await watcher.SignalAsync();
            await watcher.SignalAsync();
            Assert.Equal(1, changed);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HttpWatcher_ShouldIgnoreInitialNotModifiedWithoutThrowing(bool readResponseBody)
    {
        Func<HttpRequestMessage, HttpResponseMessage> first = _ => readResponseBody ? ResponseWithBody("first") : ParseResponse("1/a").Invoke(null);
        Func<HttpRequestMessage, HttpResponseMessage> second = _ => readResponseBody ? ResponseWithBody("second") : ParseResponse("2/b").Invoke(null);

        using (var watcher = CreateWatcher(new SequenceHttpMessageHandler(
            _ => new HttpResponseMessage(HttpStatusCode.NotModified),
            first,
            first,
            second), o => o.ReadResponseBody = readResponseBody))
        {
            var changed = 0;
            watcher.Changed += (_, _) => changed++;
            var initialModified = watcher.UtcLastModified;

            await watcher.SignalAsync();
            Assert.Null(watcher.Checksum);
            Assert.Equal(initialModified, watcher.UtcLastModified);
            Assert.Equal(0, changed);

            await watcher.SignalAsync();
            await watcher.SignalAsync();
            Assert.Equal(0, changed);

            await watcher.SignalAsync();
            Assert.Equal(1, changed);
        }
    }

    [Theory]
    [InlineData(HttpStatusCode.NonAuthoritativeInformation, false)]
    [InlineData(HttpStatusCode.NonAuthoritativeInformation, true)]
    [InlineData(HttpStatusCode.PartialContent, false)]
    [InlineData(HttpStatusCode.PartialContent, true)]
    public async Task HttpWatcher_ShouldInspectOtherSuccessStatusCodes(HttpStatusCode statusCode, bool readResponseBody)
    {
        Func<HttpRequestMessage, HttpResponseMessage> first = _ => readResponseBody
            ? ResponseWithStatus(statusCode, new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes("first")), null, null)
            : ResponseWithStatus(statusCode, new ByteArrayContent(System.Array.Empty<byte>()), "\"a\"", new DateTimeOffset(2024, 1, 1, 0, 1, 0, TimeSpan.Zero));
        Func<HttpRequestMessage, HttpResponseMessage> second = _ => readResponseBody
            ? ResponseWithStatus(statusCode, new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes("second")), null, null)
            : ResponseWithStatus(statusCode, new ByteArrayContent(System.Array.Empty<byte>()), "\"b\"", new DateTimeOffset(2024, 1, 1, 0, 2, 0, TimeSpan.Zero));

        using (var watcher = CreateWatcher(new SequenceHttpMessageHandler(first, first, second), o => o.ReadResponseBody = readResponseBody))
        {
            var changed = 0;
            watcher.Changed += (_, _) => changed++;

            await watcher.SignalAsync();
            await watcher.SignalAsync();
            Assert.Equal(0, changed);

            await watcher.SignalAsync();
            Assert.Equal(1, changed);
        }
    }

    [Fact]
    public async Task HttpWatcher_ShouldHandleHeadSuccessResponseWithoutContent()
    {
        using (var watcher = CreateWatcher(new SequenceHttpMessageHandler(
            _ => new HttpResponseMessage(HttpStatusCode.OK) { Headers = { ETag = new EntityTagHeaderValue("\"a\"") } },
            _ => new HttpResponseMessage(HttpStatusCode.OK) { Headers = { ETag = new EntityTagHeaderValue("\"a\"") } },
            _ => new HttpResponseMessage(HttpStatusCode.OK) { Headers = { ETag = new EntityTagHeaderValue("\"b\"") } })))
        {
            var changed = 0;
            watcher.Changed += (_, _) => changed++;

            await watcher.SignalAsync();
            await watcher.SignalAsync();
            Assert.Equal(0, changed);

            await watcher.SignalAsync();
            Assert.Equal(1, changed);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HttpWatcher_ShouldPreserveHttpDependencyAcrossTransientErrorResponses_WhenMonitoredByTimer(bool readResponseBody)
    {
        var reachedFinalChange = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var allowFinalChange = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var dependencyChanged = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var dependencyChanges = 0;

        Func<HttpRequestMessage, HttpResponseMessage> first = _ => readResponseBody ? ResponseWithBody("first") : ParseResponse("1/a").Invoke(null);
        Func<HttpRequestMessage, HttpResponseMessage> second = _ => readResponseBody ? ResponseWithBody("second") : ParseResponse("2/b").Invoke(null);
        Func<HttpRequestMessage, HttpResponseMessage> unavailable = _ => ResponseWithStatus(HttpStatusCode.ServiceUnavailable, new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes("outage")), "\"err\"", new DateTimeOffset(2024, 1, 1, 0, 5, 0, TimeSpan.Zero));
        Func<HttpRequestMessage, HttpResponseMessage> notFound = _ => ResponseWithStatus(HttpStatusCode.NotFound, new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes("missing")), "\"missing\"", new DateTimeOffset(2024, 1, 1, 0, 6, 0, TimeSpan.Zero));
        Func<HttpRequestMessage, HttpResponseMessage> gone = _ => ResponseWithStatus(HttpStatusCode.Gone, new ByteArrayContent(System.Text.Encoding.UTF8.GetBytes("gone")), "\"gone\"", new DateTimeOffset(2024, 1, 1, 0, 7, 0, TimeSpan.Zero));
        Func<HttpRequestMessage, HttpResponseMessage> notModified = _ => new HttpResponseMessage(HttpStatusCode.NotModified);

        var handler = new SequenceHttpMessageHandler(first, unavailable, notFound, gone, notModified, first, second)
        {
            BeforeSendAsync = async requestNumber =>
            {
                if (requestNumber == 7)
                {
                    reachedFinalChange.TrySetResult(true);
                    await allowFinalChange.Task.ConfigureAwait(false);
                }
            }
        };

        using (var failures = new FailureListener(typeof(TimerTestHttpWatcher)))
        using (var watcher = new TimerTestHttpWatcher(new Uri("https://example.com/head"), o =>
        {
            o.ClientFactory = () => new HttpClient(handler, false);
            o.ReadResponseBody = readResponseBody;
            o.DueTime = TimeSpan.Zero;
            o.Period = TimeSpan.FromMilliseconds(10);
        }))
        {
            var dependency = new HttpDependency(new Lazy<HttpWatcher>(() => watcher), true);
            dependency.DependencyChanged += (_, _) =>
            {
                Interlocked.Increment(ref dependencyChanges);
                dependencyChanged.TrySetResult(true);
            };

            try
            {
                await dependency.StartAsync();

                var winner = await Task.WhenAny(reachedFinalChange.Task, dependencyChanged.Task, Task.Delay(TimeSpan.FromSeconds(10)));
                Assert.Same(reachedFinalChange.Task, winner);
                Assert.False(dependency.HasChanged);
                Assert.False(watcher.Disposed);
                Assert.Equal(0, dependencyChanges);

                var reported = failures.Exceptions.ToArray();
                Assert.Equal(3, reported.Length);
                AssertStatusCode(Assert.IsType<HttpRequestException>(reported[0]), HttpStatusCode.ServiceUnavailable);
                AssertStatusCode(Assert.IsType<HttpRequestException>(reported[1]), HttpStatusCode.NotFound);
                AssertStatusCode(Assert.IsType<HttpRequestException>(reported[2]), HttpStatusCode.Gone);

                allowFinalChange.TrySetResult(true);
                var changedWinner = await Task.WhenAny(dependencyChanged.Task, Task.Delay(TimeSpan.FromSeconds(10)));
                Assert.Same(dependencyChanged.Task, changedWinner);
                Assert.True(dependency.HasChanged);
                Assert.True(watcher.Disposed);
                Assert.Equal(1, dependencyChanges);
                Assert.Equal(3, failures.Exceptions.Count);
            }
            finally
            {
                allowFinalChange.TrySetResult(true);
            }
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

    private static HttpResponseMessage ResponseWithStatus(HttpStatusCode statusCode, HttpContent content, string entityTag, DateTimeOffset? lastModified)
    {
        var response = new HttpResponseMessage(statusCode)
        {
            Content = content
        };
        if (entityTag != null) { response.Headers.ETag = new EntityTagHeaderValue(entityTag); }
        if (lastModified.HasValue && content != null) { response.Content.Headers.LastModified = lastModified; }
        return response;
    }

    private static void AssertStatusCode(HttpRequestException exception, HttpStatusCode expected)
    {
        Assert.Contains(((int)expected).ToString(System.Globalization.CultureInfo.InvariantCulture), exception.Message);
#if NET5_0_OR_GREATER
        Assert.Equal(expected, exception.StatusCode);
#endif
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

        public Func<int, Task> BeforeSendAsync { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            if (BeforeSendAsync != null)
            {
                await BeforeSendAsync(Requests.Count).ConfigureAwait(false);
            }
            await Gate.ConfigureAwait(false);
            return _responses.Dequeue().Invoke(request);
        }
    }

    private sealed class DisposableContent : ByteArrayContent
    {
        public DisposableContent() : base(System.Array.Empty<byte>())
        {
        }

        public DisposableContent(string body) : base(System.Text.Encoding.UTF8.GetBytes(body))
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

    private sealed class TimerTestHttpWatcher : HttpWatcher
    {
        public TimerTestHttpWatcher(Uri location, Action<HttpWatcherOptions> setup = null) : base(location, setup)
        {
        }
    }

    private sealed class FailureListener : TraceListener
    {
        private readonly string _typeName;

        public FailureListener(Type watcherType)
        {
            _typeName = watcherType.FullName;
            Trace.Listeners.Add(this);
        }

        public ConcurrentQueue<Exception> Exceptions { get; } = new ConcurrentQueue<Exception>();

        public override void TraceEvent(TraceEventCache eventCache, string source, TraceEventType eventType, int id, string format, params object[] args)
        {
            if (eventType != TraceEventType.Error || args == null || args.Length < 3 || !string.Equals(args[0] as string, _typeName, StringComparison.Ordinal)) { return; }
            if (args[2] is Exception exception)
            {
                Exceptions.Enqueue(exception);
            }
        }

        public override void Write(string message)
        {
        }

        public override void WriteLine(string message)
        {
        }

        protected override void Dispose(bool disposing)
        {
            Trace.Listeners.Remove(this);
            base.Dispose(disposing);
        }
    }
}
