using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Runtime;
public class WatcherTest : Test
{
    private static readonly TimeSpan SignalTimeout = TimeSpan.FromSeconds(30); // only spent when a test fails
    private static readonly TimeSpan QuietPeriod = TimeSpan.FromMilliseconds(200); // only for the absence of a signal, which has no gate

    public WatcherTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void SetUtcLastModified_WithLocalTime_ThrowsArgumentException()
    {
        var sut = new FakeWatcher();

        Assert.Throws<ArgumentException>(() => sut.MarkLastModified(DateTime.Now));
    }

    [Fact]
    public void SetUtcLastModified_WithFutureUtcTime_UpdatesUtcLastModified()
    {
        var sut = new FakeWatcher();
        var expected = DateTime.UtcNow.AddMinutes(5);

        sut.MarkLastModified(expected);

        Assert.Equal(expected, sut.UtcLastModified);
    }

    [Fact]
    public void OnChangedRaised_WithNoDelay_RaisesChangedImmediately()
    {
        var sut = new FakeWatcher();
        var expected = DateTime.UtcNow;
        WatcherEventArgs eventArgs = null;
        sut.Changed += (sender, args) => eventArgs = args;
        sut.MarkLastModified(expected);

        sut.RaiseChangedEvent();

        Assert.NotNull(eventArgs);
        Assert.Equal(expected, eventArgs.UtcLastModified);
        Assert.Equal(TimeSpan.Zero, eventArgs.Delayed);
    }

    [Fact]
    public void OnChangedRaised_WithDelay_RaisesChangedOnceAfterPostponement()
    {
        var signal = new ManualResetEventSlim(false);
        try
        {
            var delay = TimeSpan.FromMilliseconds(100);
            var sut = new FakeWatcher(o => o.DueTimeOnChanged = delay);
            var expected = DateTime.UtcNow;
            var count = 0;
            WatcherEventArgs eventArgs = null;
            sut.Changed += (sender, args) =>
            {
                Interlocked.Increment(ref count);
                eventArgs = args;
                signal.Set();
            };
            sut.MarkLastModified(expected);

            sut.RaiseChangedEvent();
            sut.RaiseChangedEvent();

            Assert.True(signal.Wait(TimeSpan.FromSeconds(5)));
            Thread.Sleep(150);
            Assert.Equal(1, count);
            Assert.NotNull(eventArgs);
            Assert.Equal(expected, eventArgs.UtcLastModified);
            Assert.Equal(delay, eventArgs.Delayed);
            sut.Dispose();
        }
        finally
        {
            signal.Dispose();
        }
    }

    [Fact]
    public void OnChangedRaised_WithDelay_RaisesChangedForEveryPostponedChange()
    {
        using (var signal = new AutoResetEvent(false))
        using (var sut = new FakeWatcher(o => o.DueTimeOnChanged = TimeSpan.FromMilliseconds(10)))
        {
            sut.Changed += (_, _) => signal.Set();

            for (var i = 0; i < 3; i++)
            {
                sut.RaiseChangedEvent();
                Assert.True(signal.WaitOne(TimeSpan.FromSeconds(5)), $"Change number {i + 1} was not raised.");
            }
        }
    }

    [Fact]
    public void ChangeSignaling_WithDueTimeOnly_PreservesExistingPeriodAndSignalsWatcher()
    {
        var signal = new ManualResetEventSlim(false);
        try
        {
            var expectedPeriod = TimeSpan.FromMinutes(1);
            var sut = new FakeWatcher(o =>
            {
                o.DueTime = Timeout.InfiniteTimeSpan;
                o.Period = expectedPeriod;
            }, watcher => signal.Set());

            sut.StartMonitoring();
            sut.ChangeSignaling(TimeSpan.Zero);

            Assert.True(signal.Wait(TimeSpan.FromSeconds(5)));
            Assert.Equal(TimeSpan.Zero, sut.CurrentDueTime);
            Assert.Equal(expectedPeriod, sut.CurrentPeriod);
            Assert.True(sut.UtcLastSignaled > DateTime.MinValue);
            sut.Dispose();
        }
        finally
        {
            signal.Dispose();
        }
    }

