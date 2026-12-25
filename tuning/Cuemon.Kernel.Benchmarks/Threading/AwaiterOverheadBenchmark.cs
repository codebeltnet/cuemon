using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;

namespace Cuemon.Threading;
/// <summary>
/// Compares <see cref="Awaiter"/> with a retry loop written by hand. Every delegate completes synchronously and no delay is configured, hence what is measured is the overhead of the abstraction rather than intentional waiting time.
/// </summary>
[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
public class AwaiterOverheadBenchmark
{
    private const int Retries = 10;
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(1);
    private static readonly CancellationToken CanceledToken = new CancellationToken(true);
    private static readonly Task<ConditionalValue> SuccessfulTask = Task.FromResult<ConditionalValue>(new SuccessfulValue());
    private static readonly Task<ConditionalValue> UnsuccessfulTask = Task.FromResult<ConditionalValue>(new UnsuccessfulValue());
    private static readonly Task<ConditionalValue> FailedTask = Task.FromException<ConditionalValue>(new TimeoutException());
    private static readonly Task<ConditionalValue<int>> TypedSuccessfulTask = Task.FromResult<ConditionalValue<int>>(new SuccessfulValue<int>(42));

    private readonly Func<Task<ConditionalValue>> _immediateSuccess = () => SuccessfulTask;
    private readonly Func<Task<ConditionalValue<int>>> _immediateTypedSuccess = () => TypedSuccessfulTask;
    private readonly Func<Task<ConditionalValue>> _neverSuccess = () => UnsuccessfulTask;
    private readonly Func<Task<ConditionalValue>> _alwaysFailure = () => FailedTask;
    private readonly Func<Task<ConditionalValue>> _successAfterRetries;
    private readonly Func<Task<ConditionalValue>> _successAfterFailure;
    private int _attempts;
    private int _callbacks;

    public AwaiterOverheadBenchmark()
    {
        _successAfterRetries = () => _attempts++ < Retries ? UnsuccessfulTask : SuccessfulTask;
        _successAfterFailure = () => _attempts++ < 1 ? FailedTask : SuccessfulTask;
    }

    [GlobalSetup]
    public async Task Setup()
    {
        Verify((await Success_Loop()).Succeeded && (await Success_Awaiter()).Succeeded && (await Success_AwaiterTyped()).Result == 42);
        Verify((await Retry_Loop()).Succeeded && _attempts == Retries + 1);
        Verify((await Retry_Awaiter()).Succeeded && _attempts == Retries + 1);
        Verify((await Retry_AwaiterWithCallback()).Succeeded && _attempts == Retries + 1 && _callbacks == Retries);
        Verify((await Failure_Loop()).Succeeded && _attempts == 2);
        Verify((await Failure_Awaiter()).Succeeded && _attempts == 2);
        Verify((await Failure_AwaiterWithFilter()).Succeeded && _attempts == 2);
        Verify(await Rejected_Loop() && await Rejected_Awaiter() && await Canceled_Loop() && await Canceled_Awaiter());
        Verify(!(await Timeout_Loop()).Succeeded && !(await Timeout_Awaiter()).Succeeded);
    }

    [BenchmarkCategory("Immediate success")]
    [Benchmark(Baseline = true, Description = "Loop - immediate success")]
    public Task<ConditionalValue> Success_Loop()
    {
        return LoopAsync(_immediateSuccess, Timeout, default);
    }

    [BenchmarkCategory("Immediate success")]
    [Benchmark(Description = "Awaiter - immediate success")]
    public Task<ConditionalValue> Success_Awaiter()
    {
        return Awaiter.RunUntilSuccessfulOrTimeoutAsync(_immediateSuccess, Configure);
    }

    [BenchmarkCategory("Immediate success")]
    [Benchmark(Description = "Awaiter - immediate success, typed")]
    public Task<ConditionalValue<int>> Success_AwaiterTyped()
    {
        return Awaiter.RunUntilSuccessfulOrTimeoutWithResultAsync(_immediateTypedSuccess, Configure);
    }

    [BenchmarkCategory("10 retries")]
    [Benchmark(Baseline = true, Description = "Loop - 10 retries")]
    public Task<ConditionalValue> Retry_Loop()
    {
        _attempts = 0;
        return LoopAsync(_successAfterRetries, Timeout, default);
    }

    [BenchmarkCategory("10 retries")]
    [Benchmark(Description = "Awaiter - 10 retries")]
    public Task<ConditionalValue> Retry_Awaiter()
    {
        _attempts = 0;
        return Awaiter.RunUntilSuccessfulOrTimeoutAsync(_successAfterRetries, Configure);
    }

    [BenchmarkCategory("10 retries")]
    [Benchmark(Description = "Awaiter - 10 retries, callback")]
    public Task<ConditionalValue> Retry_AwaiterWithCallback()
    {
        _attempts = 0;
        _callbacks = 0;
        return Awaiter.RunUntilSuccessfulOrTimeoutAsync(_successAfterRetries, o =>
        {
            Configure(o);
            o.RetryCallback = _ => _callbacks++;
        });
    }

    [BenchmarkCategory("Recoverable exception")]
    [Benchmark(Baseline = true, Description = "Loop - recoverable exception")]
    public Task<ConditionalValue> Failure_Loop()
    {
        _attempts = 0;
        return LoopAsync(_successAfterFailure, Timeout, default);
    }

    [BenchmarkCategory("Recoverable exception")]
    [Benchmark(Description = "Awaiter - recoverable exception")]
    public Task<ConditionalValue> Failure_Awaiter()
    {
        _attempts = 0;
        return Awaiter.RunUntilSuccessfulOrTimeoutAsync(_successAfterFailure, Configure);
    }

    [BenchmarkCategory("Recoverable exception")]
    [Benchmark(Description = "Awaiter - recoverable exception, filter")]
    public Task<ConditionalValue> Failure_AwaiterWithFilter()
    {
        _attempts = 0;
        return Awaiter.RunUntilSuccessfulOrTimeoutAsync(_successAfterFailure, o =>
        {
            Configure(o);
            o.ExceptionFilter = ex => ex is TimeoutException;
        });
    }

    [BenchmarkCategory("Rejected exception")]
    [Benchmark(Baseline = true, Description = "Loop - rejected exception")]
    public Task<bool> Rejected_Loop()
    {
        return ThrowsAsync<TimeoutException>(() => LoopAsync(_alwaysFailure, Timeout, default, ex => ex is not TimeoutException));
    }

    [BenchmarkCategory("Rejected exception")]
    [Benchmark(Description = "Awaiter - rejected exception")]
    public Task<bool> Rejected_Awaiter()
    {
        return ThrowsAsync<TimeoutException>(() => Awaiter.RunUntilSuccessfulOrTimeoutAsync(_alwaysFailure, o =>
        {
            Configure(o);
            o.ExceptionFilter = ex => ex is not TimeoutException;
        }));
    }

    [BenchmarkCategory("Cancellation")]
    [Benchmark(Baseline = true, Description = "Loop - cancellation")]
    public Task<bool> Canceled_Loop()
    {
        return ThrowsAsync<OperationCanceledException>(() => LoopAsync(_immediateSuccess, Timeout, CanceledToken));
    }

    [BenchmarkCategory("Cancellation")]
    [Benchmark(Description = "Awaiter - cancellation")]
    public Task<bool> Canceled_Awaiter()
    {
        return ThrowsAsync<OperationCanceledException>(() => Awaiter.RunUntilSuccessfulOrTimeoutAsync(_immediateSuccess, o =>
        {
            Configure(o);
            o.CancellationToken = CanceledToken;
        }));
    }

    [BenchmarkCategory("Timeout")]
    [Benchmark(Baseline = true, Description = "Loop - timeout")]
    public Task<ConditionalValue> Timeout_Loop()
    {
        return LoopAsync(_neverSuccess, TimeSpan.Zero, default);
    }

    [BenchmarkCategory("Timeout")]
    [Benchmark(Description = "Awaiter - timeout")]
    public Task<ConditionalValue> Timeout_Awaiter()
    {
        return Awaiter.RunUntilSuccessfulOrTimeoutAsync(_neverSuccess, o => o.Timeout = TimeSpan.Zero);
    }

    private static void Configure(AsyncRunOptions options)
    {
        options.Timeout = Timeout;
        options.Delay = TimeSpan.Zero;
        options.MaximumAttempts = Retries + 1;
    }

    private static async Task<ConditionalValue> LoopAsync(Func<Task<ConditionalValue>> method, TimeSpan timeout, CancellationToken cancellationToken, Func<Exception, bool> filter = null)
    {
        var startedAt = Stopwatch.GetTimestamp();
        List<Exception> exceptions = null;
        for (var attempt = 1; ; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var value = await method().ConfigureAwait(false);
                if (value.Succeeded) { return value; }
            }
            catch (Exception ex) when (ex is not OperationCanceledException && (filter == null || filter(ex)))
            {
                exceptions ??= new List<Exception>();
                exceptions.Add(ex);
            }
            if (attempt == Retries + 1 || Stopwatch.GetElapsedTime(startedAt) >= timeout) { return new UnsuccessfulValue(exceptions == null ? null : new AggregateException(exceptions)); }
        }
    }

    private static async Task<bool> ThrowsAsync<TException>(Func<Task> method) where TException : Exception
    {
        try
        {
            await method().ConfigureAwait(false);
            return false;
        }
        catch (TException)
        {
            return true;
        }
    }

    private static void Verify(bool condition)
    {
        if (!condition) { throw new InvalidOperationException("The outcome of a benchmark is not as expected."); }
    }
}
