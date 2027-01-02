using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cuemon.Extensions.Runtime.Caching.Assets;
using Codebelt.Extensions.Xunit.Hosting;
using Cuemon.Runtime;
using Cuemon.Runtime.Caching;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Cuemon.Extensions.Runtime.Caching;
public class CacheEnumerableExtensionsTest : HostTest<ManagedHostFixture>
{
    private readonly SlimMemoryCache _cache;
    private readonly SlimMemoryCacheOptions _cacheOptions = new SlimMemoryCacheOptions();

    public CacheEnumerableExtensionsTest(ManagedHostFixture hostFixture, ITestOutputHelper output = null) : base(hostFixture, output)
    {
        _cache = hostFixture.Host.Services.GetRequiredService<SlimMemoryCache>();
    }

    [Fact]
    public void GetOrAdd_ShouldCacheAndReturnItemInOneGoUsingSlidingExpirationOfTenSeconds()
    {
        var items = 1000;
        var expires = TimeSpan.FromSeconds(10);
        var keys = Generate.RangeOf(items, i => Guid.NewGuid().ToString("N")).ToList();
        var bag = new ConcurrentBag<long>();

        // we use Parallel because we want to assure thread safety of the extension method
        Parallel.ForEach(keys, key =>
        {
            bag.Add(_cacheOptions.KeyProvider(key, CacheEntry.NoScope));
            var value = Generate.RandomString(5);
            Assert.Equal(value, _cache.GetOrAdd(key, expires, () => value));
        });

        Assert.Equal(items, _cache.Count());
        Assert.True(bag.OrderBy(l => l).SequenceEqual(_cache.Where(pair => pair.Value.Namespace == CacheEntry.NoScope).Select(pair => pair.Key).OrderBy(l => l))); // insure thread safety validation

        Thread.Sleep(TimeSpan.FromSeconds(11));

        Assert.Equal(0, _cache.Count());
    }

