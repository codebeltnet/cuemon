using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit.Hosting;
using Cuemon.Runtime.Caching.Assets;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Cuemon.Runtime.Caching;
[TestMethodOrderer(typeof(PriorityTestMethodOrderer))]
public class SlimMemoryCacheTest : HostTest<ManagedHostFixture>
{
    private readonly SlimMemoryCache _cache;
    private readonly SlimMemoryCacheOptions _cacheOptions = new SlimMemoryCacheOptions();

    private const string Sliding30Namespace = "Sliding30";
    private const string Absolute30Namespace = "Absolute30";
    private const string Dependency30Namespace = "Dependency30";
    private const string Sliding60Namespace = "Sliding60";
    private const string Absolute60Namespace = "Absolute60";
    private const string Dependency60Namespace = "Dependency60";

    private const int NumberOfItemsToCache = 1000;
    private static readonly TimeSpan CleanupTimeout = TimeSpan.FromSeconds(15);

    public SlimMemoryCacheTest(ManagedHostFixture hostFixture, ITestOutputHelper output = null) : base(hostFixture, output)
    {
        _cache = hostFixture.Host.Services.GetRequiredService<SlimMemoryCache>();
    }

    [Fact, Trait("Priority", "-1")]
    public void Add_ShouldBeThreadSafeWhenAddingSameKeyInParallel()
    {
        var items = NumberOfItemsToCache;
        var key = "cuemon";
        Parallel.For(0, items, i =>
        {
            var nw = Guid.NewGuid();
            if (_cache.Add(key, nw, DateTime.MaxValue))
            {
                Assert.Equal(nw, _cache[key]);
            }
            else
            {
                Assert.NotEqual(nw, _cache[key]);
            }
        });

        Assert.Equal(1, _cache.Count());
        Assert.Equal(1, _cache.ToList().Count);

        _cache.Remove(key);

        Assert.Equal(0, _cache.Count());
        Assert.Equal(0, _cache.ToList().Count);
    }

    [Fact, Trait("Priority", "0")]
    public void Add_ShouldUpdateUsingPropertyIndexer()
    {
        var key = "cuemon";
        var expectedPriorToVersionSix = "Cuemon .NET Standard";
        var expectedFromVersionSix = "Cuemon for .NET";

        _cache.Add(key, expectedPriorToVersionSix, DateTime.MaxValue);

        Assert.True(_cache.Contains(key));
        Assert.Equal(expectedPriorToVersionSix, _cache[key]);

        _cache[key] = expectedFromVersionSix;

        Assert.Equal(expectedFromVersionSix, _cache[key]);

        _cache.Remove(key);

        Assert.False(_cache.Contains(key));
    }

    [Fact, Trait("Priority", "1")]
    public void Clear_ShouldRemoveAllCacheEntriesBothLogicalAndActual()
    {
        var values = Enumerable.Range(0, 10000).ToList();

        foreach (var value in values)
        {
            _cache.Add(Guid.NewGuid().ToString("N"), value, DateTime.MaxValue);
        }

        Assert.Equal(values.Count, _cache.Count());
        Assert.Equal(values.Count, _cache.ToList().Count);
        Assert.True(values.Count == _cache.Select(pair => pair.Value.CanExpire).Count(), "values.Count == _cache.Select(pair => pair.Value.CanExpire).Count()");

        _cache.RemoveAll();

        Assert.Equal(0, _cache.Count());
        Assert.Equal(0, _cache.ToList().Count);
    }

