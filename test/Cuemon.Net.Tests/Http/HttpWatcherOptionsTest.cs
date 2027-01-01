using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Net.Http;
public class HttpWatcherOptionsTest : Test
{
    public HttpWatcherOptionsTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void HttpWatcherOptions_ShouldThrowArgumentNullException_ForClientFactory()
    {
        var sut1 = new HttpWatcherOptions
        {
            ClientFactory = null
        };

        var sut2 = Assert.Throws<InvalidOperationException>(() => sut1.ValidateOptions());
        var sut3 = Assert.Throws<ArgumentException>(() => Validator.ThrowIfInvalidOptions(sut1));

        Assert.Equal("Operation is not valid due to the current state of the object. (Expression 'ClientFactory == null')", sut2.Message);
        Assert.StartsWith("HttpWatcherOptions are not in a valid state.", sut3.Message);
        Assert.Contains("sut1", sut3.Message);
        Assert.IsType<InvalidOperationException>(sut3.InnerException);
    }

    [Fact]
    public void HttpWatcherOptions_ShouldThrowArgumentNullException_ForHashFactory()
    {
        var sut1 = new HttpWatcherOptions
        {
            HashFactory = null
        };

        var sut2 = Assert.Throws<InvalidOperationException>(() => sut1.ValidateOptions());
        var sut3 = Assert.Throws<ArgumentException>(() => Validator.ThrowIfInvalidOptions(sut1));

        Assert.Equal("Operation is not valid due to the current state of the object. (Expression 'HashFactory == null')", sut2.Message);
        Assert.StartsWith("HttpWatcherOptions are not in a valid state.", sut3.Message);
        Assert.Contains("sut1", sut3.Message);
        Assert.IsType<InvalidOperationException>(sut3.InnerException);
    }

    [Fact]
    public void HttpWatcherOptions_ShouldHaveDefaultValues()
    {
        var sut = new HttpWatcherOptions();

        Assert.NotNull(sut.ClientFactory);
        Assert.NotNull(sut.HashFactory);
        Assert.False(sut.ReadResponseBody);
    }

    [Fact]
    public void ClientFactory_ShouldReturnNewHttpClientInstanceOnEachInvocation()
    {
        var sut = new HttpWatcherOptions();

        using (var first = sut.ClientFactory())
        using (var second = sut.ClientFactory())
        {
            Assert.NotNull(first);
            Assert.NotNull(second);
            Assert.NotSame(first, second);
        }
    }

    [Fact]
    public async Task ClientFactory_ShouldDisposeUnderlyingHandler_WhenDefaultClientIsDisposed()
    {
        const int invocations = 5;
        var sut = new HttpWatcherOptions();

        using (var server = new LoopbackKeepAliveServer())
        {
            for (var i = 0; i < invocations; i++)
            {
                using (var client = sut.ClientFactory())
                using (var request = new HttpRequestMessage(HttpMethod.Head, server.Uri))
                using (var response = await client.SendAsync(request))
                {
                    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                }
            }

            await server.WaitForOpenConnectionsAsync(0, TimeSpan.FromSeconds(2));

            Assert.Equal(invocations, server.AcceptedConnections);
            Assert.Equal(0, server.OpenConnections);
        }
    }

    [Fact]
    public async Task ClientFactory_ShouldCloseConnectionsAfterEachPoll_WhenUsedByHttpWatcherWithDefaultOptions()
    {
        const int polls = 5;

        using (var server = new LoopbackKeepAliveServer())
        using (var watcher = new TestHttpWatcher(server.Uri, o =>
        {
            o.DueTime = Timeout.InfiniteTimeSpan;
            o.Period = Timeout.InfiniteTimeSpan;
        }))
        {
            for (var i = 0; i < polls; i++)
            {
                await watcher.SignalAsync();
            }

            await server.WaitForOpenConnectionsAsync(0, TimeSpan.FromSeconds(2));

            Assert.Equal(polls, server.AcceptedConnections);
            Assert.Equal(0, server.OpenConnections);
        }
    }

