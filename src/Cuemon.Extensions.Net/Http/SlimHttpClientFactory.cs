using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.Http;
using System.Threading;
using Cuemon.Threading;

namespace Cuemon.Extensions.Net.Http;
#if NET10_0_OR_GREATER
/// <summary>
/// Provides a simple and lightweight implementation of the <see cref="IHttpClientFactory"/> interface.
/// </summary>
/// <seealso cref="IHttpClientFactory" />
/// <seealso cref="IHttpMessageHandlerFactory" />
/// <remarks>Inspiration taken from https://github.com/dotnet/runtime/blob/master/src/libraries/Microsoft.Extensions.Http/src/DefaultHttpClientFactory.cs</remarks>
#else
/// <summary>
/// Provides a simple and lightweight implementation of the <see cref="IHttpClientFactory"/> interface.
/// </summary>
/// <seealso cref="IHttpClientFactory" />
/// <remarks>Inspiration taken from https://github.com/dotnet/runtime/blob/master/src/libraries/Microsoft.Extensions.Http/src/DefaultHttpClientFactory.cs</remarks>
#endif
public class SlimHttpClientFactory : IHttpClientFactory
#if NET10_0_OR_GREATER
    , IHttpMessageHandlerFactory
#endif
{
    private readonly ConcurrentDictionary<string, Lazy<ActiveHandler>> _activeHandlers = new();
    private readonly ConcurrentQueue<ExpiredHandler> _expiredHandlers = new();
    private readonly Func<HttpClientHandler> _handlerFactory;
#if NET10_0_OR_GREATER
    private readonly Lock _lock = new();
#else
    private readonly object _lock = new();
#endif
    private readonly SlimHttpClientFactoryOptions _options;
    internal static readonly TimeSpan ExpirationTimerDueTime = TimeSpan.FromSeconds(15);
    private Timer _expirationTimer;
    private int _cleanupInProgress;

    /// <summary>
    /// Initializes a new instance of the <see cref="SlimHttpClientFactory"/> class.
    /// </summary>
    /// <param name="handlerFactory">The function delegate that creates and configures an <see cref="HttpClientHandler"/>.</param>
    /// <param name="setup">The <see cref="SlimHttpClientFactoryOptions" /> which may be configured.</param>
    public SlimHttpClientFactory(Func<HttpClientHandler> handlerFactory, Action<SlimHttpClientFactoryOptions> setup = null)
    {
        Validator.ThrowIfNull(handlerFactory);
        _handlerFactory = handlerFactory;
        _options = Patterns.Configure(setup);
    }

    /// <summary>
    /// Creates and configures an <see cref="HttpClient" /> instance using the configuration that corresponds to the logical name specified by <paramref name="name" />.
    /// </summary>
    /// <param name="name">The logical name of the client to create.</param>
    /// <returns>A new <see cref="HttpClient" /> instance.</returns>
    public HttpClient CreateClient(string name)
    {
        var handler = CreateHandler(name);
        return new HttpClient(handler, false);
    }

    /// <summary>
    /// Creates and configures an <see cref="HttpMessageHandler" /> instance using the configuration that corresponds to the logical name specified by <paramref name="name" />.
    /// </summary>
    /// <param name="name">The logical name of the message handler to create.</param>
    /// <returns>A new <see cref="HttpMessageHandler" /> instance.</returns>
    public HttpMessageHandler CreateHandler(string name)
    {
        StartExpirationTimer();
        var lazyHandler = _activeHandlers.GetOrAdd(name, new Lazy<ActiveHandler>(() => new ActiveHandler(name, DateTime.UtcNow.Add(_options.HandlerLifetime), new TrackingHttpMessageHandler(_handlerFactory.Invoke())), LazyThreadSafetyMode.ExecutionAndPublication));
        try
        {
            return lazyHandler.Value.Handler;
        }
        catch (Exception)
        {
            RemoveActiveHandler(name, lazyHandler); // a lazy instance remembers the exception; hence the factory would never be asked again
            throw;
        }
    }

    private bool RemoveActiveHandler(string name, Lazy<ActiveHandler> lazyHandler)
    {
        return ((ICollection<KeyValuePair<string, Lazy<ActiveHandler>>>)_activeHandlers).Remove(new KeyValuePair<string, Lazy<ActiveHandler>>(name, lazyHandler));
    }

    private void StartExpirationTimer()
    {
        lock (_lock)
        {
            if (_expirationTimer == null)
            {
                _expirationTimer = TimerFactory.CreateNonCapturingTimer(ExpirationTimerInvoking, null, ExpirationTimerDueTime, Timeout.InfiniteTimeSpan);
                Debug.WriteLine($"{nameof(StartExpirationTimer)} initialized and started {nameof(_expirationTimer)} that is due in {ExpirationTimerDueTime}.");
            }
        }
    }

    private void StopExpirationTimer()
    {
        lock (_lock)
        {
            _expirationTimer.Dispose();
            _expirationTimer = null;
            Debug.WriteLine($"{nameof(StopExpirationTimer)} disposed and nullified {nameof(_expirationTimer)}.");
        }
    }

    private void ExpirationTimerInvoking(object state)
    {
        SetActiveHandlersToExpiredHandlers();
    }

    private void SetActiveHandlersToExpiredHandlers()
    {
        StopExpirationTimer();
        try
        {
            var utcNow = DateTime.UtcNow;
            foreach (var activeHandler in _activeHandlers)
            {
                var lazyHandler = activeHandler.Value;
                if (lazyHandler.IsValueCreated && utcNow >= lazyHandler.Value.Expires && RemoveActiveHandler(activeHandler.Key, lazyHandler))
                {
                    _expiredHandlers.Enqueue(new ExpiredHandler(lazyHandler.Value));
                    Debug.WriteLine($"{nameof(SetActiveHandlersToExpiredHandlers)} marked {activeHandler.Key} as expired.");
                }
            }
        }
        finally
        {
            StartExpirationTimer(); // reschedule before cleanup so a stalled disposal or trace listener does not delay expiry of other names
        }
        StartExpiredHandlersSweep();
    }

    private void StartExpiredHandlersSweep()
    {
        if (_expiredHandlers.IsEmpty || Interlocked.CompareExchange(ref _cleanupInProgress, 1, 0) != 0)
        {
            return;
        }
        try
        {
            ExpiredHandlersSweep();
        }
        finally
        {
            Volatile.Write(ref _cleanupInProgress, 0);
        }
    }

    private void ExpiredHandlersSweep()
    {
        var queueCount = _expiredHandlers.Count;
        Debug.WriteLine($"{nameof(ExpiredHandlersSweep)} has {queueCount} expired handlers to sweep.");
        for (var i = 0; i < queueCount; i++)
        {
            if (_expiredHandlers.TryDequeue(out var expiredHandler))
            {
                if (expiredHandler.CanDispose)
                {
                    DisposeExpiredHandler(expiredHandler);
                }
                else
                {
                    _expiredHandlers.Enqueue(expiredHandler);
                    Debug.WriteLine($"{nameof(ExpiredHandlersSweep)} was unable to dispose expired handler {expiredHandler.Name}.");
                }
            }
        }
    }

    private static void DisposeExpiredHandler(ExpiredHandler expiredHandler)
    {
        try
        {
            expiredHandler.InnerHandler.Dispose();
            Debug.WriteLine($"{nameof(DisposeExpiredHandler)} finalized {expiredHandler.Name} with call to dispose.");
        }
        catch (Exception ex)
        {
            // Invoked by a timer; hence there is no caller to propagate the exception to. Unhandled, it would terminate the process and leave the remaining handlers undisposed.
            TraceDisposeFailure(expiredHandler.Name, ex);
        }
    }

    private static void TraceDisposeFailure(string name, Exception exception)
    {
        try
        {
            Trace.TraceError($"{nameof(SlimHttpClientFactory)} failed to dispose the expired handler of '{name}': {exception}");
        }
        catch (Exception)
        {
            // Reporting is best-effort; a failing trace listener must not terminate the process either.
        }
    }
}