    [Fact, Trait("Priority", "2")]
    public void Add_ShouldHandleLargeLoadWithoutCollisionUsingSlidingExpirationOfOneMinute()
    {
        var items = NumberOfItemsToCache;
        var expires = TimeSpan.FromMinutes(1);
        var keys = Generate.RangeOf(items, i => Guid.NewGuid().ToString("N")).ToList();
        var bag = new ConcurrentBag<long>();

        // we use Parallel because we want to assure thread safety of the SlimMemoryCache
        Parallel.ForEach(keys, key =>
        {
            bag.Add(_cacheOptions.KeyProvider(key, Sliding60Namespace));
            _cache.Add(key, Generate.RandomString(5), expires, Sliding60Namespace);
        });

        Assert.Equal(0, _cache.Count());
        Assert.Equal(items, _cache.Count(Sliding60Namespace));
        Assert.Equal(items, _cache.ToList().Count);
        Assert.True(bag.OrderBy(l => l).SequenceEqual(_cache.Where(pair => pair.Value.Namespace == Sliding60Namespace).Select(pair => pair.Key).OrderBy(l => l))); // insure thread safety validation
    }

    [Fact, Trait("Priority", "3")]
    public void Add_ShouldHandleLargeLoadWithoutCollisionUsingSlidingExpirationOfThirtySecondsWithNamespaceSpecification()
    {
        var items = NumberOfItemsToCache;
        var expires = TimeSpan.FromSeconds(30);
        var keys = Generate.RangeOf(items, i => Guid.NewGuid().ToString("N")).ToList();
        var bag = new ConcurrentBag<long>();

        // we use Parallel because we want to assure thread safety of the SlimMemoryCache
        Parallel.ForEach(keys, key =>
        {
            bag.Add(_cacheOptions.KeyProvider(key, Sliding30Namespace));
            _cache.Add(key, Generate.RandomString(5), expires, Sliding30Namespace);
        });

        Assert.Equal(0, _cache.Count());
        Assert.Equal(keys.Count, _cache.Count(Sliding30Namespace));
        Assert.Equal(items * 2, _cache.ToList().Count);
        Assert.True(bag.OrderBy(l => l).SequenceEqual(_cache.Where(pair => pair.Value.Namespace == Sliding30Namespace).Select(pair => pair.Key).OrderBy(l => l))); // insure thread safety validation
    }

    [Fact, Trait("Priority", "4")]
    public void Add_ShouldHandleLargeLoadWithoutCollisionUsingAbsoluteExpirationOfOneMinute()
    {
        var items = NumberOfItemsToCache;
        var expires = DateTime.UtcNow.AddMinutes(1);
        var keys = Generate.RangeOf(items, i => Guid.NewGuid().ToString("N")).ToList();
        var bag = new ConcurrentBag<long>();

        // we use Parallel because we want to assure thread safety of the SlimMemoryCache
        Parallel.ForEach(keys, key =>
        {
            bag.Add(_cacheOptions.KeyProvider(key, Absolute60Namespace));
            _cache.Add(key, Generate.RandomString(5), expires, Absolute60Namespace);
        });

        Assert.Equal(0, _cache.Count());
        Assert.Equal(items, _cache.Count(Absolute60Namespace));
        Assert.Equal(items * 3, _cache.ToList().Count);
        Assert.True(bag.OrderBy(l => l).SequenceEqual(_cache.Where(pair => pair.Value.Namespace == Absolute60Namespace).Select(pair => pair.Key).OrderBy(l => l))); // insure thread safety validation
    }

    [Fact, Trait("Priority", "5")]
    public void Add_ShouldHandleLargeLoadWithoutCollisionUsingAbsoluteExpirationOfThirtySecondsWithNamespaceSpecification()
    {
        var items = NumberOfItemsToCache;
        var expires = DateTime.UtcNow.AddSeconds(30);
        var keys = Generate.RangeOf(items, i => Guid.NewGuid().ToString("N")).ToList();
        var bag = new ConcurrentBag<long>();

        // we use Parallel because we want to assure thread safety of the SlimMemoryCache
        Parallel.ForEach(keys, key =>
        {
            bag.Add(_cacheOptions.KeyProvider(key, Absolute30Namespace));
            _cache.Add(key, Generate.RandomString(5), expires, Absolute30Namespace);
        });

        Assert.Equal(0, _cache.Count());
        Assert.Equal(keys.Count, _cache.Count(Absolute30Namespace));
        Assert.Equal(items * 4, _cache.ToList().Count);
        Assert.True(bag.OrderBy(l => l).SequenceEqual(_cache.Where(pair => pair.Value.Namespace == Absolute30Namespace).Select(pair => pair.Key).OrderBy(l => l))); // insure thread safety validation
    }

