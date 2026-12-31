using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Cuemon.Threading;

namespace Cuemon.Runtime;
/// <summary>
/// Represents the base class from which all implementations of resource monitoring should derive.
/// </summary>
/// <remarks>
/// Signals of the timer never overlap: any number of signals received while the resource is being observed leads to one additional observation when the current has completed. Consequently, an observation that never completes prevents further monitoring.
/// <para>A recoverable exception raised while the timer invokes <see cref="HandleSignaling"/>, or while a postponed <see cref="Changed"/> event is raised, is written to the trace listeners and monitoring continues. Direct calls to <see cref="HandleSignaling"/> and <see cref="HandleSignalingAsync"/> are neither limited nor protected; an exception reaches the caller.</para>
/// <para>Disposing does not wait for work in progress, which makes it safe for a subscriber to dispose the <see cref="Watcher"/>. Once disposed, the timer starts no observation and <see cref="Changed"/> is not raised; an observation in progress completes without raising <see cref="Changed"/>, whereas an event that is already being raised is not interrupted.</para>
/// </remarks>
public abstract class Watcher : Disposable, IWatcher
{
#if NET10_0_OR_GREATER
    private readonly Lock _lock = new();
#else
    private readonly object _lock = new();
#endif
    private Timer _watcherTimer;
    private Timer _watcherPostponingTimer; // assigned from the first postponed change until the event of that change is about to be raised
    private WatcherEventArgs _postponedEvent;
    private bool _isSignaling;
    private bool _isSignalingPending;
    private bool _isRaisingPostponedEvent;
    private bool _isPostponedEventDue;

    /// <summary>
    /// Initializes a new instance of the <see cref="Watcher" /> class.
    /// </summary>
    /// <param name="setup">The <see cref="WatcherOptions" /> which needs to be configured.</param>
    protected Watcher(Action<WatcherOptions> setup)
    {
        var options = Patterns.Configure(setup);
        DueTime = options.DueTime;
        Period = options.Period;
        DueTimeOnChanged = options.DueTimeOnChanged;
        UtcLastModified = DateTime.UtcNow;
    }

    /// <summary>
    /// Occurs when a resource has changed.
    /// </summary>
    /// <remarks>
    /// When <see cref="DueTimeOnChanged"/> is zero (0), the event is raised as part of the observation. If a subscriber fails, it is up to the implementation whether the same change is raised again by the next observation; this is the case when the state of the resource is stored after the event was raised.
    /// <para>When the event is postponed, the observation has already completed. If a subscriber fails, the same change is not raised again.</para>
    /// </remarks>
    public event EventHandler<WatcherEventArgs> Changed;

    /// <summary>
    /// Gets the time when the resource being monitored was last changed.
    /// </summary>
    /// <value>The time when the resource being monitored was last changed.</value>
    /// <remarks>This property is measured in Coordinated Universal Time (UTC) (also known as Greenwich Mean Time).</remarks>
    public DateTime UtcLastModified { get; private set; }

    /// <summary>
    /// Gets the time when the last signaling occurred.
    /// </summary>
    /// <value>The time when the last signaling occurred.</value>
    /// <remarks>This property is measured in Coordinated Universal Time (UTC) (also known as Greenwich Mean Time).</remarks>
    public DateTime UtcLastSignaled { get; private set; }

    /// <summary>
    /// Gets or sets the <see cref="TimeSpan"/> representing the amount of time to delay before the <see cref="Watcher"/> starts signaling.
    /// </summary>
    /// <value>A <see cref="TimeSpan"/> representing the amount of time to delay before the <see cref="Watcher"/> starts signaling.</value>
    protected TimeSpan DueTime { get; private set; }

    /// <summary>
    /// Gets the time interval between periodic signaling.
    /// </summary>
    /// <value>A <see cref="TimeSpan"/> representing the time interval between periodic signaling.</value>
    protected TimeSpan Period { get; private set; }

    /// <summary>
    /// Gets the amount of time to postpone a <see cref="Changed"/> event.
    /// </summary>
    /// <value>A <see cref="TimeSpan"/> representing the amount of time to postpone a <see cref="Changed"/> event.</value>
    /// <remarks>Changes that occur while an event is postponed are combined into that event, which carries the data of the first change; <see cref="UtcLastModified"/> provides the time of the latest change. Postponed events never overlap.</remarks>
    protected TimeSpan DueTimeOnChanged { get; }