    [Fact]
    public async Task ClientFactory_ShouldPreserveAutomaticDecompressionAndRedirectionDefaults()
    {
        var sut = new HttpWatcherOptions();

        using (var server = new LoopbackKeepAliveServer())
        {
            using (var client = sut.ClientFactory())
            using (var response = await client.GetAsync(new Uri(server.Uri, "/gzip")))
            {
                var body = await response.Content.ReadAsStringAsync();

                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                Assert.Equal("compressed-payload", body);
                Assert.Contains("gzip", server.LastAcceptEncoding, StringComparison.OrdinalIgnoreCase);
                Assert.Contains("deflate", server.LastAcceptEncoding, StringComparison.OrdinalIgnoreCase);
            }

            using (var client = sut.ClientFactory())
            using (var response = await client.GetAsync(new Uri(server.Uri, "/redirect/0")))
            {
                var body = await response.Content.ReadAsStringAsync();

                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                Assert.Equal("redirected-10", body);
            }
        }
    }

    [Fact]
    public async Task ClientFactory_ShouldPreserveCallerOwnedHandlerLifetime_WhenCustomFactoryUsesDisposeHandlerFalse()
    {
        const int polls = 5;

        using (var server = new LoopbackKeepAliveServer())
        using (var sharedHandler = new HttpClientHandler())
        {
            using (var watcher = new TestHttpWatcher(server.Uri, o =>
            {
                o.ClientFactory = () => new HttpClient(sharedHandler, false);
                o.DueTime = Timeout.InfiniteTimeSpan;
                o.Period = Timeout.InfiniteTimeSpan;
            }))
            {
                for (var i = 0; i < polls; i++)
                {
                    await watcher.SignalAsync();
                }

                Assert.Equal(1, server.AcceptedConnections);
                Assert.Equal(1, server.OpenConnections);
            }

            sharedHandler.Dispose();
            await server.WaitForOpenConnectionsAsync(0, TimeSpan.FromSeconds(2));

            Assert.Equal(0, server.OpenConnections);
        }
    }