    [Fact, Trait("Priority", "6")]
    public void Add_ShouldHandleLargeLoadWithoutCollisionUsingDependencyExpirationOfOneMinute()
    {
        var items = NumberOfItemsToCache;
        var expires = new Func<CountdownDependency>(() => new CountdownDependency(TimeSpan.FromMinutes(1)));
        var keys = Generate.RangeOf(items, i => Guid.NewGuid().ToString("N")).ToList();
        var bag = new ConcurrentBag<long>();

        // we use Parallel because we want to assure thread safety of the SlimMemoryCache
        Parallel.ForEach(keys, key =>
        {
            bag.Add(_cacheOptions.KeyProvider(key, Dependency60Namespace));
            _cache.Add(key, Generate.RandomString(5), expires(), Dependency60Namespace);
        });

        Assert.Equal(0, _cache.Count());
        Assert.Equal(items, _cache.Count(Dependency60Namespace));
        Assert.Equal(items * 5, _cache.ToList().Count);
        Assert.True(bag.OrderBy(l => l).SequenceEqual(_cache.Where(pair => pair.Value.Namespace == Dependency60Namespace).Select(pair => pair.Key).OrderBy(l => l))); // insure thread safety validation
    }

    [Fact, Trait("Priority", "7")]
    public void Add_ShouldHandleLargeLoadWithoutCollisionUsingDependencyExpirationOfThirtySecondsWithNamespaceSpecification()
    {
        var items = NumberOfItemsToCache;
        var expires = new Func<CountdownDependency>(() => new CountdownDependency(TimeSpan.FromSeconds(30)));
        var keys = Generate.RangeOf(items, i => Guid.NewGuid().ToString("N")).ToList();
        var bag = new ConcurrentBag<long>();

        // we use Parallel because we want to assure thread safety of the SlimMemoryCache
        Parallel.ForEach(keys, key =>
        {
            bag.Add(_cacheOptions.KeyProvider(key, Dependency30Namespace));
            _cache.Add(key, Generate.RandomString(5), expires(), Dependency30Namespace);
        });

        Assert.Equal(0, _cache.Count());
        Assert.Equal(items, _cache.Count(Dependency30Namespace));
        Assert.Equal(items * 6, _cache.ToList().Count);
        Assert.True(bag.OrderBy(l => l).SequenceEqual(_cache.Where(pair => pair.Value.Namespace == Dependency30Namespace).Select(pair => pair.Key).OrderBy(l => l))); // insure thread safety validation
    }

    [Fact, Trait("Priority", "8")]
    public void Add_VerifyBothLogicalAndActualCacheRemovalUponExpirationForThirtySecondsNamespaceSpecification()
    {
        VerifyBothLogicalAndActualCacheRemovalUponExpiration(Dependency30Namespace, Sliding30Namespace, Absolute30Namespace);
    }

    [Fact, Trait("Priority", "9")]
    public void Add_VerifyBothLogicalAndActualCacheRemovalUponExpirationForSixtySecondsNamespaceSpecification()
    {
        VerifyBothLogicalAndActualCacheRemovalUponExpiration(Dependency60Namespace, Sliding60Namespace, Absolute60Namespace);
    }

    [Fact]
    public void MissingMembers_ShouldReturnFalseOrNull_WhenEntryDoesNotExist()
    {
        var sut = new SlimMemoryCache();

        var result = sut.TryGet("missing", out var value);

        Assert.False(sut.Contains("missing"));
        Assert.Null(sut.Get("missing"));
        Assert.Null(sut.GetCacheEntry("missing"));
        Assert.Null(sut.Remove("missing"));
        Assert.False(result);
        Assert.Null(value);
    }