    [Fact]
    public void Memoize_ShouldCacheAndReturnFunctionDelegateUsingSlidingExpirationOfTenSeconds()
    {
        var expires = TimeSpan.FromSeconds(10);
        var timeSpans = new ConcurrentBag<TimeSpan>();
        var values = new ConcurrentBag<string>();

        // we use Parallel because we want to assure thread safety of the extension method
        Parallel.For(0, 1000, i =>
        {
            var value = new Func<string>(ExpensiveRandomString);
            var rs = _cache.Memoize(expires, value);
            var sw = Stopwatch.StartNew();
            values.Add(rs());
            sw.Stop();
            timeSpans.Add(sw.Elapsed);
        });

        var s = Assert.Single(values.Distinct());
        Assert.Equal(17, s.Length);
        Assert.True(Condition.IsPrime(s.Length));

        var turtle = timeSpans.Where(ts => ts > TimeSpan.FromSeconds(1)).ToList();
        var rabbit = timeSpans.Where(ts => ts < TimeSpan.FromSeconds(1)).ToList();

        foreach (var writeLockHit in turtle)
        {
            Assert.InRange(writeLockHit, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        }

        TestOutput.WriteLine($"Suspected hit-rate of PadLock: {turtle.Count}.");
        TestOutput.WriteLine($"The rest, {rabbit.Count}, had {rabbit.Count(ts => ts < TimeSpan.FromMilliseconds(25))} in expected range (<25ms).");
        TestOutput.WriteLine(s);

        foreach (var nonLockHit in rabbit)
        {
            Assert.InRange(nonLockHit, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        }

        Assert.Equal(1, _cache.Count(CacheEnumerableExtensions.MemoizationScope));

        Thread.Sleep(TimeSpan.FromSeconds(11));

        Assert.Equal(0, _cache.Count(CacheEnumerableExtensions.MemoizationScope));
    }

    [Fact]
    public void Memoize_ShouldCacheAndReturnFunctionDelegateHavingOneParameterUsingSlidingExpirationOfTenSeconds()
    {
        var expires = TimeSpan.FromSeconds(10);
        var timeSpans = new ConcurrentBag<TimeSpan>();
        var values = new ConcurrentBag<string>();

        // we use Parallel because we want to assure thread safety of the extension method
        Parallel.For(0, 1000, i =>
        {
            var value = new Func<int, string>(p1 =>
            {
                Thread.Sleep(TimeSpan.FromSeconds(1));
                return Generate.RandomString(p1);
            });
            var rs = _cache.Memoize(expires, value);
            var sw = Stopwatch.StartNew();
            values.Add(rs(3));
            sw.Stop();
            timeSpans.Add(sw.Elapsed);
        });

        var s = Assert.Single(values.Distinct());
        Assert.Equal(3, s.Length);
        Assert.True(Condition.IsPrime(s.Length));

        var turtle = timeSpans.Where(ts => ts > TimeSpan.FromSeconds(1)).ToList();
        var rabbit = timeSpans.Where(ts => ts < TimeSpan.FromSeconds(1)).ToList();

        foreach (var writeLockHit in turtle)
        {
            Assert.InRange(writeLockHit, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        }

        TestOutput.WriteLine($"Suspected hit-rate of PadLock: {turtle.Count}.");
        TestOutput.WriteLine($"The rest, {rabbit.Count}, had {rabbit.Count(ts => ts < TimeSpan.FromMilliseconds(25))} in expected range (<25ms).");
        TestOutput.WriteLine(s);

        foreach (var nonLockHit in rabbit)
        {
            Assert.InRange(nonLockHit, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        }

        Assert.Equal(1, _cache.Count(CacheEnumerableExtensions.MemoizationScope));

        Thread.Sleep(TimeSpan.FromSeconds(11));

        Assert.Equal(0, _cache.Count(CacheEnumerableExtensions.MemoizationScope));
    }

    [Fact]
    public void Memoize_ShouldCacheAndReturnFunctionDelegateHavingTwoParameterUsingSlidingExpirationOfTenSeconds()
    {
        var expires = TimeSpan.FromSeconds(10);
        var timeSpans = new ConcurrentBag<TimeSpan>();
        var values = new ConcurrentBag<string>();

        // we use Parallel because we want to assure thread safety of the extension method
        Parallel.For(0, 1000, i =>
        {
            var value = new Func<int, int, string>((p1, p2) =>
            {
                Thread.Sleep(TimeSpan.FromSeconds(1));
                return Generate.RandomString(p1 + p2);
            });
            var rs = _cache.Memoize(expires, value);
            var sw = Stopwatch.StartNew();
            values.Add(rs(1, 1));
            sw.Stop();
            timeSpans.Add(sw.Elapsed);
        });

        var s = Assert.Single(values.Distinct());
        Assert.Equal(2, s.Length);
        Assert.True(Condition.IsPrime(s.Length));

        var turtle = timeSpans.Where(ts => ts > TimeSpan.FromSeconds(1)).ToList();
        var rabbit = timeSpans.Where(ts => ts < TimeSpan.FromSeconds(1)).ToList();

        foreach (var writeLockHit in turtle)
        {
            Assert.InRange(writeLockHit, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        }

        TestOutput.WriteLine($"Suspected hit-rate of PadLock: {turtle.Count}.");
        TestOutput.WriteLine($"The rest, {rabbit.Count}, had {rabbit.Count(ts => ts < TimeSpan.FromMilliseconds(25))} in expected range (<25ms).");
        TestOutput.WriteLine(s);

        foreach (var nonLockHit in rabbit)
        {
            Assert.InRange(nonLockHit, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        }

        Assert.Equal(1, _cache.Count(CacheEnumerableExtensions.MemoizationScope));

        Thread.Sleep(TimeSpan.FromSeconds(11));

        Assert.Equal(0, _cache.Count(CacheEnumerableExtensions.MemoizationScope));
    }

    [Fact]
    public void Memoize_ShouldCacheAndReturnFunctionDelegateHavingThreeParameterUsingSlidingExpirationOfTenSeconds()
    {
        var expires = TimeSpan.FromSeconds(10);
        var timeSpans = new ConcurrentBag<TimeSpan>();
        var values = new ConcurrentBag<string>();

        // we use Parallel because we want to assure thread safety of the extension method
        Parallel.For(0, 1000, i =>
        {
            var value = new Func<int, int, int, string>((p1, p2, p3) =>
            {
                Thread.Sleep(TimeSpan.FromSeconds(1));
                return Generate.RandomString(p1 + p2 + p3);
            });
            var rs = _cache.Memoize(expires, value);
            var sw = Stopwatch.StartNew();
            values.Add(rs(1, 1, 3));
            sw.Stop();
            timeSpans.Add(sw.Elapsed);
        });

        var s = Assert.Single(values.Distinct());
        Assert.Equal(5, s.Length);
        Assert.True(Condition.IsPrime(s.Length));

        var turtle = timeSpans.Where(ts => ts > TimeSpan.FromSeconds(1)).ToList();
        var rabbit = timeSpans.Where(ts => ts < TimeSpan.FromSeconds(1)).ToList();

        foreach (var writeLockHit in turtle)
        {
            Assert.InRange(writeLockHit, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        }

        TestOutput.WriteLine($"Suspected hit-rate of PadLock: {turtle.Count}.");
        TestOutput.WriteLine($"The rest, {rabbit.Count}, had {rabbit.Count(ts => ts < TimeSpan.FromMilliseconds(25))} in expected range (<25ms).");
        TestOutput.WriteLine(s);

        foreach (var nonLockHit in rabbit)
        {
            Assert.InRange(nonLockHit, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        }

        Assert.Equal(1, _cache.Count(CacheEnumerableExtensions.MemoizationScope));

        Thread.Sleep(TimeSpan.FromSeconds(11));

        Assert.Equal(0, _cache.Count(CacheEnumerableExtensions.MemoizationScope));
    }

    [Fact]
    public void Memoize_ShouldCacheAndReturnFunctionDelegateHavingFourParameterUsingSlidingExpirationOfTenSeconds()
    {
        var expires = TimeSpan.FromSeconds(10);
        var timeSpans = new ConcurrentBag<TimeSpan>();
        var values = new ConcurrentBag<string>();

        // we use Parallel because we want to assure thread safety of the extension method
        Parallel.For(0, 1000, i =>
        {
            var value = new Func<int, int, int, int, string>((p1, p2, p3, p4) =>
            {
                Thread.Sleep(TimeSpan.FromSeconds(1));
                return Generate.RandomString(p1 + p2 + p3 + p4);
            });
            var rs = _cache.Memoize(expires, value);
            var sw = Stopwatch.StartNew();
            values.Add(rs(1, 1, 3, 2));
            sw.Stop();
            timeSpans.Add(sw.Elapsed);
        });

        var s = Assert.Single(values.Distinct());
        Assert.Equal(7, s.Length);
        Assert.True(Condition.IsPrime(s.Length));

        var turtle = timeSpans.Where(ts => ts > TimeSpan.FromSeconds(1)).ToList();
        var rabbit = timeSpans.Where(ts => ts < TimeSpan.FromSeconds(1)).ToList();

        foreach (var writeLockHit in turtle)
        {
            Assert.InRange(writeLockHit, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        }

        TestOutput.WriteLine($"Suspected hit-rate of PadLock: {turtle.Count}.");
        TestOutput.WriteLine($"The rest, {rabbit.Count}, had {rabbit.Count(ts => ts < TimeSpan.FromMilliseconds(25))} in expected range (<25ms).");
        TestOutput.WriteLine(s);

        foreach (var nonLockHit in rabbit)
        {
            Assert.InRange(nonLockHit, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        }

        Assert.Equal(1, _cache.Count(CacheEnumerableExtensions.MemoizationScope));

        Thread.Sleep(TimeSpan.FromSeconds(11));

        Assert.Equal(0, _cache.Count(CacheEnumerableExtensions.MemoizationScope));
    }

    [Fact]
    public void Memoize_ShouldCacheAndReturnFunctionDelegateHavingFiveParameterUsingSlidingExpirationOfTenSeconds()
    {
        var expires = TimeSpan.FromSeconds(10);
        var timeSpans = new ConcurrentBag<TimeSpan>();
        var values = new ConcurrentBag<string>();

        // we use Parallel because we want to assure thread safety of the extension method
        Parallel.For(0, 1000, i =>
        {
            var value = new Func<byte, int, int, int, int, string>((p1, p2, p3, p4, p5) =>
            {
                Thread.Sleep(TimeSpan.FromSeconds(1));
                return Generate.RandomString(p1 + p2 + p3 + p4 + p5);
            });
            var rs = _cache.Memoize(expires, value);
            var sw = Stopwatch.StartNew();
            values.Add(rs(1, 1, 3, 2, 4));
            sw.Stop();
            timeSpans.Add(sw.Elapsed);
        });

        var s = Assert.Single(values.Distinct());
        Assert.Equal(11, s.Length);
        Assert.True(Condition.IsPrime(s.Length));

        var turtle = timeSpans.Where(ts => ts > TimeSpan.FromSeconds(1)).ToList();
        var rabbit = timeSpans.Where(ts => ts < TimeSpan.FromSeconds(1)).ToList();

        foreach (var writeLockHit in turtle)
        {
            Assert.InRange(writeLockHit, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        }

        TestOutput.WriteLine($"Suspected hit-rate of PadLock: {turtle.Count}.");
        TestOutput.WriteLine($"The rest, {rabbit.Count}, had {rabbit.Count(ts => ts < TimeSpan.FromMilliseconds(25))} in expected range (<25ms).");
        TestOutput.WriteLine(s);

        foreach (var nonLockHit in rabbit)
        {
            Assert.InRange(nonLockHit, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        }

        Assert.Equal(1, _cache.Count(CacheEnumerableExtensions.MemoizationScope));

        Thread.Sleep(TimeSpan.FromSeconds(11));

        Assert.Equal(0, _cache.Count(CacheEnumerableExtensions.MemoizationScope));
    }

    [Fact]
    public void Memoize_ShouldCacheAndReturnFunctionDelegateUsingAbsoluteExpirationOfTenSeconds()
    {
        var expires = DateTime.UtcNow.AddSeconds(10);
        var timeSpans = new ConcurrentBag<TimeSpan>();
        var values = new ConcurrentBag<string>();

        // we use Parallel because we want to assure thread safety of the extension method
        Parallel.For(0, 1000, i =>
        {
            var value = new Func<string>(ExpensiveRandomString);
            var rs = _cache.Memoize(expires, value);
            var sw = Stopwatch.StartNew();
            values.Add(rs());
            sw.Stop();
            timeSpans.Add(sw.Elapsed);
        });

        var s = Assert.Single(values.Distinct());
        Assert.Equal(17, s.Length);
        Assert.True(Condition.IsPrime(s.Length));

        var turtle = timeSpans.Where(ts => ts > TimeSpan.FromSeconds(1)).ToList();
        var rabbit = timeSpans.Where(ts => ts < TimeSpan.FromSeconds(1)).ToList();

        foreach (var writeLockHit in turtle)
        {
            Assert.InRange(writeLockHit, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        }

        TestOutput.WriteLine($"Suspected hit-rate of PadLock: {turtle.Count}.");
        TestOutput.WriteLine($"The rest, {rabbit.Count}, had {rabbit.Count(ts => ts < TimeSpan.FromMilliseconds(25))} in expected range (<25ms).");
        TestOutput.WriteLine(s);

        foreach (var nonLockHit in rabbit)
        {
            Assert.InRange(nonLockHit, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        }

        Assert.Equal(1, _cache.Count(CacheEnumerableExtensions.MemoizationScope));

        Thread.Sleep(TimeSpan.FromSeconds(11));

        Assert.Equal(0, _cache.Count(CacheEnumerableExtensions.MemoizationScope));
    }

    [Fact]
    public void Memoize_ShouldCacheAndReturnFunctionDelegateHavingOneParameterUsingAbsoluteExpirationOfTenSeconds()
    {
        var expires = DateTime.UtcNow.AddSeconds(10);
        var timeSpans = new ConcurrentBag<TimeSpan>();
        var values = new ConcurrentBag<string>();

        // we use Parallel because we want to assure thread safety of the extension method
        Parallel.For(0, 1000, i =>
        {
            var value = new Func<int, string>(p1 =>
            {
                Thread.Sleep(TimeSpan.FromSeconds(1));
                return Generate.RandomString(p1);
            });
            var rs = _cache.Memoize(expires, value);
            var sw = Stopwatch.StartNew();
            values.Add(rs(3));
            sw.Stop();
            timeSpans.Add(sw.Elapsed);
        });

        var s = Assert.Single(values.Distinct());
        Assert.Equal(3, s.Length);
        Assert.True(Condition.IsPrime(s.Length));

        var turtle = timeSpans.Where(ts => ts > TimeSpan.FromSeconds(1)).ToList();
        var rabbit = timeSpans.Where(ts => ts < TimeSpan.FromSeconds(1)).ToList();

        foreach (var writeLockHit in turtle)
        {
            Assert.InRange(writeLockHit, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        }

        TestOutput.WriteLine($"Suspected hit-rate of PadLock: {turtle.Count}.");
        TestOutput.WriteLine($"The rest, {rabbit.Count}, had {rabbit.Count(ts => ts < TimeSpan.FromMilliseconds(25))} in expected range (<25ms).");
        TestOutput.WriteLine(s);

        foreach (var nonLockHit in rabbit)
        {
            Assert.InRange(nonLockHit, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        }

        Assert.Equal(1, _cache.Count(CacheEnumerableExtensions.MemoizationScope));

        Thread.Sleep(TimeSpan.FromSeconds(11));

        Assert.Equal(0, _cache.Count(CacheEnumerableExtensions.MemoizationScope));
    }

    [Fact]
    public void Memoize_ShouldCacheAndReturnFunctionDelegateHavingTwoParameterUsingAbsoluteExpirationOfTenSeconds()
    {
        var expires = DateTime.UtcNow.AddSeconds(10);
        var timeSpans = new ConcurrentBag<TimeSpan>();
        var values = new ConcurrentBag<string>();

        // we use Parallel because we want to assure thread safety of the extension method
        Parallel.For(0, 1000, i =>
        {
            var value = new Func<int, int, string>((p1, p2) =>
            {
                Thread.Sleep(TimeSpan.FromSeconds(1));
                return Generate.RandomString(p1 + p2);
            });
            var rs = _cache.Memoize(expires, value);
            var sw = Stopwatch.StartNew();
            values.Add(rs(1, 1));
            sw.Stop();
            timeSpans.Add(sw.Elapsed);
        });

        var s = Assert.Single(values.Distinct());
        Assert.Equal(2, s.Length);
        Assert.True(Condition.IsPrime(s.Length));

        var turtle = timeSpans.Where(ts => ts > TimeSpan.FromSeconds(1)).ToList();
        var rabbit = timeSpans.Where(ts => ts < TimeSpan.FromSeconds(1)).ToList();

        foreach (var writeLockHit in turtle)
        {
            Assert.InRange(writeLockHit, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        }

        TestOutput.WriteLine($"Suspected hit-rate of PadLock: {turtle.Count}.");
        TestOutput.WriteLine($"The rest, {rabbit.Count}, had {rabbit.Count(ts => ts < TimeSpan.FromMilliseconds(25))} in expected range (<25ms).");
        TestOutput.WriteLine(s);

        foreach (var nonLockHit in rabbit)
        {
            Assert.InRange(nonLockHit, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        }

        Assert.Equal(1, _cache.Count(CacheEnumerableExtensions.MemoizationScope));

        Thread.Sleep(TimeSpan.FromSeconds(11));

        Assert.Equal(0, _cache.Count(CacheEnumerableExtensions.MemoizationScope));
    }

    [Fact]
    public void Memoize_ShouldCacheAndReturnFunctionDelegateHavingThreeParameterUsingAbsoluteExpirationOfTenSeconds()
    {
        var expires = DateTime.UtcNow.AddSeconds(10);
        var timeSpans = new ConcurrentBag<TimeSpan>();
        var values = new ConcurrentBag<string>();

        // we use Parallel because we want to assure thread safety of the extension method
        Parallel.For(0, 1000, i =>
        {
            var value = new Func<int, int, int, string>((p1, p2, p3) =>
            {
                Thread.Sleep(TimeSpan.FromSeconds(1));
                return Generate.RandomString(p1 + p2 + p3);
            });
            var rs = _cache.Memoize(expires, value);
            var sw = Stopwatch.StartNew();
            values.Add(rs(1, 1, 3));
            sw.Stop();
            timeSpans.Add(sw.Elapsed);
        });

        var s = Assert.Single(values.Distinct());
        Assert.Equal(5, s.Length);
        Assert.True(Condition.IsPrime(s.Length));

        var turtle = timeSpans.Where(ts => ts > TimeSpan.FromSeconds(1)).ToList();
        var rabbit = timeSpans.Where(ts => ts < TimeSpan.FromSeconds(1)).ToList();

        foreach (var writeLockHit in turtle)
        {
            Assert.InRange(writeLockHit, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        }

        TestOutput.WriteLine($"Suspected hit-rate of PadLock: {turtle.Count}.");
        TestOutput.WriteLine($"The rest, {rabbit.Count}, had {rabbit.Count(ts => ts < TimeSpan.FromMilliseconds(25))} in expected range (<25ms).");
        TestOutput.WriteLine(s);

        foreach (var nonLockHit in rabbit)
        {
            Assert.InRange(nonLockHit, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        }

        Assert.Equal(1, _cache.Count(CacheEnumerableExtensions.MemoizationScope));

        Thread.Sleep(TimeSpan.FromSeconds(11));

        Assert.Equal(0, _cache.Count(CacheEnumerableExtensions.MemoizationScope));
    }

    [Fact]
    public void Memoize_ShouldCacheAndReturnFunctionDelegateHavingFourParameterUsingAbsoluteExpirationOfTenSeconds()
    {
        var expires = DateTime.UtcNow.AddSeconds(10);
        var timeSpans = new ConcurrentBag<TimeSpan>();
        var values = new ConcurrentBag<string>();

        // we use Parallel because we want to assure thread safety of the extension method
        Parallel.For(0, 1000, i =>
        {
            var value = new Func<int, int, int, int, string>((p1, p2, p3, p4) =>
            {
                Thread.Sleep(TimeSpan.FromSeconds(1));
                return Generate.RandomString(p1 + p2 + p3 + p4);
            });
            var rs = _cache.Memoize(expires, value);
            var sw = Stopwatch.StartNew();
            values.Add(rs(1, 1, 3, 2));
            sw.Stop();
            timeSpans.Add(sw.Elapsed);
        });

        var s = Assert.Single(values.Distinct());
        Assert.Equal(7, s.Length);
        Assert.True(Condition.IsPrime(s.Length));

        var turtle = timeSpans.Where(ts => ts > TimeSpan.FromSeconds(1)).ToList();
        var rabbit = timeSpans.Where(ts => ts < TimeSpan.FromSeconds(1)).ToList();

        foreach (var writeLockHit in turtle)
        {
            Assert.InRange(writeLockHit, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        }

        TestOutput.WriteLine($"Suspected hit-rate of PadLock: {turtle.Count}.");
        TestOutput.WriteLine($"The rest, {rabbit.Count}, had {rabbit.Count(ts => ts < TimeSpan.FromMilliseconds(25))} in expected range (<25ms).");
        TestOutput.WriteLine(s);

        foreach (var nonLockHit in rabbit)
        {
            Assert.InRange(nonLockHit, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        }

        Assert.Equal(1, _cache.Count(CacheEnumerableExtensions.MemoizationScope));

        Thread.Sleep(TimeSpan.FromSeconds(11));

        Assert.Equal(0, _cache.Count(CacheEnumerableExtensions.MemoizationScope));
    }

    [Fact]
    public void Memoize_ShouldCacheAndReturnFunctionDelegateHavingFiveParameterUsingAbsoluteExpirationOfTenSeconds()
    {
        var expires = DateTime.UtcNow.AddSeconds(10);
        var timeSpans = new ConcurrentBag<TimeSpan>();
        var values = new ConcurrentBag<string>();

        // we use Parallel because we want to assure thread safety of the extension method
        Parallel.For(0, 1000, i =>
        {
            var value = new Func<byte, int, int, int, int, string>((p1, p2, p3, p4, p5) =>
            {
                Thread.Sleep(TimeSpan.FromSeconds(1));
                return Generate.RandomString(p1 + p2 + p3 + p4 + p5);
            });
            var rs = _cache.Memoize(expires, value);
            var sw = Stopwatch.StartNew();
            values.Add(rs(1, 1, 3, 2, 4));
            sw.Stop();
            timeSpans.Add(sw.Elapsed);
        });

        var s = Assert.Single(values.Distinct());
        Assert.Equal(11, s.Length);
        Assert.True(Condition.IsPrime(s.Length));

        var turtle = timeSpans.Where(ts => ts > TimeSpan.FromSeconds(1)).ToList();
        var rabbit = timeSpans.Where(ts => ts < TimeSpan.FromSeconds(1)).ToList();

        foreach (var writeLockHit in turtle)
        {
            Assert.InRange(writeLockHit, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        }

        TestOutput.WriteLine($"Suspected hit-rate of PadLock: {turtle.Count}.");
        TestOutput.WriteLine($"The rest, {rabbit.Count}, had {rabbit.Count(ts => ts < TimeSpan.FromMilliseconds(25))} in expected range (<25ms).");
        TestOutput.WriteLine(s);

        foreach (var nonLockHit in rabbit)
        {
            Assert.InRange(nonLockHit, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        }

        Assert.Equal(1, _cache.Count(CacheEnumerableExtensions.MemoizationScope));

        Thread.Sleep(TimeSpan.FromSeconds(11));

        Assert.Equal(0, _cache.Count(CacheEnumerableExtensions.MemoizationScope));
    }

    [Fact]
    public void Memoize_ShouldCacheAndReturnFunctionDelegateUsingDependencyExpirationOfTenSeconds()
    {
        var expires = new Func<CountdownDependency>(() => new CountdownDependency(TimeSpan.FromSeconds(10)));
        var timeSpans = new ConcurrentBag<TimeSpan>();
        var values = new ConcurrentBag<string>();

        // we use Parallel because we want to assure thread safety of the extension method
        Parallel.For(0, 1000, i =>
        {
            var value = new Func<string>(ExpensiveRandomString);
            var rs = _cache.Memoize(expires(), value);
            var sw = Stopwatch.StartNew();
            values.Add(rs());
            sw.Stop();
            timeSpans.Add(sw.Elapsed);
        });

        var s = Assert.Single(values.Distinct());
        Assert.Equal(17, s.Length);
        Assert.True(Condition.IsPrime(s.Length));

        var turtle = timeSpans.Where(ts => ts > TimeSpan.FromSeconds(1)).ToList();
        var rabbit = timeSpans.Where(ts => ts < TimeSpan.FromSeconds(1)).ToList();

        foreach (var writeLockHit in turtle)
        {
            Assert.InRange(writeLockHit, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        }

        TestOutput.WriteLine($"Suspected hit-rate of PadLock: {turtle.Count}.");
        TestOutput.WriteLine($"The rest, {rabbit.Count}, had {rabbit.Count(ts => ts < TimeSpan.FromMilliseconds(25))} in expected range (<25ms).");
        TestOutput.WriteLine(s);

        foreach (var nonLockHit in rabbit)
        {
            Assert.InRange(nonLockHit, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        }

        Assert.Equal(1, _cache.Count(CacheEnumerableExtensions.MemoizationScope));

        Thread.Sleep(TimeSpan.FromSeconds(11));

        Assert.Equal(0, _cache.Count(CacheEnumerableExtensions.MemoizationScope));
    }

    [Fact]
    public void Memoize_ShouldCacheAndReturnFunctionDelegateHavingOneParameterUsingDependencyExpirationOfTenSeconds()
    {
        var expires = new Func<CountdownDependency>(() => new CountdownDependency(TimeSpan.FromSeconds(10)));
        var timeSpans = new ConcurrentBag<TimeSpan>();
        var values = new ConcurrentBag<string>();

        // we use Parallel because we want to assure thread safety of the extension method
        Parallel.For(0, 1000, i =>
        {
            var value = new Func<int, string>(p1 =>
            {
                Thread.Sleep(TimeSpan.FromSeconds(1));
                return Generate.RandomString(p1);
            });
            var rs = _cache.Memoize(expires(), value);
            var sw = Stopwatch.StartNew();
            values.Add(rs(3));
            sw.Stop();
            timeSpans.Add(sw.Elapsed);
        });

        var s = Assert.Single(values.Distinct());
        Assert.Equal(3, s.Length);
        Assert.True(Condition.IsPrime(s.Length));

        var turtle = timeSpans.Where(ts => ts > TimeSpan.FromSeconds(1)).ToList();
        var rabbit = timeSpans.Where(ts => ts < TimeSpan.FromSeconds(1)).ToList();

        foreach (var writeLockHit in turtle)
        {
            Assert.InRange(writeLockHit, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        }

        TestOutput.WriteLine($"Suspected hit-rate of PadLock: {turtle.Count}.");
        TestOutput.WriteLine($"The rest, {rabbit.Count}, had {rabbit.Count(ts => ts < TimeSpan.FromMilliseconds(25))} in expected range (<25ms).");
        TestOutput.WriteLine(s);

        foreach (var nonLockHit in rabbit)
        {
            Assert.InRange(nonLockHit, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        }

        Assert.Equal(1, _cache.Count(CacheEnumerableExtensions.MemoizationScope));

        Thread.Sleep(TimeSpan.FromSeconds(11));

        Assert.Equal(0, _cache.Count(CacheEnumerableExtensions.MemoizationScope));
    }

    [Fact]
    public void Memoize_ShouldCacheAndReturnFunctionDelegateHavingTwoParameterUsingDependencyExpirationOfTenSeconds()
    {
        var expires = new Func<CountdownDependency>(() => new CountdownDependency(TimeSpan.FromSeconds(10)));
        var timeSpans = new ConcurrentBag<TimeSpan>();
        var values = new ConcurrentBag<string>();

        // we use Parallel because we want to assure thread safety of the extension method
        Parallel.For(0, 1000, i =>
        {
            var value = new Func<int, int, string>((p1, p2) =>
            {
                Thread.Sleep(TimeSpan.FromSeconds(1));
                return Generate.RandomString(p1 + p2);
            });
            var rs = _cache.Memoize(expires(), value);
            var sw = Stopwatch.StartNew();
            values.Add(rs(1, 1));
            sw.Stop();
            timeSpans.Add(sw.Elapsed);
        });

        var s = Assert.Single(values.Distinct());
        Assert.Equal(2, s.Length);
        Assert.True(Condition.IsPrime(s.Length));

        var turtle = timeSpans.Where(ts => ts > TimeSpan.FromSeconds(1)).ToList();
        var rabbit = timeSpans.Where(ts => ts < TimeSpan.FromSeconds(1)).ToList();

        foreach (var writeLockHit in turtle)
        {
            Assert.InRange(writeLockHit, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        }

        TestOutput.WriteLine($"Suspected hit-rate of PadLock: {turtle.Count}.");
        TestOutput.WriteLine($"The rest, {rabbit.Count}, had {rabbit.Count(ts => ts < TimeSpan.FromMilliseconds(25))} in expected range (<25ms).");
        TestOutput.WriteLine(s);

        foreach (var nonLockHit in rabbit)
        {
            Assert.InRange(nonLockHit, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        }

        Assert.Equal(1, _cache.Count(CacheEnumerableExtensions.MemoizationScope));

        Thread.Sleep(TimeSpan.FromSeconds(11));

        Assert.Equal(0, _cache.Count(CacheEnumerableExtensions.MemoizationScope));
    }

    [Fact]
    public void Memoize_ShouldCacheAndReturnFunctionDelegateHavingThreeParameterUsingDependencyExpirationOfTenSeconds()
    {
        var expires = new Func<CountdownDependency>(() => new CountdownDependency(TimeSpan.FromSeconds(10)));
        var timeSpans = new ConcurrentBag<TimeSpan>();
        var values = new ConcurrentBag<string>();

        // we use Parallel because we want to assure thread safety of the extension method
        Parallel.For(0, 1000, i =>
        {
            var value = new Func<int, int, int, string>((p1, p2, p3) =>
            {
                Thread.Sleep(TimeSpan.FromSeconds(1));
                return Generate.RandomString(p1 + p2 + p3);
            });
            var rs = _cache.Memoize(expires(), value);
            var sw = Stopwatch.StartNew();
            values.Add(rs(1, 1, 3));
            sw.Stop();
            timeSpans.Add(sw.Elapsed);
        });

        var s = Assert.Single(values.Distinct());
        Assert.Equal(5, s.Length);
        Assert.True(Condition.IsPrime(s.Length));

        var turtle = timeSpans.Where(ts => ts > TimeSpan.FromSeconds(1)).ToList();
        var rabbit = timeSpans.Where(ts => ts < TimeSpan.FromSeconds(1)).ToList();

        foreach (var writeLockHit in turtle)
        {
            Assert.InRange(writeLockHit, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        }

        TestOutput.WriteLine($"Suspected hit-rate of PadLock: {turtle.Count}.");
        TestOutput.WriteLine($"The rest, {rabbit.Count}, had {rabbit.Count(ts => ts < TimeSpan.FromMilliseconds(25))} in expected range (<25ms).");
        TestOutput.WriteLine(s);

        foreach (var nonLockHit in rabbit)
        {
            Assert.InRange(nonLockHit, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        }

        Assert.Equal(1, _cache.Count(CacheEnumerableExtensions.MemoizationScope));

        Thread.Sleep(TimeSpan.FromSeconds(11));

        Assert.Equal(0, _cache.Count(CacheEnumerableExtensions.MemoizationScope));
    }

    [Fact]
    public void Memoize_ShouldCacheAndReturnFunctionDelegateHavingFourParameterUsingDependencyExpirationOfTenSeconds()
    {
        var expires = new Func<CountdownDependency>(() => new CountdownDependency(TimeSpan.FromSeconds(10)));
        var timeSpans = new ConcurrentBag<TimeSpan>();
        var values = new ConcurrentBag<string>();

        // we use Parallel because we want to assure thread safety of the extension method
        Parallel.For(0, 1000, i =>
        {
            var value = new Func<int, int, int, int, string>((p1, p2, p3, p4) =>
            {
                Thread.Sleep(TimeSpan.FromSeconds(1));
                return Generate.RandomString(p1 + p2 + p3 + p4);
            });
            var rs = _cache.Memoize(expires(), value);
            var sw = Stopwatch.StartNew();
            values.Add(rs(1, 1, 3, 2));
            sw.Stop();
            timeSpans.Add(sw.Elapsed);
        });

        var s = Assert.Single(values.Distinct());
        Assert.Equal(7, s.Length);
        Assert.True(Condition.IsPrime(s.Length));

        var turtle = timeSpans.Where(ts => ts > TimeSpan.FromSeconds(1)).ToList();
        var rabbit = timeSpans.Where(ts => ts < TimeSpan.FromSeconds(1)).ToList();

        foreach (var writeLockHit in turtle)
        {
            Assert.InRange(writeLockHit, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        }

        TestOutput.WriteLine($"Suspected hit-rate of PadLock: {turtle.Count}.");
        TestOutput.WriteLine($"The rest, {rabbit.Count}, had {rabbit.Count(ts => ts < TimeSpan.FromMilliseconds(25))} in expected range (<25ms).");
        TestOutput.WriteLine(s);

        foreach (var nonLockHit in rabbit)
        {
            Assert.InRange(nonLockHit, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        }

        Assert.Equal(1, _cache.Count(CacheEnumerableExtensions.MemoizationScope));

        Thread.Sleep(TimeSpan.FromSeconds(11));

        Assert.Equal(0, _cache.Count(CacheEnumerableExtensions.MemoizationScope));
    }

    [Fact]
    public void Memoize_ShouldCacheAndReturnFunctionDelegateHavingFiveParameterUsingDependencyExpirationOfTenSeconds()
    {
        var expires = new Func<CountdownDependency>(() => new CountdownDependency(TimeSpan.FromSeconds(10)));
        var timeSpans = new ConcurrentBag<TimeSpan>();
        var values = new ConcurrentBag<string>();

        // we use Parallel because we want to assure thread safety of the extension method
        Parallel.For(0, 1000, i =>
        {
            var value = new Func<byte, int, int, int, int, string>((p1, p2, p3, p4, p5) =>
            {
                Thread.Sleep(TimeSpan.FromSeconds(1));
                return Generate.RandomString(p1 + p2 + p3 + p4 + p5);
            });
            var rs = _cache.Memoize(expires(), value);
            var sw = Stopwatch.StartNew();
            values.Add(rs(1, 1, 3, 2, 4));
            sw.Stop();
            timeSpans.Add(sw.Elapsed);
        });

        var s = Assert.Single(values.Distinct());
        Assert.Equal(11, s.Length);
        Assert.True(Condition.IsPrime(s.Length));

        var turtle = timeSpans.Where(ts => ts > TimeSpan.FromSeconds(1)).ToList();
        var rabbit = timeSpans.Where(ts => ts < TimeSpan.FromSeconds(1)).ToList();

        foreach (var writeLockHit in turtle)
        {
            Assert.InRange(writeLockHit, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5));
        }

        TestOutput.WriteLine($"Suspected hit-rate of PadLock: {turtle.Count}.");
        TestOutput.WriteLine($"The rest, {rabbit.Count}, had {rabbit.Count(ts => ts < TimeSpan.FromMilliseconds(25))} in expected range (<25ms).");
        TestOutput.WriteLine(s);

        foreach (var nonLockHit in rabbit)
        {
            Assert.InRange(nonLockHit, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        }

        Assert.Equal(1, _cache.Count(CacheEnumerableExtensions.MemoizationScope));

        Thread.Sleep(TimeSpan.FromSeconds(11));

        Assert.Equal(0, _cache.Count(CacheEnumerableExtensions.MemoizationScope));
    }

    [Fact]
    public void GetOrAdd_ShouldUseDependencyOverload_AndReturnCachedValue()
    {
        var cache = CreateCacheForExtensionTests();
        var key = Generate.RandomString(16);
        var dependency = new PassiveDependency();
        var factoryCalls = 0;

        var first = cache.GetOrAdd(key, dependency, () =>
        {
            factoryCalls++;
            return "alpha";
        });
        var second = cache.GetOrAdd(key, dependency, () =>
        {
            factoryCalls++;
            return "beta";
        });

        Assert.Equal("alpha", first);
        Assert.Equal("alpha", second);
        Assert.Equal(1, factoryCalls);
        Assert.True(cache.Contains(key));
    }

    [Fact]
    public void GetOrAdd_ShouldUseDependenciesOverload_AndReturnCachedValue()
    {
        var cache = CreateCacheForExtensionTests();
        var key = Generate.RandomString(16);
        var dependencies = CreateDependencies();
        var factoryCalls = 0;

        var first = cache.GetOrAdd(key, dependencies, () =>
        {
            factoryCalls++;
            return 42;
        });
        var second = cache.GetOrAdd(key, dependencies, () =>
        {
            factoryCalls++;
            return 84;
        });

        Assert.Equal(42, first);
        Assert.Equal(42, second);
        Assert.Equal(1, factoryCalls);
        Assert.True(cache.Contains(key));
    }

    [Fact]
    public void GetOrAdd_ShouldUseInvalidationOverload_AndReturnCachedValueOnCacheHit()
    {
        var cache = CreateCacheForExtensionTests();
        var key = Generate.RandomString(16);
        var invalidation = new CacheInvalidation(TimeSpan.FromMinutes(1));
        var factoryCalls = 0;

        var first = cache.GetOrAdd(key, invalidation, () =>
        {
            factoryCalls++;
            return Guid.Empty;
        });
        var second = cache.GetOrAdd(key, invalidation, () =>
        {
            factoryCalls++;
            return Guid.NewGuid();
        });

        Assert.Equal(Guid.Empty, first);
        Assert.Equal(Guid.Empty, second);
        Assert.Equal(1, factoryCalls);
        Assert.True(cache.Contains(key));
    }

    [Fact]
    public void GetOrAdd_ShouldThrowArgumentNullException_WhenCacheIsNull()
    {
        var invalidation = new CacheInvalidation(TimeSpan.FromMinutes(1));
        var exception = Assert.Throws<ArgumentNullException>(() => CacheEnumerableExtensions.GetOrAdd<long, string>(null, "key", "scope", invalidation, () => "value"));

        Assert.Equal("cache", exception.ParamName);
    }

    [Fact]
    public void GetOrAdd_ShouldThrowArgumentNullException_WhenKeyIsNull()
    {
        var cache = CreateCacheForExtensionTests();
        var invalidation = new CacheInvalidation(TimeSpan.FromMinutes(1));
        var exception = Assert.Throws<ArgumentNullException>(() => cache.GetOrAdd(null, "scope", invalidation, () => "value"));

        Assert.Equal("key", exception.ParamName);
    }

    [Fact]
    public void GetOrAdd_ShouldThrowArgumentNullException_WhenInvalidationIsNull()
    {
        var cache = CreateCacheForExtensionTests();
        var exception = Assert.Throws<ArgumentNullException>(() => CacheEnumerableExtensions.GetOrAdd<long, string>(cache, "key", "scope", (CacheInvalidation)null, () => "value"));

        Assert.Equal("invalidation", exception.ParamName);
    }

    [Fact]
    public void GetOrAdd_ShouldThrowArgumentNullException_WhenValueFactoryIsNull()
    {
        var cache = CreateCacheForExtensionTests();
        var invalidation = new CacheInvalidation(TimeSpan.FromMinutes(1));
        var exception = Assert.Throws<ArgumentNullException>(() => cache.GetOrAdd<long, string>("key", "scope", invalidation, null));

        Assert.Equal("valueFactory", exception.ParamName);
    }

    [Fact]
    public void Memoize_ShouldCacheEnumerableDependencyOverloads()
    {
        AssertMemoizeEnumerableDependencies(cache => cache.Memoize(CreateDependencies(), new Func<string>(() => Generate.RandomString(5))), memoized => memoized(), 5);
        AssertMemoizeEnumerableDependencies(cache => cache.Memoize(CreateDependencies(), new Func<int, string>(length => Generate.RandomString(length))), memoized => memoized(3), 3);
        AssertMemoizeEnumerableDependencies(cache => cache.Memoize(CreateDependencies(), new Func<int, int, string>((a, b) => Generate.RandomString(a + b))), memoized => memoized(2, 3), 5);
        AssertMemoizeEnumerableDependencies(cache => cache.Memoize(CreateDependencies(), new Func<int, int, int, string>((a, b, c) => Generate.RandomString(a + b + c))), memoized => memoized(1, 2, 4), 7);
        AssertMemoizeEnumerableDependencies(cache => cache.Memoize(CreateDependencies(), new Func<int, int, int, int, string>((a, b, c, d) => Generate.RandomString(a + b + c + d))), memoized => memoized(1, 2, 3, 5), 11);
        AssertMemoizeEnumerableDependencies(cache => cache.Memoize(CreateDependencies(), new Func<int, int, int, int, int, string>((a, b, c, d, e) => Generate.RandomString(a + b + c + d + e))), memoized => memoized(1, 2, 3, 5, 2), 13);
    }

    [Fact]
    public void Memoize_ShouldUseArgumentValuesForCacheKeys_WhenArgumentsAreNullOrByteArrays()
    {
        var cache = CreateCacheForExtensionTests();
        var byteArrayCalls = 0;
        var nullCalls = 0;
        var invalidation = new CacheInvalidation(TimeSpan.FromMinutes(1));
        var memoizedBytes = cache.Memoize(invalidation, new Func<byte[], string>(bytes =>
        {
            byteArrayCalls++;
            return Convert.ToBase64String(bytes ?? Array.Empty<byte>());
        }));
        var memoizedNull = cache.Memoize(invalidation, new Func<string, string>(value =>
        {
            nullCalls++;
            return value ?? "missing";
        }));

        Assert.Equal("AQID", memoizedBytes(new byte[] { 1, 2, 3 }));
        Assert.Equal("AQID", memoizedBytes(new byte[] { 1, 2, 3 }));
        Assert.Equal("missing", memoizedNull(null));
        Assert.Equal("missing", memoizedNull(null));
        Assert.Equal(1, byteArrayCalls);
        Assert.Equal(1, nullCalls);
        Assert.Equal(2, cache.Count(CacheEnumerableExtensions.MemoizationScope));
    }

    [Fact]
    public void Memoize_ShouldDistinguishArguments_WhenOrderIsReversed()
    {
        var invalidation = new CacheInvalidation(TimeSpan.FromMinutes(1));
        var two = CreateCacheForExtensionTests().Memoize(invalidation, new Func<int, int, string>((a, b) => $"{a}-{b}"));
        var three = CreateCacheForExtensionTests().Memoize(invalidation, new Func<int, int, int, string>((a, b, c) => $"{a}-{b}-{c}"));
        var four = CreateCacheForExtensionTests().Memoize(invalidation, new Func<int, int, int, int, string>((a, b, c, d) => $"{a}-{b}-{c}-{d}"));
        var five = CreateCacheForExtensionTests().Memoize(invalidation, new Func<int, int, int, int, int, string>((a, b, c, d, e) => $"{a}-{b}-{c}-{d}-{e}"));

        Assert.Equal(new[] { "1-2", "2-1" }, new[] { two(1, 2), two(2, 1) });
        Assert.Equal(new[] { "1-2-3", "3-2-1" }, new[] { three(1, 2, 3), three(3, 2, 1) });
        Assert.Equal(new[] { "1-2-3-4", "4-3-2-1" }, new[] { four(1, 2, 3, 4), four(4, 3, 2, 1) });
        Assert.Equal(new[] { "1-2-3-4-5", "5-4-3-2-1" }, new[] { five(1, 2, 3, 4, 5), five(5, 4, 3, 2, 1) });
    }

    [Fact]
    public void Memoize_ShouldDistinguishArguments_WhenValuesAreRepeated()
    {
        var invalidation = new CacheInvalidation(TimeSpan.FromMinutes(1));
        var two = CreateCacheForExtensionTests().Memoize(invalidation, new Func<int, int, string>((a, b) => $"{a}-{b}"));
        var three = CreateCacheForExtensionTests().Memoize(invalidation, new Func<int, int, int, string>((a, b, c) => $"{a}-{b}-{c}"));
        var four = CreateCacheForExtensionTests().Memoize(invalidation, new Func<int, int, int, int, string>((a, b, c, d) => $"{a}-{b}-{c}-{d}"));
        var five = CreateCacheForExtensionTests().Memoize(invalidation, new Func<int, int, int, int, int, string>((a, b, c, d, e) => $"{a}-{b}-{c}-{d}-{e}"));

        Assert.Equal(new[] { "5-5", "6-6" }, new[] { two(5, 5), two(6, 6) });
        Assert.Equal(new[] { "5-5-1", "6-6-1" }, new[] { three(5, 5, 1), three(6, 6, 1) });
        Assert.Equal(new[] { "5-5-6-6", "7-7-8-8" }, new[] { four(5, 5, 6, 6), four(7, 7, 8, 8) });
        Assert.Equal(new[] { "5-5-6-6-1", "7-7-8-8-1" }, new[] { five(5, 5, 6, 6, 1), five(7, 7, 8, 8, 1) });
    }

    [Fact]
    public void Memoize_ShouldDistinguishArgumentsAtEveryPosition_WhenHashCodesCollideOrArgumentIsNull()
    {
        var invalidation = new CacheInvalidation(TimeSpan.FromMinutes(1));

        AssertMemoizeArgumentIdentity(1, (cache, portray) =>
        {
            var sut = cache.Memoize(invalidation, new Func<CollidingArgument, string>(a => portray(new[] { a })));
            return args => sut(args[0]);
        });
        AssertMemoizeArgumentIdentity(2, (cache, portray) =>
        {
            var sut = cache.Memoize(invalidation, new Func<CollidingArgument, CollidingArgument, string>((a, b) => portray(new[] { a, b })));
            return args => sut(args[0], args[1]);
        });
        AssertMemoizeArgumentIdentity(3, (cache, portray) =>
        {
            var sut = cache.Memoize(invalidation, new Func<CollidingArgument, CollidingArgument, CollidingArgument, string>((a, b, c) => portray(new[] { a, b, c })));
            return args => sut(args[0], args[1], args[2]);
        });
        AssertMemoizeArgumentIdentity(4, (cache, portray) =>
        {
            var sut = cache.Memoize(invalidation, new Func<CollidingArgument, CollidingArgument, CollidingArgument, CollidingArgument, string>((a, b, c, d) => portray(new[] { a, b, c, d })));
            return args => sut(args[0], args[1], args[2], args[3]);
        });
        AssertMemoizeArgumentIdentity(5, (cache, portray) =>
        {
            var sut = cache.Memoize(invalidation, new Func<CollidingArgument, CollidingArgument, CollidingArgument, CollidingArgument, CollidingArgument, string>((a, b, c, d, e) => portray(new[] { a, b, c, d, e })));
            return args => sut(args[0], args[1], args[2], args[3], args[4]);
        });
    }

    [Fact]
    public void Memoize_ShouldDistinguishArguments_WhenHashCodesCollide()
    {
        var cache = CreateCacheForExtensionTests();
        var calls = 0;
        var sut = cache.Memoize(TimeSpan.FromMinutes(1), new Func<CollidingArgument, string>(argument =>
        {
            calls++;
            return argument.Value;
        }));
        var values = new[] { "a", "b", "c" };

        Assert.Equal(new CollidingArgument("a").GetHashCode(), new CollidingArgument("b").GetHashCode());
        Assert.Equal(values, values.Select(value => sut(new CollidingArgument(value))));
        Assert.Equal(values, values.Select(value => sut(new CollidingArgument(value)))); // equal, but not the same instances
        Assert.Equal(3, calls);
        Assert.Equal(3, cache.Count(CacheEnumerableExtensions.MemoizationScope));

        cache.Remove(cache.Single(pair => Equals(pair.Value.Value, "a")).Value.Key, CacheEnumerableExtensions.MemoizationScope);

        Assert.Equal(values, values.Select(value => sut(new CollidingArgument(value))));
    }

    [Theory]
    [InlineData("a", false)]
    [InlineData("b", false)]
    [InlineData("ab", false)]
    [InlineData("a", true)]
    [InlineData("b", true)]
    [InlineData("ab", true)]
    public void Memoize_ShouldReuseRemainingValues_WhenEntriesWithSameHashCodeAreGone(string gone, bool expired)
    {
        var cache = CreateCacheForExtensionTests();
        var calls = 0;
        var valueFactory = new Func<CollidingArgument, string>(argument =>
        {
            calls++;
            return argument.Value;
        });
        var dependency = new SwitchableDependency();
        var values = new[] { "a", "b", "c" };
        var remaining = values.Where(value => !gone.Contains(value)).ToArray();
        var sut = cache.Memoize(TimeSpan.FromMinutes(1), valueFactory);
        var sutWithDependency = cache.Memoize(dependency, valueFactory);

        Assert.Equal(values, values.Select(value => expired && gone.Contains(value) ? sutWithDependency(new CollidingArgument(value)) : sut(new CollidingArgument(value))));
        Assert.Equal(3, cache.Count(CacheEnumerableExtensions.MemoizationScope));

        if (expired)
        {
            dependency.Change();
        }
        else
        {
            foreach (var entry in cache.Select(pair => pair.Value).Where(entry => gone.Contains((string)entry.Value)).ToList()) { cache.Remove(entry.Key, CacheEnumerableExtensions.MemoizationScope); }
        }

        Assert.Equal(remaining.Length, cache.Count(CacheEnumerableExtensions.MemoizationScope));
        Assert.Equal(remaining, remaining.Select(value => sut(new CollidingArgument(value))));
        Assert.Equal(3, calls);
        Assert.Equal(remaining.Length, cache.Count(CacheEnumerableExtensions.MemoizationScope));

        Assert.Equal(values, values.Select(value => sut(new CollidingArgument(value)))); // those that are gone are computed again, and only those
        Assert.Equal(3 + gone.Length, calls);
        Assert.Equal(3, cache.Count(CacheEnumerableExtensions.MemoizationScope));
    }

    [Fact]
    public void Memoize_ShouldReuseRemainingValues_WhenArgumentsWithAnotherHashCodeCollideAfterwards()
    {
        var cache = CreateCacheForExtensionTests();
        var calls = 0;
        var sut = cache.Memoize(TimeSpan.FromMinutes(1), new Func<CollidingArgument, string>(argument =>
        {
            calls++;
            return argument.Value;
        }));
        var three = new[] { "a", "b", "c" };
        var two = new[] { "d", "e" };
        const int another = 42 + 256; // differs from the default, but not in the lower 8 bits

        Assert.Equal(three, three.Select(value => sut(new CollidingArgument(value))));
        Assert.Equal(two, two.Select(value => sut(new CollidingArgument(value, another))));

        foreach (var entry in cache.Select(pair => pair.Value).Where(entry => "abd".Contains((string)entry.Value)).ToList()) { cache.Remove(entry.Key, CacheEnumerableExtensions.MemoizationScope); }

        Assert.Equal("c", sut(new CollidingArgument("c")));
        Assert.Equal("e", sut(new CollidingArgument("e", another)));
        Assert.Equal(5, calls);
        Assert.Equal(2, cache.Count(CacheEnumerableExtensions.MemoizationScope));
    }

    [Fact]
    public void Memoize_ShouldNotAccumulateEntriesOrLookups_WhenCacheReturnsCopies()
    {
        var copying = new CopyingCache();
        ICacheEnumerable<long> cache = copying;
        var calls = 0;
        var sut = cache.Memoize(TimeSpan.FromMinutes(1), new Func<CollidingArgument, string>(argument =>
        {
            calls++;
            return argument.Value;
        }));

        Assert.Equal("a", sut(new CollidingArgument("a")));
        var lookups = copying.Lookups;
        for (var i = 0; i < 100; i++)
        {
            Assert.Equal("a", sut(new CollidingArgument("a")));
            Assert.Equal(i.ToString(), sut(new CollidingArgument(i.ToString())));
        }

        Assert.Equal(201, calls); // a copy cannot be verified; hence the value is computed again
        Assert.Equal(201 * lookups, copying.Lookups);
        Assert.Equal(1, cache.Count(CacheEnumerableExtensions.MemoizationScope));
    }

    [Fact]
    public void Memoize_ShouldDistinguishArguments_WhenNull()
    {
        var invalidation = new CacheInvalidation(TimeSpan.FromMinutes(1));
        var calls = 0;
        var text = CreateCacheForExtensionTests().Memoize(invalidation, new Func<string, string, string>((a, b) =>
        {
            calls++;
            return $"{a ?? "null"}-{b ?? "null"}";
        }));
        var number = CreateCacheForExtensionTests().Memoize(invalidation, new Func<long?, string>(value => value?.ToString() ?? "null"));
        var expected = new[] { "null-a", "a-null", "null-null", "a-a" };

        Assert.Equal(expected, new[] { text(null, "a"), text("a", null), text(null, null), text("a", "a") });
        Assert.Equal(expected, new[] { text(null, "a"), text("a", null), text(null, null), text("a", "a") });
        Assert.Equal(4, calls);
        Assert.Equal("null", number(null));
        Assert.Equal("854726591", number(854726591)); // used to be the substitute of null
    }

    [Fact]
    public void Memoize_ShouldDistinguishArguments_WhenTypesDiffer()
    {
        var sut = CreateCacheForExtensionTests().Memoize(TimeSpan.FromMinutes(1), new Func<object, string>(value => value.GetType().Name));

        Assert.Equal(nameof(Int32), sut(1));
        Assert.Equal(nameof(Int64), sut(1L));
    }

    [Fact]
    public void Memoize_ShouldDistinguishArguments_WhenArraysOfDifferentTypesHaveSameContent()
    {
        var sut = CreateCacheForExtensionTests().Memoize(TimeSpan.FromMinutes(1), new Func<object, string>(value => value.GetType().Name));

        Assert.Equal("Byte[]", sut(new byte[] { 1, 2 }));
        Assert.Equal("SByte[]", sut(new sbyte[] { 1, 2 }));
        Assert.Equal("ByteSizedEnum[]", sut(new[] { ByteSizedEnum.One, ByteSizedEnum.Two })); // the runtime considers this to be a byte[]
    }

    [Fact]
    public void Memoize_ShouldDistinguishConstructedGenericMethods()
    {
        var cache = CreateCacheForExtensionTests();

        Assert.Equal(nameof(Int32), cache.Memoize(TimeSpan.FromMinutes(1), new Func<string>(NameOf<int>))());
        Assert.Equal(nameof(Int64), cache.Memoize(TimeSpan.FromMinutes(1), new Func<string>(NameOf<long>))());
        Assert.Equal(nameof(String), cache.Memoize(TimeSpan.FromMinutes(1), new Func<string>(NameOf<string>))());
        Assert.Equal(nameof(Version), cache.Memoize(TimeSpan.FromMinutes(1), new Func<string>(NameOf<Version>))());
    }

    [Fact]
    public void Memoize_ShouldShareCachedValue_WhenSameMethodIsMemoizedMoreThanOnce()
    {
        var cache = CreateCacheForExtensionTests();
        var calls = 0;
        string Concatenate(string a, string b)
        {
            calls++;
            return a + b;
        }

        Assert.Equal("ab", cache.Memoize(TimeSpan.FromMinutes(1), new Func<string, string, string>(Concatenate))("a", "b"));
        Assert.Equal("ab", cache.Memoize(TimeSpan.FromMinutes(1), new Func<string, string, string>(Concatenate))(new string('a', 1), new string('b', 1)));
        Assert.Equal(1, calls);
    }

    [Fact]
    public void Memoize_ShouldShareCachedValue_WhenSameMethodHasDifferentTargets()
    {
        var closures = CreateCacheForExtensionTests();
        var instances = CreateCacheForExtensionTests();
        string ValueOf(int captured) => closures.Memoize(TimeSpan.FromMinutes(1), new Func<string>(() => captured.ToString()))();
        string AppendTo(string prefix) => instances.Memoize(TimeSpan.FromMinutes(1), new Func<string, string>(new CollidingArgument(prefix).Append))("x");

        Assert.Equal(new[] { "1", "1" }, new[] { ValueOf(1), ValueOf(2) }); // by design; the target is not part of the identity
        Assert.Equal(new[] { "ax", "ax" }, new[] { AppendTo("a"), AppendTo("b") });
    }

    [Fact]
    public void Memoize_ShouldNotCache_WhenFunctionDelegateThrows()
    {
        var cache = CreateCacheForExtensionTests();
        var calls = 0;
        var sut = cache.Memoize(TimeSpan.FromMinutes(1), new Func<int, int>(value =>
        {
            calls++;
            if (calls == 1) { throw new InvalidOperationException("first"); }
            return value;
        }));

        Assert.Equal("first", Assert.Throws<InvalidOperationException>(() => sut(1)).Message);
        Assert.Equal(0, cache.Count(CacheEnumerableExtensions.MemoizationScope));
        Assert.Equal(1, sut(1));
        Assert.Equal(1, sut(1));
        Assert.Equal(2, calls);
    }

    [Fact]
    public void Memoize_ShouldComputeOncePerArgument_WhenHashCodesCollideRecursively()
    {
        var cache = CreateCacheForExtensionTests();
        var calls = 0;
        Func<CollidingArgument, string> sut = null;
        sut = cache.Memoize(TimeSpan.FromMinutes(1), new Func<CollidingArgument, string>(argument =>
        {
            calls++;
            return argument.Value.Length == 1 ? argument.Value : argument.Value[0] + sut(new CollidingArgument(argument.Value.Substring(1)));
        }));

        Assert.Equal("abcd", sut(new CollidingArgument("abcd")));
        Assert.Equal("abcd", sut(new CollidingArgument("abcd")));
        Assert.Equal("bcd", sut(new CollidingArgument("bcd")));
        Assert.Equal(4, calls);
        Assert.Equal(4, cache.Count(CacheEnumerableExtensions.MemoizationScope));
    }

    [Fact]
    public void Memoize_ShouldCacheNull()
    {
        var calls = 0;
        var sut = CreateCacheForExtensionTests().Memoize(TimeSpan.FromMinutes(1), new Func<int, string>(_ =>
        {
            calls++;
            return null;
        }));

        Assert.Null(sut(1));
        Assert.Null(sut(1));
        Assert.Equal(1, calls);
    }

    [Fact]
    public void Memoize_ShouldUseOriginalContent_WhenByteArrayIsAlteredAfterwards()
    {
        var calls = 0;
        var sut = CreateCacheForExtensionTests().Memoize(TimeSpan.FromMinutes(1), new Func<byte[], string>(value =>
        {
            calls++;
            return BitConverter.ToString(value);
        }));
        var bytes = new byte[] { 1, 2, 3 };

        Assert.Equal("01-02-03", sut(bytes));
        bytes[0] = 9;
        Assert.Equal("09-02-03", sut(bytes));
        Assert.Equal("01-02-03", sut(new byte[] { 1, 2, 3 }));
        Assert.Equal(2, calls);
    }

    [Fact]
    public void Memoize_ShouldNotReturnValueOfAnotherKey_WhenKeyProviderCollides()
    {
        var cache = new SlimMemoryCache(o =>
        {
            o.EnableCleanup = false;
            o.KeyProvider = (_, _) => 42;
        });
        var sut = cache.Memoize(TimeSpan.FromMinutes(1), new Func<int, int>(value => value));

        Assert.Equal(1, sut(1));
        Assert.Equal(2, sut(2));
        Assert.Equal(1, sut(1));
    }

    [Fact]
    public void Memoize_ShouldNotReturnValueOfEntry_WhenEntryWasNotMemoized()
    {
        var cache = CreateCacheForExtensionTests();
        var sut = cache.Memoize(TimeSpan.FromMinutes(1), new Func<int, int>(value => value));

        Assert.Equal(1, sut(1));

        var key = cache.Single().Value.Key;
        cache.Remove(key, CacheEnumerableExtensions.MemoizationScope);
        cache.Add(key, 2, TimeSpan.FromMinutes(1), CacheEnumerableExtensions.MemoizationScope);

        Assert.Equal(1, sut(1));
        Assert.Equal(2, cache.Get(key, CacheEnumerableExtensions.MemoizationScope));
    }

    [Fact]
    public void Memoize_ShouldComputeOncePerArgument_WhenHashCodesCollideConcurrently()
    {
        var cache = CreateCacheForExtensionTests();
        var calls = 0;

        Parallel.For(0, 400, i =>
        {
            var expected = (i % 4).ToString();
            var sut = cache.Memoize(TimeSpan.FromMinutes(1), new Func<CollidingArgument, string>(argument =>
            {
                Interlocked.Increment(ref calls);
                return argument.Value;
            }));

            Assert.Equal(expected, sut(new CollidingArgument(expected)));
        });

        Assert.Equal(4, calls);
        Assert.Equal(4, cache.Count(CacheEnumerableExtensions.MemoizationScope));
    }

    private static string NameOf<T>()
    {
        return typeof(T).Name;
    }

    private static void AssertMemoizeArgumentIdentity(int arity, Func<SlimMemoryCache, Func<CollidingArgument[], string>, Func<CollidingArgument[], string>> factory)
    {
        var cache = CreateCacheForExtensionTests();
        var calls = 0;
        string Portray(CollidingArgument[] arguments) => string.Join("-", arguments.Select(argument => argument?.Value ?? "null"));
        var sut = factory(cache, arguments =>
        {
            calls++;
            return Portray(arguments);
        });
        CollidingArgument[] CreateArguments(int position, string value) => Enumerable.Range(0, arity).Select(i => i == position ? value : "a").Select(s => s == null ? null : new CollidingArgument(s)).ToArray();
        var combinations = 1 + arity * 2;

        for (var pass = 0; pass < 2; pass++) // the second pass has arguments that are equal, but not the same instances
        {
            Assert.Equal(Portray(CreateArguments(-1, null)), sut(CreateArguments(-1, null)));
            for (var position = 0; position < arity; position++)
            {
                Assert.Equal(Portray(CreateArguments(position, "b")), sut(CreateArguments(position, "b")));
                Assert.Equal(Portray(CreateArguments(position, null)), sut(CreateArguments(position, null)));
            }
            Assert.Equal(combinations, calls);
            Assert.Equal(combinations, cache.Count(CacheEnumerableExtensions.MemoizationScope));
        }
    }

    private sealed class SwitchableDependency : Dependency
    {
        public SwitchableDependency() : base(_ => Array.Empty<IWatcher>(), false)
        {
        }

        public void Change()
        {
            SetUtcLastModified(DateTime.UtcNow);
        }
    }

    private sealed class CopyingCache : SlimMemoryCache, ICacheEnumerable<long>
    {
        public CopyingCache() : base(o => o.EnableCleanup = false)
        {
        }

        public int Lookups { get; private set; }

        bool ICacheEnumerable<long>.TryGetCacheEntry(string key, string ns, out CacheEntry cacheEntry)
        {
            Lookups++;
            var success = TryGetCacheEntry(key, ns, out cacheEntry);
            if (success) { cacheEntry = new CacheEntry(cacheEntry.Key, cacheEntry.Value, cacheEntry.Namespace); }
            return success;
        }
    }

    private enum ByteSizedEnum : byte
    {
        One = 1,
        Two = 2
    }

    private sealed class CollidingArgument : IEquatable<CollidingArgument>
    {
        private readonly int _hashCode;

        public CollidingArgument(string value, int hashCode = 42)
        {
            Value = value;
            _hashCode = hashCode;
        }

        public string Value { get; }

        public string Append(string suffix)
        {
            return Value + suffix;
        }

        public bool Equals(CollidingArgument other)
        {
            return other != null && Value == other.Value;
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as CollidingArgument);
        }

        public override int GetHashCode()
        {
            return _hashCode;
        }
    }

    private string ExpensiveRandomString()
    {
        Thread.Sleep(TimeSpan.FromSeconds(1));
        return Generate.RandomString(17);
    }

    private static SlimMemoryCache CreateCacheForExtensionTests()
    {
        return new SlimMemoryCache(o => o.EnableCleanup = false);
    }

    private static IEnumerable<IDependency> CreateDependencies()
    {
        return new IDependency[] { new PassiveDependency(), new PassiveDependency() };
    }

    private static void AssertMemoizeEnumerableDependencies<TDelegate>(Func<SlimMemoryCache, TDelegate> factory, Func<TDelegate, string> invoke, int expectedLength)
    {
        var cache = CreateCacheForExtensionTests();
        var memoized = factory(cache);

        var first = invoke(memoized);
        var second = invoke(memoized);

        Assert.Equal(first, second);
        Assert.Equal(expectedLength, first.Length);
        Assert.Equal(1, cache.Count(CacheEnumerableExtensions.MemoizationScope));
    }

    private sealed class PassiveDependency : Dependency
    {
        public PassiveDependency() : base(_ => Array.Empty<IWatcher>(), true)
        {
        }
    }

    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<SlimMemoryCache>();
    }
}