    [Fact]
    public async Task ClientFactory_ShouldFailSubsequentPollWithObjectDisposedException_WhenCustomFactoryReusesSameHttpClient()
    {
        using (var server = new LoopbackKeepAliveServer())
        using (var sharedClient = new HttpClient())
        using (var watcher = new TestHttpWatcher(server.Uri, o =>
        {
            o.ClientFactory = () => sharedClient;
            o.DueTime = Timeout.InfiniteTimeSpan;
            o.Period = Timeout.InfiniteTimeSpan;
        }))
        {
            await watcher.SignalAsync();
            await Assert.ThrowsAsync<ObjectDisposedException>(() => watcher.SignalAsync());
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

    private sealed class LoopbackKeepAliveServer : IDisposable
    {
        private readonly TcpListener _listener;
        private readonly CancellationTokenSource _cts = new();
        private readonly ConcurrentBag<TcpClient> _clients = new();
        private int _acceptedConnections;
        private int _openConnections;
        private string _lastAcceptEncoding = string.Empty;

        public LoopbackKeepAliveServer()
        {
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            var port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            Uri = new Uri($"http://127.0.0.1:{port}/");
            _ = Task.Run(AcceptLoopAsync);
        }

        public Uri Uri { get; }

        public int AcceptedConnections => Volatile.Read(ref _acceptedConnections);

        public int OpenConnections => Volatile.Read(ref _openConnections);

        public string LastAcceptEncoding => Volatile.Read(ref _lastAcceptEncoding);

        public async Task WaitForOpenConnectionsAsync(int expected, TimeSpan timeout)
        {
            var stopwatch = Stopwatch.StartNew();
            while (OpenConnections != expected && stopwatch.Elapsed < timeout)
            {
                await Task.Delay(20).ConfigureAwait(false);
            }
        }

        private async Task AcceptLoopAsync()
        {
            while (!_cts.IsCancellationRequested)
            {
                TcpClient client;
                try
                {
                    client = await _listener.AcceptTcpClientAsync().ConfigureAwait(false);
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (SocketException)
                {
                    break;
                }

                _clients.Add(client);
                Interlocked.Increment(ref _acceptedConnections);
                Interlocked.Increment(ref _openConnections);
                _ = Task.Run(() => HandleClientAsync(client));
            }
        }

        private async Task HandleClientAsync(TcpClient client)
        {
            try
            {
                using (client)
                using (var stream = client.GetStream())
                {
                    var buffer = new byte[4096];
                    var requestBuilder = new StringBuilder();

                    while (!_cts.IsCancellationRequested)
                    {
                        var bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length, _cts.Token).ConfigureAwait(false);
                        if (bytesRead == 0)
                        {
                            break;
                        }

                        requestBuilder.Append(Encoding.ASCII.GetString(buffer, 0, bytesRead));
                        var raw = requestBuilder.ToString();
                        var headerEnd = raw.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                        if (headerEnd < 0)
                        {
                            continue;
                        }

                        var requestHeaders = raw.Substring(0, headerEnd);
                        requestBuilder.Remove(0, headerEnd + 4);

                        var responseBytes = BuildResponse(requestHeaders);
                        await stream.WriteAsync(responseBytes, 0, responseBytes.Length, _cts.Token).ConfigureAwait(false);
                        await stream.FlushAsync(_cts.Token).ConfigureAwait(false);
                    }
                }
            }
            catch (IOException)
            {
            }
            catch (ObjectDisposedException)
            {
            }
            catch (OperationCanceledException)
            {
            }
            catch (SocketException)
            {
            }
            finally
            {
                Interlocked.Decrement(ref _openConnections);
            }
        }

        private byte[] BuildResponse(string requestHeaders)
        {
            var lines = requestHeaders.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
            var requestLineParts = lines[0].Split(' ');
            var path = requestLineParts.Length > 1 ? requestLineParts[1] : "/";

            foreach (var line in lines)
            {
                if (line.StartsWith("Accept-Encoding:", StringComparison.OrdinalIgnoreCase))
                {
                    Volatile.Write(ref _lastAcceptEncoding, line.Substring("Accept-Encoding:".Length).Trim());
                }
            }

            if (path.Equals("/gzip", StringComparison.Ordinal))
            {
                byte[] gzipBody;
                using (var memory = new MemoryStream())
                {
                    using (var gzip = new GZipStream(memory, CompressionMode.Compress, true))
                    {
                        var payload = Encoding.UTF8.GetBytes("compressed-payload");
                        gzip.Write(payload, 0, payload.Length);
                    }
                    gzipBody = memory.ToArray();
                }

                var headerBytes = Encoding.ASCII.GetBytes(
                    $"HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\nContent-Encoding: gzip\r\nContent-Length: {gzipBody.Length}\r\nConnection: keep-alive\r\n\r\n");
                var full = new byte[headerBytes.Length + gzipBody.Length];
                Buffer.BlockCopy(headerBytes, 0, full, 0, headerBytes.Length);
                Buffer.BlockCopy(gzipBody, 0, full, headerBytes.Length, gzipBody.Length);
                return full;
            }

            if (path.StartsWith("/redirect/", StringComparison.Ordinal))
            {
                var step = int.Parse(path.Substring("/redirect/".Length));
                if (step < 10)
                {
                    return Encoding.ASCII.GetBytes(
                        $"HTTP/1.1 302 Found\r\nLocation: /redirect/{step + 1}\r\nContent-Length: 0\r\nConnection: keep-alive\r\n\r\n");
                }

                var payload = Encoding.UTF8.GetBytes("redirected-10");
                return Encoding.ASCII.GetBytes(
                    $"HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\nContent-Length: {payload.Length}\r\nConnection: keep-alive\r\n\r\nredirected-10");
            }

            return Encoding.ASCII.GetBytes(
                "HTTP/1.1 200 OK\r\nETag: \"v1\"\r\nContent-Length: 0\r\nConnection: keep-alive\r\n\r\n");
        }

        public void Dispose()
        {
            _cts.Cancel();
            try
            {
                _listener.Stop();
            }
            catch (SocketException)
            {
            }

            foreach (var client in _clients)
            {
                try
                {
                    client.Dispose();
                }
                catch (ObjectDisposedException)
                {
                }
            }

            _cts.Dispose();
        }
    }
}
