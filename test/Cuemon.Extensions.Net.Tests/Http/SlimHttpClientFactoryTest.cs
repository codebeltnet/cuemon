using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Extensions.Net.Http;
public class SlimHttpClientFactoryTest : Test
{
    public SlimHttpClientFactoryTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void SlimHttpClientFactory_ShouldValidateNullHandlerFactory()
    {
        Assert.Throws<ArgumentNullException>(() => new SlimHttpClientFactory(null));
    }

    [Fact]
    public void SlimHttpClientFactory_ShouldCreateClientsAndExposeOptions()
    {
        var invocations = 0;
        var firstInner = new TrackingAwareHttpClientHandler();
        var created = new Queue<TrackingAwareHttpClientHandler>(new[] { firstInner });
        var sut = new SlimHttpClientFactory(() =>
        {
            invocations++;
            return created.Dequeue();
        }, o => o.HandlerLifetime = TimeSpan.Zero);

        using var client = sut.CreateClient("alpha");

        Assert.Equal(1, invocations);
        Assert.NotNull(client);
    }

#if NET10_0_OR_GREATER
    [Fact]
    public void SlimHttpClientFactory_ShouldReuseHandlersAndProtectInnerHandlerOnDispose()
    {
        var invocations = 0;
        var firstInner = new TrackingAwareHttpClientHandler();
        var secondInner = new TrackingAwareHttpClientHandler();
        var created = new Queue<TrackingAwareHttpClientHandler>(new[] { firstInner, secondInner });
        var sut = new SlimHttpClientFactory(() =>
        {
            invocations++;
            return created.Dequeue();
        }, o => o.HandlerLifetime = TimeSpan.Zero);
        var factory = (IHttpMessageHandlerFactory)sut;
        var options = new SlimHttpClientFactoryOptions() { HandlerLifetime = TimeSpan.Zero };

        var handlerA1 = factory.CreateHandler("alpha");
        var handlerA2 = factory.CreateHandler("alpha");
        var handlerB = factory.CreateHandler("beta");
        using var client = sut.CreateClient("alpha");

        Assert.Same(handlerA1, handlerA2);
        Assert.NotSame(handlerA1, handlerB);
        Assert.Equal(2, invocations);
        Assert.Equal(TimeSpan.FromSeconds(15), options.HandlerLifetime);
        handlerA1.Dispose();
        Assert.False(firstInner.WasDisposed);
    }

    [Fact]
    public void SlimHttpClientFactory_ShouldCacheHandlersPerKey()
    {
        var invocations = 0;
        var firstInner = new TrackingAwareHttpClientHandler();
        var secondInner = new TrackingAwareHttpClientHandler();
        var created = new Queue<TrackingAwareHttpClientHandler>(new[] { firstInner, secondInner });
        var sut = new SlimHttpClientFactory(() =>
        {
            invocations++;
            return created.Dequeue();
        }, o => o.HandlerLifetime = TimeSpan.Zero);
        var factory = (IHttpMessageHandlerFactory)sut;

        // Request handlers for different keys
        var handler1 = factory.CreateHandler("key1");
        Assert.Equal(1, invocations);

        var handler2 = factory.CreateHandler("key1");
        Assert.Equal(1, invocations); // Should reuse cached handler for same key

        var handler3 = factory.CreateHandler("key2");
        Assert.Equal(2, invocations); // Should create new handler for different key

        // Verify caching and distinctness
        Assert.Same(handler1, handler2); // Same key, same handler
        Assert.NotSame(handler1, handler3); // Different keys, different handlers
    }
#endif

    [Fact]
    public void CreateClient_ShouldInvokeHandlerFactoryAgain_WhenFormerInvocationFailed()
    {
        var invocations = 0;
        var sut = new SlimHttpClientFactory(() =>
        {
            invocations++;
            if (invocations == 1) { throw new InvalidOperationException("Not ready."); }
            return new TrackingAwareHttpClientHandler();
        });

        Assert.Throws<InvalidOperationException>(() => sut.CreateClient("alpha"));

        using var recovered = sut.CreateClient("alpha");
        using var reused = sut.CreateClient("alpha");

        Assert.Equal(2, invocations);
    }