    [Fact]
    public void Set_ShouldInsertAndUpdateEntry_WhenCalled()
    {
        var sut = new SlimMemoryCache();
        var invalidation = new CacheInvalidation(DateTime.UtcNow.AddMinutes(1));

        sut.Set("key", "value", invalidation);
        var beforeUpdate = sut.GetCacheEntry("key");
        var accessed = beforeUpdate.Accessed;

        Thread.Sleep(20);
        sut.Set("key", "updated", invalidation);
        var afterUpdate = sut.GetCacheEntry("key");

        Assert.NotNull(beforeUpdate);
        Assert.NotNull(afterUpdate);
        Assert.Equal("updated", sut.Get("key"));
        Assert.Equal(1, sut.Count());
        Assert.True(afterUpdate.Accessed >= accessed);
    }

    [Fact]
    public void TryGet_ShouldReturnEntry_WhenEntryNeverExpires()
    {
        var sut = new SlimMemoryCache();

        sut.Add("key", "value", new List<IDependency>());

        Assert.False(sut.Single().Value.CanExpire);
        Assert.True(sut.TryGetCacheEntry("key", out var entry));
        Assert.Equal("value", entry.Value);
        Assert.True(sut.TryGet("key", out var value));
        Assert.Equal("value", value);
        Assert.Equal("value", sut.Get("key"));
        Assert.Equal("value", sut["key"]);
    }