    [Fact]
    public void ChangeSignaling_WithDueTimeAndPeriod_UpdatesSettingsAndSignalsWatcher()
    {
        var signal = new ManualResetEventSlim(false);
        try
        {
            var dueTime = TimeSpan.FromMilliseconds(10);
            var period = TimeSpan.FromMilliseconds(50);
            var sut = new FakeWatcher(o =>
            {
                o.DueTime = Timeout.InfiniteTimeSpan;
                o.Period = Timeout.InfiniteTimeSpan;
            }, watcher => signal.Set());

            sut.StartMonitoring();
            sut.ChangeSignaling(dueTime, period);

            Assert.True(signal.Wait(TimeSpan.FromSeconds(5)));
            Assert.Equal(dueTime, sut.CurrentDueTime);
            Assert.Equal(period, sut.CurrentPeriod);
            Assert.True(sut.SignalCount > 0);
            sut.Dispose();
        }
        finally
        {
            signal.Dispose();
        }
    }

    [Fact]
    public void Dispose_AfterMonitoring_CanBeCalledMultipleTimes()
    {
        var sut = new FakeWatcher(o =>
        {
            o.DueTime = Timeout.InfiniteTimeSpan;
            o.Period = Timeout.InfiniteTimeSpan;
        });

        sut.StartMonitoring();
        sut.Dispose();
        sut.Dispose();

        Assert.True(sut.Disposed);
    }

    [Fact]
    public async Task StartMonitoring_ShouldSignalAgain_WhenSignalingFailed()
    {
        var recovered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using (var sut = new FakeWatcher(o => o.Period = TimeSpan.FromMilliseconds(10), watcher =>
        {
            if (watcher.SignalCount == 1) { throw new InvalidOperationException("The resource is temporarily unavailable."); }
            recovered.TrySetResult(true);
        }))
        {
            sut.StartMonitoring();

            Assert.Same(recovered.Task, await Task.WhenAny(recovered.Task, Task.Delay(TimeSpan.FromSeconds(30))));
        }
    }

    [Fact]
    public void ChangeSignaling_ShouldApplyToMonitoringThatIsNotStartedYet()
    {
        using (var sut = new FakeWatcher())
        {
            sut.ChangeSignaling(TimeSpan.FromHours(1), TimeSpan.FromHours(2));

            Assert.Equal(TimeSpan.FromHours(1), sut.CurrentDueTime);
            Assert.Equal(TimeSpan.FromHours(2), sut.CurrentPeriod);
        }
    }

    [Fact]
    public void ChangeSignaling_ShouldKeepLastValidState_WhenObservationFails()
    {
        using (var failures = new FailureListener(typeof(ResourceWatcher)))
        using (var sut = new ResourceWatcher())
        {
            var changes = 0;
            sut.Changed += (_, _) => Interlocked.Increment(ref changes);
            sut.StartMonitoring();
            sut.RequestAndAwaitObservation();
            var utcLastModified = sut.UtcLastModified;

            sut.Reader = () => throw new InvalidOperationException("The resource is unavailable.");
            sut.RequestAndAwaitObservation();
            sut.RequestAndAwaitObservation();
            sut.Reader = null;
            sut.RequestAndAwaitObservation();

            failures.AwaitReports(2);
            Assert.Equal(0, changes);
            Assert.Equal(utcLastModified, sut.UtcLastModified);

            sut.Resource = 1;
            sut.RequestAndAwaitObservation();
            sut.RequestAndAwaitObservation();

            Assert.Equal(1, changes);
            Assert.True(sut.UtcLastModified >= utcLastModified);
        }
    }

    [Fact]
    public void Changed_ShouldBeRaisedAgainUntilSubscriberSucceeds_WhenNotPostponed()
    {
        using (var failures = new FailureListener(typeof(ResourceWatcher)))
        using (var sut = new ResourceWatcher())
        {
            var changes = 0;
            sut.Changed += (_, _) =>
            {
                if (Interlocked.Increment(ref changes) < 3) { throw new InvalidOperationException("The subscriber failed."); }
            };
            sut.StartMonitoring();
            sut.RequestAndAwaitObservation();
            sut.Resource = 1;

            for (var i = 0; i < 5; i++) { sut.RequestAndAwaitObservation(); }

            Assert.Equal(3, changes);
            failures.AwaitReports(2);
        }
    }