    [Fact]
    public async Task CreateClient_ShouldThrowForEveryCallerAndThenRecover_WhenHandlerFactoryFailsConcurrently()
    {
        var invocations = 0;
        var ready = false;
        var sut = new SlimHttpClientFactory(() =>
        {
            Interlocked.Increment(ref invocations);
            Thread.Sleep(50); // widens the window in which callers share the failing invocation
            if (!Volatile.Read(ref ready)) { throw new InvalidOperationException("Not ready."); }
            return new TrackingAwareHttpClientHandler();
        });

        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => Assert.Throws<InvalidOperationException>(() => sut.CreateClient("alpha")))));

        Volatile.Write(ref ready, true);
        var failures = Volatile.Read(ref invocations);
        await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => sut.CreateClient("alpha").Dispose())));

        Assert.Equal(failures + 1, invocations);
    }

    [Fact]
    public async Task CreateClient_ShouldReplaceAndDisposeExpiredHandlersOfEveryName_WithoutAffectingCallers()
    {
        // Relies on the actual timer (15 seconds); one interval or two to expire a handler and another one to dispose it.
        var created = new List<TrackingAwareHttpClientHandler>();
        var sut = new SlimHttpClientFactory(() =>
        {
            var handler = new TrackingAwareHttpClientHandler();
            created.Add(handler);
            return handler;
        }, o => o.HandlerLifetime = TimeSpan.Zero);

        using var clientInUse = sut.CreateClient("in-use");
        var names = new[] { "alpha", "beta", "gamma" };
        CreateAndReleaseClients(sut, names);
        var handlerInUse = created[0];
        var released = created.Skip(1).ToList();

        var callersWereBlocked = false;
        foreach (var handler in released)
        {
            handler.Disposing = () =>
            {
                if (!Task.Run(() => sut.CreateClient("in-use").Dispose()).Wait(TimeSpan.FromSeconds(5))) { callersWereBlocked = true; }
                throw new InvalidOperationException("Unable to dispose."); // unhandled, this terminates the process
            };
        }

        using var listener = new FailingTraceListener("Unable to dispose.");
        Trace.Listeners.Add(listener);
        try
        {
            var deadline = DateTime.UtcNow.AddSeconds(75); // only reached when a handler is never disposed or its failure never reported
            while ((released.Any(handler => !handler.WasDisposed) || listener.Messages.Count < released.Count) && DateTime.UtcNow < deadline)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(250));
                GC.Collect(); // an expired handler is disposed when no client refers to it
            }
        }
        finally
        {
            Trace.Listeners.Remove(listener);
        }

        Assert.All(released, handler => Assert.True(handler.WasDisposed));
        Assert.Equal(names.Length, listener.Messages.Count);
        Assert.All(names, name => Assert.Contains(listener.Messages, message => message.Contains($"'{name}'")));
        Assert.False(callersWereBlocked);
        Assert.False(handlerInUse.WasDisposed);
        Assert.True(created.Count > released.Count + 1, "The handler in use was never replaced.");

        var createdBefore = created.Count;
        CreateAndReleaseClients(sut, names);
        Assert.Equal(createdBefore + names.Length, created.Count);
        GC.KeepAlive(clientInUse);
    }

    [MethodImpl(MethodImplOptions.NoInlining)] // keeps the clients from being rooted by the test
    private static void CreateAndReleaseClients(SlimHttpClientFactory factory, IEnumerable<string> names)
    {
        foreach (var name in names) { factory.CreateClient(name).Dispose(); }
    }

    private sealed class FailingTraceListener : TraceListener
    {
        private readonly string _filter;

        public FailingTraceListener(string filter)
        {
            _filter = filter; // listeners are shared by the process; hence only messages of this test are considered
        }

        public ConcurrentQueue<string> Messages { get; } = new();

        public override void TraceEvent(TraceEventCache eventCache, string source, TraceEventType eventType, int id, string message)
        {
            if (eventType != TraceEventType.Error || !message.Contains(_filter)) { return; }
            Messages.Enqueue(message);
            throw new InvalidOperationException("Unable to trace.");
        }

        public override void Write(string message)
        {
        }

        public override void WriteLine(string message)
        {
        }
    }

    private sealed class TrackingAwareHttpClientHandler : HttpClientHandler
    {
        private volatile bool _wasDisposed;

        public bool WasDisposed => _wasDisposed;

        public Action Disposing { get; set; }

        protected override void Dispose(bool disposing)
        {
            try
            {
                Disposing?.Invoke();
            }
            finally
            {
                _wasDisposed = true;
                base.Dispose(disposing);
            }
        }
    }
}