    [Fact]
    public void RemoveAll_ShouldRemoveEntriesWithinSpecifiedNamespace()
    {
        var sut = new SlimMemoryCache();
        var invalidation = new CacheInvalidation(DateTime.UtcNow.AddMinutes(1));

        sut.Set("key1", "value1", invalidation, "ns1");
        sut.Set("key2", "value2", invalidation, "ns1");
        sut.Set("key3", "value3", invalidation, "ns2");

        sut.RemoveAll("ns1");

        Assert.Equal(0, sut.Count("ns1"));
        Assert.Equal(1, sut.Count("ns2"));
        Assert.False(sut.Contains("key1", "ns1"));
        Assert.False(sut.Contains("key2", "ns1"));
        Assert.True(sut.Contains("key3", "ns2"));
    }

    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<Action<SlimMemoryCacheOptions>>(o =>
        {
            o.FirstSweep = TimeSpan.FromSeconds(35);
            o.SucceedingSweep = TimeSpan.FromSeconds(5);
        });
        services.AddSingleton<SlimMemoryCache>();
    }

    private static void AssertNamespaceIsPhysicallyRemoved(SlimMemoryCache cache, string ns)
    {
        Assert.True(SpinWait.SpinUntil(() => !cache.Any(pair => pair.Value.Namespace == ns), CleanupTimeout),
            $"Cache entries in namespace '{ns}' were not physically removed within {CleanupTimeout}.");
    }

    private static void AssertNamespaceIsPhysicallyPresent(SlimMemoryCache cache, string ns)
    {
        var physicalCount = cache.Where(pair => pair.Value.Namespace == ns).Count();

        Assert.True(physicalCount == NumberOfItemsToCache,
            $"Cache entries in namespace '{ns}' should remain physically present until cleanup. Expected {NumberOfItemsToCache}, actual {physicalCount}.");
    }

    private static void AssertNamespaceIsLogicallyExpired(SlimMemoryCache cache, string ns)
    {
        Assert.True(SpinWait.SpinUntil(() => cache.Count(ns) == 0, CleanupTimeout),
            $"Cache entries in namespace '{ns}' did not logically expire within {CleanupTimeout}.");
    }

    private static void VerifyBothLogicalAndActualCacheRemovalUponExpiration(string dependencyNs, string slidingNs, string absoluteNs)
    {
        using (var cache = CreateSlimMemoryCacheForExpirationTest())
        {
            var expires = TimeSpan.FromSeconds(1);
            var keys = Generate.RangeOf(NumberOfItemsToCache, i => Guid.NewGuid().ToString("N")).ToList();

            foreach (var key in keys)
            {
                cache.Add(key, Generate.RandomString(5), new CountdownDependency(expires), dependencyNs);
                cache.Add(key, Generate.RandomString(5), expires, slidingNs);
                cache.Add(key, Generate.RandomString(5), DateTime.UtcNow.Add(expires), absoluteNs);
            }

            AssertNamespaceIsLogicallyExpired(cache, dependencyNs);
            AssertNamespaceIsLogicallyExpired(cache, slidingNs);
            AssertNamespaceIsLogicallyExpired(cache, absoluteNs);

            AssertNamespaceIsPhysicallyPresent(cache, dependencyNs);
            AssertNamespaceIsPhysicallyPresent(cache, slidingNs);
            AssertNamespaceIsPhysicallyPresent(cache, absoluteNs);

            AssertNamespaceIsPhysicallyRemoved(cache, dependencyNs);
            AssertNamespaceIsPhysicallyRemoved(cache, slidingNs);
            AssertNamespaceIsPhysicallyRemoved(cache, absoluteNs);
        }
    }

    private static SlimMemoryCache CreateSlimMemoryCacheForExpirationTest()
    {
        return new SlimMemoryCache(o =>
        {
            o.FirstSweep = TimeSpan.FromSeconds(10);
            o.SucceedingSweep = TimeSpan.FromSeconds(5);
        });
    }

    [Fact]
    public void Add_ShouldOnlyStartDependencies_WhenEntryIsAdded()
    {
        using (var sut = new SlimMemoryCache())
        {
            var first = new StartDependency(null);
            var second = new StartDependency(null);

            Assert.True(sut.Add("key", 1, first));
            Assert.False(sut.Add("key", 2, second));

            Assert.Equal(1, first.Started);
            Assert.Equal(0, second.Started);
            Assert.Equal(1, sut.Get("key"));
        }
    }

    [Fact]
    public void Add_ShouldNotKeepEntry_WhenDependencyFailsToStart()
    {
        using (var sut = new SlimMemoryCache())
        {
            Assert.Throws<InvalidOperationException>(() => sut.Add("key", 1, new StartDependency(new InvalidOperationException())));
            Assert.False(sut.Contains("key"));
        }
    }

    [Fact]
    public void Add_ShouldStopObservingDependencies_WhenLaterDependencyFailsToStart()
    {
        using (var sut = new SlimMemoryCache())
        {
            var started = new StartDependency(null);
            var failed = new StartDependency(new InvalidOperationException());
            var untouched = new StartDependency(null);

            Assert.Throws<InvalidOperationException>(() => sut.Add("key", 1, new[] { started, failed, untouched }));

            Assert.Empty(sut);
            Assert.Equal(1, started.Started);
            Assert.Equal(0, started.Subscribers);
            Assert.Equal(1, failed.Started);
            Assert.Equal(0, failed.Subscribers);
            Assert.Equal(0, untouched.Started);
            Assert.Equal(0, untouched.Subscribers);
        }
    }

    [Fact]
    public void Add_ShouldKeepEntryAddedByOthers_WhenDependencyFailsToStart()
    {
        using (var sut = new SlimMemoryCache())
        {
            var failed = new StartDependency(new InvalidOperationException(), () =>
            {
                sut.Remove("key");
                sut.Add("key", "other", DateTime.MaxValue);
            });

            Assert.Throws<InvalidOperationException>(() => sut.Add("key", "mine", failed));
            Assert.Equal("other", sut.Get("key"));
        }
    }

    [Fact]
    public void Add_ShouldKeepInvalidation_WhenSameEntryIsRejected()
    {
        using (var sut = new SlimMemoryCache())
        {
            var entry = new CacheEntry("key", 1);
            var invalidation = new CacheInvalidation(new[] { new StartDependency(null) });
            var rejected = new StartDependency(null);

            Assert.True(sut.Add(entry, invalidation));
            Assert.False(sut.Add(entry, new CacheInvalidation(new[] { rejected })));

            Assert.Same(invalidation, entry.Invalidation);
            Assert.Equal(0, rejected.Started);
        }
    }

    [Fact]
    public void Add_ShouldEnumerateDependencies_BeforeEntryIsVisible()
    {
        using (var sut = new SlimMemoryCache())
        {
            var enumerated = 0;
            var visible = true;

            Assert.True(sut.Add("key", 1, Enumerable.Range(0, 1).Select(_ =>
            {
                if (++enumerated == 1) { visible = sut.Contains("key"); }
                return (IDependency)new StartDependency(null);
            })));

            Assert.False(visible);
            Assert.True(sut.Contains("key"));
            Assert.Equal(1, enumerated);
        }
    }

    [Fact]
    public void Add_ShouldSucceed_WhenPreviousEnumerationOfDependenciesFailed()
    {
        using (var sut = new SlimMemoryCache())
        {
            var attempts = 0;
            var invalidation = new CacheInvalidation(Enumerable.Range(0, 1).Select(_ =>
            {
                if (++attempts == 1) { throw new InvalidOperationException(); }
                return (IDependency)new StartDependency(null);
            }));

            Assert.Throws<InvalidOperationException>(() => sut.Add(new CacheEntry("key", 1), invalidation));
            Assert.Empty(sut);
            Assert.True(sut.Add(new CacheEntry("key", 2), invalidation));
            Assert.Equal(2, sut.Get("key"));
        }
    }

    [Fact]
    public void Add_ShouldMonitorDependenciesAsOfInsertion_WhenListIsChanged()
    {
        using (var sut = new SlimMemoryCache())
        {
            var dependency = new StartDependency(null);
            var dependencies = new List<IDependency>();
            var invalidation = new CacheInvalidation(dependencies);

            dependencies.Add(dependency);
            sut.Add(new CacheEntry("key", 1), invalidation);
            dependencies.Clear();

            Assert.Equal(1, dependency.Started);
            Assert.True(sut.Contains("key"));
            dependency.HasChanged = true;
            Assert.False(sut.Contains("key"));
        }
    }

    [Fact]
    public void Add_ShouldKeepEntry_WhenReadBeforeDependencyHasStarted()
    {
        using (var sut = new SlimMemoryCache())
        {
            StartDependency dependency = null;
            object value = null;
            dependency = new StartDependency(null, () =>
            {
                value = sut.Get("key");
                dependency.HasChanged = false; // the state is not reliable until the dependency has started
            }) { HasChanged = true };

            Assert.True(sut.Add("key", 1, dependency));
            Assert.Equal(1, value);
            Assert.True(sut.Contains("key"));
        }
    }

    [Fact]
    public void Add_ShouldHonorStartedDependency_WhenNextDependencyIsStarting()
    {
        using (var sut = new SlimMemoryCache())
        {
            var found = true;
            var started = new StartDependency(null);
            var starting = new StartDependency(null, () =>
            {
                started.HasChanged = true;
                found = sut.Contains("key");
            });

            sut.Add("key", 1, new[] { started, starting });

            Assert.False(found);
        }
    }

    [Fact]
    public void Add_ShouldUseAcceptedInvalidation_WhenSameEntryIsAddedWhileEnumeratingDependencies()
    {
        using (var sut = new SlimMemoryCache())
        {
            var enumerated = 0;
            var entry = new CacheEntry("key", 1);
            var accepted = new StartDependency(null);
            var rejected = new StartDependency(null);

            Assert.False(sut.Add(entry, new CacheInvalidation(Enumerable.Range(0, 1).Select(_ =>
            {
                if (++enumerated == 1) { sut.Add(entry, new CacheInvalidation(new[] { accepted })); }
                return (IDependency)rejected;
            }))));

            Assert.Same(accepted, entry.Invalidation.Dependencies.Single());
            Assert.Equal(1, accepted.Started);
            Assert.Equal(0, rejected.Started);
        }
    }

    [Fact]
    public void Add_ShouldUseAcceptedInvalidation_WhenSameEntryIsAddedConcurrently()
    {
        for (var round = 0; round < 500; round++)
        {
            using (var sut = new SlimMemoryCache(o => o.EnableCleanup = false))
            using (var barrier = new Barrier(4))
            {
                var entry = new CacheEntry("key", 1);
                var dependencies = Enumerable.Range(0, 4).Select(_ => new StartDependency(null)).ToArray();
                var added = new bool[4];
                var threads = Enumerable.Range(0, 4).Select(i => new Thread(() =>
                {
                    barrier.SignalAndWait();
                    added[i] = sut.Add(entry, new CacheInvalidation(new[] { dependencies[i] }));
                })).ToList();

                threads.ForEach(thread => thread.Start());
                threads.ForEach(thread => thread.Join());

                Assert.Single(added, true);
                Assert.Same(dependencies[Array.IndexOf(added, true)], entry.Invalidation.Dependencies.Single());
                Assert.Equal(added.Select(b => b ? 1 : 0), dependencies.Select(dependency => dependency.Started));
            }
        }
    }

    [Fact]
    public void Add_ShouldMonitorAllDependencies_WhenSameEntryIsAddedAgainWhileStarting()
    {
        using (var sut = new SlimMemoryCache())
        {
            var entry = new CacheEntry("key", 1);
            var last = new StartDependency(null);
            var starting = new StartDependency(null, () =>
            {
                sut.Remove("key");
                sut.Add(entry, new CacheInvalidation(new[] { new StartDependency(null), last }));
            });

            sut.Add(entry, new CacheInvalidation(new[] { starting }));

            Assert.True(sut.Contains("key"));
            last.HasChanged = true;
            Assert.False(sut.Contains("key"));
        }
    }

    [Fact]
    public void Add_ShouldKeepSameEntryAddedAgain_WhenDependencyFailsToStart()
    {
        using (var sut = new SlimMemoryCache())
        {
            var entry = new CacheEntry("key", 1);
            var failed = new StartDependency(new InvalidOperationException(), () =>
            {
                sut.Remove("key");
                sut.Add(entry, new CacheInvalidation(DateTime.MaxValue));
            });

            Assert.Throws<InvalidOperationException>(() => sut.Add(entry, new CacheInvalidation(new[] { failed })));
            Assert.True(sut.Contains("key"));
        }
    }

    [Fact]
    public void Add_ShouldPreserveException_WhenDependencyFailsToStart()
    {
        using (var sut = new SlimMemoryCache())
        {
            var failure = new InvalidOperationException();

            Assert.Same(failure, Assert.Throws<InvalidOperationException>(() => sut.Add("key", 1, new[] { new StartDependency(null), new StartDependency(failure) })));
        }
    }

    private sealed class StartDependency : IDependency
    {
        private readonly Exception _failure;
        private readonly Action _starting;

        public StartDependency(Exception failure, Action starting = null)
        {
            _failure = failure;
            _starting = starting;
        }

        public event EventHandler<DependencyEventArgs> DependencyChanged
        {
            add { Subscribers++; }
            remove { Subscribers--; }
        }

        public int Started { get; private set; }

        public int Subscribers { get; private set; }

        public DateTime? UtcLastModified => null;

        public bool HasChanged { get; set; }

        public void Start()
        {
            Started++;
            _starting?.Invoke();
            if (_failure != null) { throw _failure; }
        }

        public Task StartAsync()
        {
            Start();
            return Task.CompletedTask;
        }
    }
}