    /// <summary>
    /// Starts the timer that will monitor this <see cref="Watcher"/> implementation.
    /// </summary>
    /// <remarks>This method has no effect when monitoring was already started or when this instance is disposed.</remarks>
    public void StartMonitoring()
    {
        lock (_lock)
        {
            if (Disposed) { return; }
            _watcherTimer ??= TimerFactory.CreateNonCapturingTimer(TimerInvoking, null, DueTime, Period);
        }
    }

    /// <summary>
    /// Changes the signaling timer of the <see cref="Watcher"/>.
    /// </summary>
    /// <param name="dueTime">A <see cref="TimeSpan"/> representing the amount of time to delay before the <see cref="Watcher"/> starts signaling. Specify negative one (-1) milliseconds to prevent the signaling from starting. Specify zero (0) to start the signaling immediately.</param>
    /// <remarks>If <paramref name="dueTime"/> is zero (0), the signaling is started immediately. If <paramref name="dueTime"/> is negative one (-1) milliseconds, the signaling is never started; and the underlying timer is disabled, but can be re-enabled by specifying a positive value for <paramref name="dueTime"/>.</remarks>
    public void ChangeSignaling(TimeSpan dueTime)
    {
        ChangeSignaling(dueTime, Period);
    }

    /// <summary>
    /// Changes the signaling timer of the <see cref="Watcher"/>.
    /// </summary>
    /// <param name="dueTime">A <see cref="TimeSpan"/> representing the amount of time to delay before the <see cref="Watcher"/> starts signaling. Specify negative one (-1) milliseconds to prevent the signaling from starting. Specify zero (0) to start the signaling immediately.</param>
    /// <param name="period">The time interval between periodic signaling. Specify negative one (-1) milliseconds to disable periodic signaling.</param>
    /// <remarks>If <paramref name="dueTime" /> is zero (0), the signaling is started immediately. If <paramref name="dueTime" /> is negative one (-1) milliseconds, the signaling is never started; and the underlying timer is disabled, but can be re-enabled by specifying a positive value for <paramref name="dueTime" />.
    /// If <paramref name="period" /> is zero (0) or negative one (-1) milliseconds, and <paramref name="dueTime" /> is positive, the signaling is done once; the periodic behavior of the underlying timer is disabled, but can be re-enabled by specifying a value greater than zero for <paramref name="period" />.
    /// Before <see cref="StartMonitoring"/> is called, the values are stored and applied when monitoring starts. Once this instance is disposed, no signaling is started.</remarks>
    public virtual void ChangeSignaling(TimeSpan dueTime, TimeSpan period)
    {
        lock (_lock) // otherwise a change made while monitoring is being started would not reach the timer
        {
            DueTime = dueTime;
            Period = period;
            _watcherTimer?.Change(dueTime, period);
        }
    }

    /// <summary>
    /// Called when this object is being disposed by either <see cref="Disposable.Dispose()" /> or <see cref="Disposable.Dispose(System.Boolean)" /> having <c>disposing</c> set to <c>true</c> and <see cref="Disposable.Disposed" /> is <c>false</c>.
    /// </summary>
    protected override void OnDisposeManagedResources()
    {
        lock (_lock)
        {
            _watcherTimer?.Dispose(); // does not wait for a callback in progress; a subscriber may be the one disposing
            _watcherTimer = null;
            _watcherPostponingTimer?.Dispose();
            _watcherPostponingTimer = null;
            _postponedEvent = null;
        }
    }

    /// <summary>
    /// Called when this object is being disposed by either <see cref="Disposable.Dispose()" /> or <see cref="Disposable.Dispose(System.Boolean)" /> and <see cref="Disposable.Disposed" /> is <c>false</c>.
    /// </summary>
    protected override void OnDisposeUnmanagedResources()
    {
        _watcherTimer = null;
        _watcherPostponingTimer = null;
    }

    /// <summary>
    /// Marks the time when a resource being monitored was last changed.
    /// </summary>
    /// <param name="utcLastModified">The time when a resource being monitored was last changed.</param>
    protected void SetUtcLastModified(DateTime utcLastModified)
    {
        if (utcLastModified.Kind != DateTimeKind.Utc) { throw new ArgumentException("The time from when the resource being monitored was last changed, must be specified in the Coordinated Universal Time (UTC).", nameof(utcLastModified)); }
        UtcLastModified = utcLastModified;
    }

