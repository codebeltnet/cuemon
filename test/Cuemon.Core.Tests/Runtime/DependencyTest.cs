using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Runtime;
public class DependencyTest : Test
{
    public DependencyTest(ITestOutputHelper output) : base(output)
    {
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Start_ShouldOnlySignalOncePerChange_WhenInvokedSeveralTimes(bool breakTieOnChanged)
    {
        var sut = new FakeDependency(breakTieOnChanged);
        var changes = 0;
        sut.DependencyChanged += (_, _) => changes++;

        sut.Start(); // a dependency that is shared by two cache entries is started by each of them
        sut.Start();

        Assert.Single(sut.Watchers);
        sut.Watchers.Single().Signal();
        Assert.Equal(1, changes);
        Assert.Equal(breakTieOnChanged, sut.Watchers.Single().Disposed);
    }

    [Fact]
    public void Start_ShouldMonitorAgain_WhenTieWasBroken()
    {
        var sut = new FakeDependency(true);
        var changes = 0;
        sut.DependencyChanged += (_, _) => changes++;

        sut.Start();
        sut.Watchers[0].Signal();
        sut.Watchers[0].Signal();
        sut.Start();
        sut.Watchers[1].Signal();

        Assert.Equal(2, sut.Watchers.Count);
        Assert.Equal(2, changes);
        Assert.All(sut.Watchers, watcher => Assert.True(watcher.Disposed));
    }

    [Fact]
    public void Start_ShouldBreakTie_WhenChangeOccursBeforeAllWatchersAreAssociated()
    {
        Task change = null;
        FakeDependency sut = null;
        sut = new FakeDependency(true, watcher =>
        {
            change = Task.Run(watcher.Signal);
            Assert.True(SpinWait.SpinUntil(() => sut.HasChanged, TimeSpan.FromSeconds(30))); // the change has reached the dependency
            change.Wait(TimeSpan.FromMilliseconds(200)); // from here on it must wait for the association, so there is no gate to open
        });

        sut.Start();

        Assert.True(change.Wait(TimeSpan.FromSeconds(30)));
        Assert.True(sut.HasChanged);
        Assert.True(sut.Watchers.Single().Disposed);
    }

    private sealed class FakeDependency : Dependency
    {
        public FakeDependency(bool breakTieOnChanged, Action<FakeWatcher> onAssociated = null) : this(new List<FakeWatcher>(), breakTieOnChanged, onAssociated)
        {
        }

        private FakeDependency(List<FakeWatcher> watchers, bool breakTieOnChanged, Action<FakeWatcher> onAssociated) : base(changed =>
        {
            var watcher = new FakeWatcher();
            watcher.Changed += changed;
            watchers.Add(watcher);
            onAssociated?.Invoke(watcher);
            return new[] { watcher };
        }, breakTieOnChanged)
        {
            Watchers = watchers;
        }

        public IReadOnlyList<FakeWatcher> Watchers { get; }
    }

    private sealed class FakeWatcher : IWatcher
    {
        public event EventHandler<WatcherEventArgs> Changed;

        public DateTime UtcLastModified { get; } = DateTime.UtcNow;

        public bool Disposed { get; private set; }

        public void StartMonitoring()
        {
        }

        public void Signal()
        {
            Changed?.Invoke(this, new WatcherEventArgs(DateTime.UtcNow));
        }

        public void Dispose()
        {
            Disposed = true;
        }
    }
}