    [Fact]
    public void Changed_ShouldNotBeRaisedAgain_WhenPostponedSubscriberFails()
    {
        using (var failures = new FailureListener(typeof(ResourceWatcher)))
        using (var sut = new ResourceWatcher(o => o.DueTimeOnChanged = TimeSpan.FromMilliseconds(1)))
        using (var succeeded = new SemaphoreSlim(0))
        {
            var changes = 0;
            sut.Changed += (_, _) =>
            {
                if (Interlocked.Increment(ref changes) == 1) { throw new InvalidOperationException("The subscriber failed."); }
                succeeded.Release();
            };
            sut.StartMonitoring();
            sut.RequestAndAwaitObservation();
            sut.Resource = 1;
            sut.RequestAndAwaitObservation();
            failures.AwaitReports(1);

            sut.RequestAndAwaitObservation(); // the change is already stored
            Assert.False(succeeded.Wait(QuietPeriod));

            sut.Resource = 2;
            sut.RequestAndAwaitObservation();
            Assert.True(succeeded.Wait(SignalTimeout));
            Assert.Equal(2, changes);
            failures.AwaitReports(0); // no other than the one already awaited
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void StartMonitoring_ShouldContinue_WhenTraceListenerFails(int dueTimeOnChanged)
    {
        using (var failures = new FailureListener(typeof(ResourceWatcher), () => throw new InvalidOperationException("The trace listener failed.")))
        using (var sut = new ResourceWatcher(o => o.DueTimeOnChanged = TimeSpan.FromMilliseconds(dueTimeOnChanged)))
        using (var succeeded = new SemaphoreSlim(0))
        {
            var changes = 0;
            sut.Changed += (_, _) =>
            {
                if (Interlocked.Increment(ref changes) == 1) { throw new InvalidOperationException("The subscriber failed."); }
                succeeded.Release();
            };
            sut.StartMonitoring();
            sut.RequestAndAwaitObservation();
            sut.Resource = 1;
            sut.RequestAndAwaitObservation();
            failures.AwaitReports(1);

            sut.Resource = 2;
            sut.RequestAndAwaitObservation();
            Assert.True(succeeded.Wait(SignalTimeout));
        }
    }

    [Fact]
    public void ChangeSignaling_ShouldLeadToOneAdditionalObservation_WhenInvokedManyTimesDuringObservation()
    {
        using (var gate = new Gate())
        using (var sut = new ResourceWatcher { Reader = gate.Pass })
        {
            sut.StartMonitoring();
            sut.RequestObservation();
            gate.AwaitArrival();

            for (var i = 0; i < 8; i++) { sut.RequestAndAwaitTick(); }
            Assert.Equal(1, sut.Observations); // the ticks have returned instead of waiting for their turn

            gate.Open();
            sut.AwaitObservation();
            sut.AwaitObservation();
            Assert.False(sut.Observed.Wait(QuietPeriod));
            Assert.Equal(2, sut.Observations);
            Assert.Equal(1, sut.MaximumConcurrency);
        }
    }

    [Fact]
    public void ChangeSignaling_ShouldObserveChangeMadeDuringObservation_WhenDueTimeIsZero()
    {
        using (var gate = new Gate())
        using (var sut = new ResourceWatcher())
        using (var changed = new SemaphoreSlim(0))
        {
            sut.Changed += (_, _) => changed.Release();
            sut.Reader = () =>
            {
                var value = sut.Resource;
                gate.Pass();
                return value;
            };
            sut.StartMonitoring();
            sut.RequestObservation();
            gate.AwaitArrival(); // the resource has been read

            sut.Resource = 1;
            sut.RequestAndAwaitTick(() => sut.ChangeSignaling(TimeSpan.Zero));
            gate.Open();

            Assert.True(changed.Wait(SignalTimeout), "The request was lost, and no period makes up for it.");
        }
    }

    [Fact]
    public void ChangeSignaling_ShouldNotBeLost_WhenObservationHasEndedButWatcherIsNotIdle()
    {
        using (var gate = new Gate())
        using (var failures = new FailureListener(typeof(ResourceWatcher), () => gate.Pass()))
        using (var sut = new ResourceWatcher { Reader = () => throw new InvalidOperationException("The resource is unavailable.") })
        {
            sut.StartMonitoring();
            sut.RequestAndAwaitObservation();
            gate.AwaitArrival(); // the observation is over, and the callback holds between the observation and the transition to idle

            sut.Reader = null;
            sut.RequestAndAwaitTick();
            Assert.Equal(1, sut.Observations);
            gate.Open();

            sut.AwaitObservation();
            Assert.Equal(2, sut.Observations);
        }
    }

    [Fact]
    public void ChangeSignaling_ShouldNeverBeLost_WhenWatcherBecomesIdle()
    {
        var elapsed = Stopwatch.StartNew(); // bounded by time rather than by rounds, as the pace depends on the machine
        using (var completed = new ManualResetEventSlim(false))
        using (var sut = new ResourceWatcher())
        {
            var latency = 0L;
            sut.Reader = () => // every observation requests the next, so one lost request ends the chain
            {
                var round = sut.Observations;
                if (elapsed.Elapsed > TimeSpan.FromSeconds(3))
                {
                    completed.Set();
                    return 0;
                }
                var calibrate = round % 100 == 1;
                var signaled = sut.UtcLastSignaled;
                var started = Stopwatch.GetTimestamp();
                sut.RequestObservation();
                if (calibrate) // measures how long a request takes to arrive
                {
                    SpinWait.SpinUntil(() => sut.UtcLastSignaled != signaled, 10);
                    latency = Stopwatch.GetTimestamp() - started;
                }
                else // ends the observation from well before to well after the expected arrival, so that requests arrive throughout the transition to idle
                {
                    var end = started + Math.Min(latency, Stopwatch.Frequency / 10000) * (round % 100) / 50;
                    while (Stopwatch.GetTimestamp() < end) { }
                }
                return 0;
            };
            sut.StartMonitoring();
            sut.RequestObservation();

            Assert.True(completed.Wait(SignalTimeout), $"A request was lost after {sut.Observations} observations.");
            TestOutput.WriteLine($"{sut.Observations} observations.");
            Assert.Equal(1, sut.MaximumConcurrency);
        }
    }

    [Fact]
    public void ChangeSignaling_ShouldApply_WhenInvokedBeforeMonitoringIsStarted()
    {
        using (var sut = new ResourceWatcher())
        {
            sut.ChangeSignaling(TimeSpan.Zero);
            Assert.Equal(0, sut.Observations);

            sut.StartMonitoring();
            sut.AwaitObservation();
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Dispose_ShouldPreventNewWork(int dueTimeOnChanged)
    {
        var sut = new ResourceWatcher(o => o.DueTimeOnChanged = TimeSpan.FromMilliseconds(dueTimeOnChanged));
        var changes = 0;
        sut.Changed += (_, _) => Interlocked.Increment(ref changes);
        sut.StartMonitoring();
        sut.RequestAndAwaitObservation();
        sut.Dispose();
        var utcLastSignaled = sut.UtcLastSignaled;

        sut.RequestObservation();
        sut.StartMonitoring();
        Assert.False(sut.Observed.Wait(QuietPeriod));
        Assert.Equal(1, sut.Observations);
        Assert.Equal(utcLastSignaled, sut.UtcLastSignaled); // no timer was left behind either

        sut.Resource = 1;
        sut.Signal(); // a direct call still observes, but does not notify
        Assert.Equal(2, sut.Observations);
        Thread.Sleep(QuietPeriod);
        Assert.Equal(0, changes);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Dispose_ShouldNotWaitForItself_WhenInvokedBySubscriber(int dueTimeOnChanged)
    {
        var sut = new ResourceWatcher(o => o.DueTimeOnChanged = TimeSpan.FromMilliseconds(dueTimeOnChanged));
        using (var disposed = new SemaphoreSlim(0))
        {
            sut.Changed += (_, _) =>
            {
                Task.Run(() => sut.Dispose()).Wait(SignalTimeout); // also from another thread that the subscriber waits for
                sut.Dispose();
                disposed.Release();
            };
            sut.StartMonitoring();
            sut.RequestAndAwaitObservation();
            sut.Resource = 1;
            sut.RequestObservation();

            Assert.True(disposed.Wait(TimeSpan.FromSeconds(10)));
            Assert.True(sut.Disposed);
        }
    }

    [Fact]
    public void Dispose_ShouldDiscardPendingObservationAndSilenceTheCurrent()
    {
        using (var gate = new Gate())
        {
            var sut = new ResourceWatcher();
            var changes = 0;
            sut.Changed += (_, _) => Interlocked.Increment(ref changes);
            sut.StartMonitoring();
            sut.RequestAndAwaitObservation();
            sut.Reader = () => gate.Pass() + 1;
            sut.RequestObservation();
            gate.AwaitArrival();
            sut.RequestAndAwaitTick();

            sut.Dispose(); // returns although the observation is held by the gate
            gate.Open();

            sut.AwaitObservation();
            Assert.False(sut.Observed.Wait(QuietPeriod));
            Assert.Equal(2, sut.Observations);
            Assert.Equal(0, changes);
        }
    }

    [Fact]
    public void Dispose_ShouldDiscardPostponedEvents()
    {
        using (var gate = new Gate())
        {
            var sut = new FakeWatcher(o => o.DueTimeOnChanged = TimeSpan.FromMilliseconds(50));
            var changes = 0;
            sut.Changed += (_, _) =>
            {
                Interlocked.Increment(ref changes);
                gate.Pass();
            };
            sut.RaiseChangedEvent();
            gate.AwaitArrival();
            sut.RaiseChangedEvent();
            Thread.Sleep(QuietPeriod); // the second event is due, and awaits the first

            sut.Dispose(); // returns although the subscriber is held by the gate
            gate.Open();
            Thread.Sleep(QuietPeriod);
            Assert.Equal(1, changes);

            var other = new FakeWatcher(o => o.DueTimeOnChanged = TimeSpan.FromMilliseconds(50));
            var isDisposed = false;
            other.Changed += (_, _) =>
            {
                if (Volatile.Read(ref isDisposed)) { Interlocked.Increment(ref changes); } // the event may become due before the disposal when the machine is busy
            };
            other.RaiseChangedEvent();
            other.Dispose();
            Volatile.Write(ref isDisposed, true);
            Thread.Sleep(QuietPeriod);
            Assert.Equal(1, changes);
        }
    }

    [Fact]
    public void Dispose_ShouldKeepTimeOfLastSignaling()
    {
        DateTime expected = default;
        var sut = new DisposingWatcher(watcher =>
        {
            Thread.Sleep(QuietPeriod); // the timer still runs, which has the same effect as callbacks that were already queued
            expected = watcher.UtcLastSignaled;
            Thread.Sleep(QuietPeriod);
        });
        sut.StartMonitoring();
        Assert.True(SpinWait.SpinUntil(() => sut.UtcLastSignaled != default, SignalTimeout));

        sut.Dispose();

        Assert.NotEqual(default, expected);
        Assert.Equal(expected, sut.UtcLastSignaled);
    }

    [Fact]
    public void Dispose_ShouldReleaseDataOfPostponedEvent()
    {
        var sut = new FakeWatcher(o => o.DueTimeOnChanged = TimeSpan.FromHours(1));
        var data = PostponeEvent(sut);

        sut.Dispose();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.False(data.IsAlive);
        GC.KeepAlive(sut);
    }

    [MethodImpl(MethodImplOptions.NoInlining)] // otherwise the test method could keep the data alive
    private static WeakReference PostponeEvent(FakeWatcher watcher)
    {
        var data = new WatcherEventArgs(DateTime.UtcNow);
        watcher.RaiseChangedEvent(data);
        return new WeakReference(data);
    }

    [Fact]
    public void OnChangedRaised_ShouldCombineChangesIntoOneEvent_WhenPostponedSubscriberIsSlow()
    {
        using (var gate = new Gate())
        using (var sut = new FakeWatcher(o => o.DueTimeOnChanged = TimeSpan.FromMilliseconds(1)))
        using (var raised = new SemaphoreSlim(0))
        {
            var active = 0;
            var overlaps = 0;
            var events = new ConcurrentQueue<DateTime>();
            sut.Changed += (_, e) =>
            {
                if (Interlocked.Increment(ref active) > 1) { Interlocked.Increment(ref overlaps); }
                events.Enqueue(e.UtcLastModified);
                gate.Pass();
                Interlocked.Decrement(ref active);
                raised.Release();
            };
            var time = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            sut.MarkLastModified(time);
            sut.RaiseChangedEvent();
            gate.AwaitArrival();

            for (var i = 1; i <= 4; i++)
            {
                sut.MarkLastModified(time.AddDays(i));
                sut.RaiseChangedEvent();
                Thread.Sleep(20); // lets the postponed event become due while the subscriber is busy
            }
            gate.Open();

            Assert.True(raised.Wait(SignalTimeout));
            Assert.True(raised.Wait(SignalTimeout));
            Assert.False(raised.Wait(QuietPeriod));
            Assert.Equal(0, overlaps);
            Assert.Equal(new[] { time, time.AddDays(1) }, events.ToArray()); // the first of the combined changes
            Assert.Equal(time.AddDays(4), sut.UtcLastModified);
        }
    }

    [Fact]
    public void OnChangedRaised_ShouldNeverLoseChange_WhenPostponedEventEnds()
    {
        using (var sut = new FakeWatcher(o => o.DueTimeOnChanged = TimeSpan.FromMilliseconds(1)))
        using (var raised = new SemaphoreSlim(0))
        {
            sut.Changed += (_, _) => raised.Release();
            for (var i = 0; i < 200; i++)
            {
                sut.RaiseChangedEvent();
                Assert.True(raised.Wait(SignalTimeout), $"Change number {i + 1} was lost.");
            }
        }
    }

    [Fact]
    public void HandleSignaling_ShouldPassExceptionToCaller_WhenInvokedDirectly()
    {
        using (var sut = new ResourceWatcher())
        {
            sut.Reader = () => throw new ArithmeticException();
            Assert.Throws<ArithmeticException>(() => sut.Signal());

            sut.Reader = null;
            sut.Signal();
            sut.Resource = 1;
            sut.Changed += (_, _) => throw new ArithmeticException();
            Assert.Throws<ArithmeticException>(() => sut.Signal());
        }
    }

    /// <summary>
    /// Holds a callback until the test has arranged what must happen in the meantime.
    /// </summary>
    private sealed class Gate : IDisposable
    {
        private readonly ManualResetEventSlim _arrived = new(false);
        private readonly ManualResetEventSlim _opened = new(false);

        public int Pass()
        {
            _arrived.Set();
            _opened.Wait(SignalTimeout);
            return 0;
        }

        public void AwaitArrival()
        {
            Assert.True(_arrived.Wait(SignalTimeout));
        }

        public void Open()
        {
            _opened.Set();
        }

        public void Dispose()
        {
            _opened.Set();
        }
    }

    /// <summary>
    /// Records the failures of one type of watcher only, as trace listeners are shared by the process.
    /// </summary>
    private sealed class FailureListener : TraceListener
    {
        private readonly string _typeName;
        private readonly Action _onReported;
        private readonly SemaphoreSlim _reported = new(0);

        public FailureListener(Type watcherType, Action onReported = null)
        {
            _typeName = watcherType.FullName;
            _onReported = onReported;
            Trace.Listeners.Add(this);
        }

        public void AwaitReports(int expected)
        {
            for (var i = 0; i < expected; i++) { Assert.True(_reported.Wait(SignalTimeout)); } // a report is written after the observation has ended
            Assert.Equal(0, _reported.CurrentCount);
        }

        public override void TraceEvent(TraceEventCache eventCache, string source, TraceEventType eventType, int id, string format, params object[] args)
        {
            if (eventType != TraceEventType.Error || args?.Contains(_typeName) != true) { return; }
            _reported.Release();
            _onReported?.Invoke();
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

    /// <summary>
    /// Compares a resource with its last known state, and stores the state after the event as the watchers of Cuemon do. Has no synchronization of its own, and never signals unless requested.
    /// </summary>
    private sealed class ResourceWatcher : Watcher
    {
        private int? _state;
        private int _observations;
        private int _active;
        private int _maximumConcurrency;

        public ResourceWatcher(Action<WatcherOptions> setup = null) : base(o =>
        {
            o.DueTime = Timeout.InfiniteTimeSpan;
            o.Period = Timeout.InfiniteTimeSpan;
            setup?.Invoke(o);
        })
        {
        }

        public volatile int Resource;

        public volatile Func<int> Reader;

        public int Observations => Volatile.Read(ref _observations);

        public int MaximumConcurrency => Volatile.Read(ref _maximumConcurrency);

        public SemaphoreSlim Observed { get; } = new(0);

        public void Signal()
        {
            HandleSignaling();
        }

        public void RequestObservation()
        {
            ChangeSignaling(TimeSpan.Zero, Timeout.InfiniteTimeSpan);
        }

        public void AwaitObservation()
        {
            Assert.True(Observed.Wait(SignalTimeout));
        }

        public void RequestAndAwaitObservation()
        {
            RequestObservation();
            AwaitObservation();
        }

        public void RequestAndAwaitTick(Action request = null)
        {
            var previous = UtcLastSignaled;
            Assert.True(SpinWait.SpinUntil(() => DateTime.UtcNow > previous, SignalTimeout)); // makes the next tick distinguishable
            (request ?? RequestObservation)();
            Assert.True(SpinWait.SpinUntil(() => UtcLastSignaled > previous, SignalTimeout));
        }

        protected override void HandleSignaling()
        {
            Interlocked.Increment(ref _observations);
            var active = Interlocked.Increment(ref _active);
            if (active > _maximumConcurrency) { _maximumConcurrency = active; }
            try
            {
                base.HandleSignaling();
            }
            finally
            {
                Interlocked.Decrement(ref _active);
                Observed.Release();
            }
        }

        protected override Task HandleSignalingAsync()
        {
            var state = Reader?.Invoke() ?? Resource;
            _state ??= state;
            if (_state != state)
            {
                SetUtcLastModified(DateTime.UtcNow);
                OnChangedRaised();
            }
            _state = state;
            return Task.CompletedTask;
        }
    }

    private sealed class DisposingWatcher : Watcher
    {
        private readonly Action<DisposingWatcher> _onDisposing;

        public DisposingWatcher(Action<DisposingWatcher> onDisposing) : base(o =>
        {
            o.DueTime = TimeSpan.Zero;
            o.Period = TimeSpan.FromMilliseconds(1);
        })
        {
            _onDisposing = onDisposing;
        }

        protected override Task HandleSignalingAsync()
        {
            return Task.CompletedTask;
        }

        protected override void OnDisposeManagedResources()
        {
            _onDisposing(this);
            base.OnDisposeManagedResources();
        }
    }

    private sealed class FakeWatcher : Watcher
    {
        private readonly Action<FakeWatcher> _onSignaled;

        public FakeWatcher(Action<WatcherOptions> setup = null, Action<FakeWatcher> onSignaled = null) : base(setup)
        {
            _onSignaled = onSignaled;
        }

        public TimeSpan CurrentDueTime => DueTime;

        public TimeSpan CurrentPeriod => Period;

        public int SignalCount { get; private set; }

        public void MarkLastModified(DateTime value)
        {
            SetUtcLastModified(value);
        }

        public void RaiseChangedEvent(WatcherEventArgs e)
        {
            OnChangedRaised(e);
        }

        public void RaiseChangedEvent()
        {
            OnChangedRaised();
        }

        protected override Task HandleSignalingAsync()
        {
            SignalCount++;
            _onSignaled?.Invoke(this);
            return Task.CompletedTask;
        }
    }
}