    private void TimerInvoking(object o)
    {
        lock (_lock)
        {
            if (Disposed) { return; } // the callback was already queued
            UtcLastSignaled = DateTime.UtcNow;
            _isSignalingPending = true;
            if (_isSignaling) { return; } // the callback in progress takes over
            _isSignaling = true;
        }

        while (TryTakePendingSignaling())
        {
            try
            {
                HandleSignaling();
            }
            catch (Exception e) when (Patterns.IsRecoverableException(e)) // an unhandled exception of a timer terminates the process
            {
                TraceFailure("handle signaling", e);
            }
        }
    }

    private bool TryTakePendingSignaling()
    {
        lock (_lock) // taking a request and becoming idle must be one step; a request is either seen here or finds the watcher idle
        {
            _isSignaling = _isSignalingPending && !Disposed;
            _isSignalingPending = false;
            return _isSignaling;
        }
    }

    /// <summary>
    /// Handles the signaling of this <see cref="Watcher"/>.
    /// </summary>
    protected virtual void HandleSignaling()
    {
        HandleSignalingAsync().GetAwaiter().GetResult();
    }

    /// <summary>
    /// Handles the signaling of this <see cref="Watcher"/>.
    /// </summary>
    /// <returns>The task object representing the asynchronous operation.</returns>
    protected abstract Task HandleSignalingAsync();

    private void PostponedHandleSignaling(object parameter)
    {
        lock (_lock)
        {
            _isPostponedEventDue = true;
            if (_isRaisingPostponedEvent) { return; } // the callback in progress takes over
            _isRaisingPostponedEvent = true;
        }

        while (TryTakePostponedEvent(out var postponedEvent))
        {
            try
            {
                OnChangedRaisedCore(postponedEvent);
            }
            catch (Exception e) when (Patterns.IsRecoverableException(e)) // an unhandled exception of a timer terminates the process
            {
                TraceFailure("raise a postponed event", e);
            }
        }
    }

    private bool TryTakePostponedEvent(out WatcherEventArgs postponedEvent)
    {
        lock (_lock) // same principle as TryTakePendingSignaling
        {
            postponedEvent = null;
            _isRaisingPostponedEvent = _isPostponedEventDue;
            _isPostponedEventDue = false;
            if (_isRaisingPostponedEvent)
            {
                postponedEvent = _postponedEvent;
                _postponedEvent = null;
                _watcherPostponingTimer?.Dispose();
                _watcherPostponingTimer = null; // from here on, a change belongs to the next event
            }
            return _isRaisingPostponedEvent;
        }
    }

    private void TraceFailure(string action, Exception exception)
    {
        try
        {
            Trace.TraceError("{0} failed to {1}: {2}", GetType().FullName, action, exception);
        }
        catch (Exception e) when (Patterns.IsRecoverableException(e))
        {
            // a trace listener that fails must not terminate the process either, and there is nowhere left to report it
        }
    }

    /// <summary>
    /// Raises the <see cref="Changed"/> event.
    /// </summary>
    /// <remarks>This method raises the <see cref="Changed"/> event with <see cref="UtcLastModified"/> and <see cref="DueTimeOnChanged"/> passed to a new instance of <see cref="WatcherEventArgs"/>. The event is not raised when this instance is disposed.</remarks>
    protected void OnChangedRaised()
    {
        OnChangedRaised(new WatcherEventArgs(UtcLastModified, DueTimeOnChanged));
    }

    /// <summary>
    /// Raises the <see cref="Changed"/> event.
    /// </summary>
    /// <param name="e">The <see cref="WatcherEventArgs"/> instance containing the event data.</param>
    /// <remarks>The event is postponed when <see cref="DueTimeOnChanged"/> is different from zero (0). The event is not raised when this instance is disposed.</remarks>
    protected virtual void OnChangedRaised(WatcherEventArgs e)
    {
        if (DueTimeOnChanged != TimeSpan.Zero)
        {
            lock (_lock)
            {
                if (Disposed || _watcherPostponingTimer != null) { return; } // a change is combined with the one already postponed
                _watcherPostponingTimer = TimerFactory.CreateNonCapturingTimer(PostponedHandleSignaling, null, DueTimeOnChanged, Timeout.InfiniteTimeSpan);
                _postponedEvent = e;
            }
            return;
        }
        OnChangedRaisedCore(e);
    }

    private void OnChangedRaisedCore(WatcherEventArgs e)
    {
        if (Disposed) { return; }
        var handler = Changed;
        handler?.Invoke(this, e);
    }
}
