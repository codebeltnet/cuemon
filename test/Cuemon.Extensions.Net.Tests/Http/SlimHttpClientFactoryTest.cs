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

[CollectionDefinition(nameof(SlimHttpClientFactoryTest), DisableParallelization = true)]
public sealed class SlimHttpClientFactoryTestCollection
{
}

[Collection(nameof(SlimHttpClientFactoryTest))]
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
        // Relies on the actual timer (15 seconds); covers decoupled expiry during a stalled disposal,
        // serialized cleanup (no overlapping sweeps), and both succeeding and throwing trace listeners.
        var token = Guid.NewGuid().ToString("N");
        var disposeErrorMessage = $"Unable to dispose ({token}).";
        var created = new ConcurrentQueue<TrackingAwareHttpClientHandler>();
        var createdCount = 0;
        var sut = new SlimHttpClientFactory(() =>
        {
            var handler = new TrackingAwareHttpClientHandler();
            created.Enqueue(handler);
            Interlocked.Increment(ref createdCount);
            return handler;
        }, o => o.HandlerLifetime = TimeSpan.Zero);

        using var clientInUse = sut.CreateClient("in-use");
        var names = new[] { "alpha", "beta", "gamma" };
        CreateAndReleaseClients(sut, names);
        var initial = created.ToArray();
        var handlerInUse = initial[0];
        var alphaHandler = initial[1];
        var betaHandler = initial[2];
        var gammaHandler = initial[3];
        var released = new[] { alphaHandler, betaHandler, gammaHandler };

        using var alphaDisposingEntered = new ManualResetEventSlim(false);
        using var releaseAlphaDisposal = new ManualResetEventSlim(false);
        using var alphaDisposalExited = new ManualResetEventSlim(false);
        var activeDisposals = 0;
        var maxConcurrentDisposals = 0;

        void TrackConcurrency(Action body)
        {
            var current = Interlocked.Increment(ref activeDisposals);
            int observed;
            while (current > (observed = Volatile.Read(ref maxConcurrentDisposals)))
            {
                Interlocked.CompareExchange(ref maxConcurrentDisposals, current, observed);
            }
            try
            {
                body();
            }
            finally
            {
                Interlocked.Decrement(ref activeDisposals);
            }
        }

        alphaHandler.Disposing = () => TrackConcurrency(() =>
        {
            try
            {
                alphaDisposingEntered.Set();
                releaseAlphaDisposal.Wait(TimeSpan.FromSeconds(45));
                throw new InvalidOperationException(disposeErrorMessage); // reported to a succeeding trace listener
            }
            finally
            {
                alphaDisposalExited.Set();
            }
        });
        betaHandler.Disposing = () => TrackConcurrency(() =>
        {
            throw new InvalidOperationException(disposeErrorMessage); // reported to a throwing trace listener
        });
        gammaHandler.Disposing = () => TrackConcurrency(() =>
        {
            throw new InvalidOperationException(disposeErrorMessage); // proves sweep continues after a throwing listener
        });

        using var listener = new IsolatedTraceListener(disposeErrorMessage, throwOnSubstring: "'beta'");
        Trace.Listeners.Add(listener);
        TrackingAwareHttpClientHandler delayedHandler = null;
        var delayedExpiredWhileAlphaBlocked = false;
        var callerCompletedWhileAlphaBlocked = false;
        try
        {
            // Wait until alpha enters disposal and stalls the cleanup sweep.
            var enterDeadline = DateTime.UtcNow.AddSeconds(75);
            while (!alphaDisposingEntered.IsSet && DateTime.UtcNow < enterDeadline)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(250));
                GC.Collect();
            }
            Assert.True(alphaDisposingEntered.IsSet, "Alpha handler never entered disposal.");

            // Verify CreateClient callers are not blocked while disposal is stalled, with deterministic worker lifetime.
            using var workerStarted = new ManualResetEventSlim(false);
            var callerTask = Task.Factory.StartNew(() =>
            {
                workerStarted.Set();
                sut.CreateClient("in-use").Dispose();
            }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            Assert.True(workerStarted.Wait(TimeSpan.FromSeconds(10)), "Caller probe worker did not start in time.");
            var completed = await Task.WhenAny(callerTask, Task.Delay(TimeSpan.FromSeconds(10)));
            callerCompletedWhileAlphaBlocked = completed == callerTask;
            if (callerCompletedWhileAlphaBlocked) { await callerTask; }

            // Create a new client while alpha's disposal is stalled; decoupled timer scheduling must still expire it.
            var countBeforeDelayed = Volatile.Read(ref createdCount);
            CreateAndReleaseClients(sut, new[] { "delayed" });
            delayedHandler = created.ToArray()[countBeforeDelayed];
            var countWithDelayed = Volatile.Read(ref createdCount);

            var decoupledDeadline = DateTime.UtcNow.AddSeconds(45);
            while (DateTime.UtcNow < decoupledDeadline)
            {
                sut.CreateClient("delayed").Dispose();
                if (Volatile.Read(ref createdCount) > countWithDelayed)
                {
                    delayedExpiredWhileAlphaBlocked = true;
                    break;
                }
                await Task.Delay(TimeSpan.FromMilliseconds(250));
            }

            // Release alpha's stalled disposal and wait for all expired handlers and trace reports to settle.
            releaseAlphaDisposal.Set();
            Assert.True(alphaDisposalExited.Wait(TimeSpan.FromSeconds(10)), "Alpha disposal did not exit after release.");
            if (!callerCompletedWhileAlphaBlocked) { await callerTask; }

            var settleDeadline = DateTime.UtcNow.AddSeconds(75);
            while ((released.Any(handler => !handler.WasDisposed) || !delayedHandler.WasDisposed || listener.Messages.Count < released.Length) && DateTime.UtcNow < settleDeadline)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(250));
                GC.Collect(); // an expired handler is disposed when no client refers to it
            }
        }
        finally
        {
            releaseAlphaDisposal.Set();
            if (alphaDisposingEntered.IsSet) { alphaDisposalExited.Wait(TimeSpan.FromSeconds(10)); }
            Trace.Listeners.Remove(listener);
        }

        Assert.True(callerCompletedWhileAlphaBlocked, "CreateClient was blocked while a handler disposal was stalled.");
        Assert.True(delayedExpiredWhileAlphaBlocked, "Handler expiry was delayed while another handler disposal was stalled.");
        Assert.Equal(1, Volatile.Read(ref maxConcurrentDisposals));
        Assert.All(released, handler => Assert.True(handler.WasDisposed));
        Assert.True(delayedHandler.WasDisposed);
        Assert.Equal(names.Length, listener.Messages.Count);
        Assert.All(names, name => Assert.Contains(listener.Messages, message => message.Contains($"'{name}'")));
        Assert.True(listener.SucceededCount >= 2, "Expected successful trace reporting for non-throwing cases.");
        Assert.Equal(1, listener.ThrownCount);
        Assert.False(handlerInUse.WasDisposed);
        Assert.True(Volatile.Read(ref createdCount) > released.Length + 2, "The handler in use was never replaced.");

        var createdBefore = Volatile.Read(ref createdCount);
        CreateAndReleaseClients(sut, names);
        Assert.Equal(createdBefore + names.Length, Volatile.Read(ref createdCount));
        GC.KeepAlive(clientInUse);
    }

    [MethodImpl(MethodImplOptions.NoInlining)] // keeps the clients from being rooted by the test
    private static void CreateAndReleaseClients(SlimHttpClientFactory factory, IEnumerable<string> names)
    {
        foreach (var name in names) { factory.CreateClient(name).Dispose(); }
    }

    private sealed class IsolatedTraceListener : TraceListener
    {
        private readonly string _filter;
        private readonly string _throwOnSubstring;
        private int _succeededCount;
        private int _thrownCount;

        public IsolatedTraceListener(string filter, string throwOnSubstring)
        {
            _filter = filter; // listeners are shared by the process; unique per-test token isolates messages to this test
            _throwOnSubstring = throwOnSubstring;
        }

        public ConcurrentQueue<string> Messages { get; } = new();

        public int SucceededCount => Volatile.Read(ref _succeededCount);

        public int ThrownCount => Volatile.Read(ref _thrownCount);

        public override void TraceEvent(TraceEventCache eventCache, string source, TraceEventType eventType, int id, string message)
        {
            if (eventType != TraceEventType.Error || message == null || !message.Contains(_filter)) { return; }
            Messages.Enqueue(message);
            if (message.Contains(_throwOnSubstring))
            {
                Interlocked.Increment(ref _thrownCount);
                throw new InvalidOperationException("Unable to trace.");
            }
            Interlocked.Increment(ref _succeededCount);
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
