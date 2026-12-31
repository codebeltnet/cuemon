using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Threading;
public class AsyncRunOptionsTest : Test
{
    public AsyncRunOptionsTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void Constructor_ShouldInitializeDefaults()
    {
        var sut = new AsyncRunOptions();

        Assert.Equal(TimeSpan.FromSeconds(5), sut.Timeout);
        Assert.Equal(TimeSpan.FromMilliseconds(100), sut.Delay);
        Assert.Equal(0, sut.MaximumAttempts);
        Assert.Null(sut.ExceptionFilter);
        Assert.Null(sut.RetryCallback);
        Assert.False(sut.CancellationToken.CanBeCanceled);
    }

    [Fact]
    public void ValidateOptions_ShouldThrowArgumentException_WhenTimeoutIsNegative()
    {
        var sut = new AsyncRunOptions
        {
            Timeout = TimeSpan.FromMilliseconds(-1)
        };

        var ex = Assert.Throws<ArgumentException>(() => Validator.ThrowIfInvalidOptions(sut));

        Assert.Equal("sut", ex.ParamName);
        Assert.IsType<InvalidOperationException>(ex.InnerException);
        Assert.Contains("Timeout cannot be negative.", ex.InnerException.Message);
    }

    [Fact]
    public void ValidateOptions_ShouldThrowArgumentException_WhenDelayIsNegative()
    {
        var sut = new AsyncRunOptions
        {
            Delay = TimeSpan.FromMilliseconds(-1)
        };

        var ex = Assert.Throws<ArgumentException>(() => Validator.ThrowIfInvalidOptions(sut));

        Assert.Equal("sut", ex.ParamName);
        Assert.IsType<InvalidOperationException>(ex.InnerException);
        Assert.Contains("Delay cannot be negative.", ex.InnerException.Message);
    }

    [Fact]
    public void ValidateOptions_ShouldAllowZeroDelay_WhenMaximumAttemptsIsPositive()
    {
        var sut = new AsyncRunOptions
        {
            Delay = TimeSpan.Zero,
            MaximumAttempts = 1
        };

        Validator.ThrowIfInvalidOptions(sut);

        Assert.Equal(1, sut.MaximumAttempts);
    }

    [Fact]
    public void ValidateOptions_ShouldThrowArgumentException_WhenMaximumAttemptsIsNegative()
    {
        var sut = new AsyncRunOptions
        {
            MaximumAttempts = -1
        };

        var ex = Assert.Throws<ArgumentException>(() => Validator.ThrowIfInvalidOptions(sut));

        Assert.Equal("sut", ex.ParamName);
        Assert.IsType<InvalidOperationException>(ex.InnerException);
        Assert.Contains("MaximumAttempts cannot be negative.", ex.InnerException.Message);
    }

    [Fact]
    public void ValidateOptions_ShouldThrowArgumentException_WhenDelayIsZeroAndMaximumAttemptsIsNotPositive()
    {
        var sut = new AsyncRunOptions
        {
            Delay = TimeSpan.Zero
        };

        var ex = Assert.Throws<ArgumentException>(() => Validator.ThrowIfInvalidOptions(sut));

        Assert.Equal("sut", ex.ParamName);
        Assert.IsType<InvalidOperationException>(ex.InnerException);
        Assert.Contains("MaximumAttempts must be configured with a positive value", ex.InnerException.Message);
    }
}

public class AwaiterTest : Test
{
    private static readonly TimeSpan AttemptDuration = TimeSpan.FromMilliseconds(20);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(20);

    public AwaiterTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void RunUntilSuccessfulOrTimeoutAsync_ShouldThrowArgumentNullException_WhenMethodIsNullBeforeSetupIsEvaluated()
    {
        var setupCalls = 0;

        Assert.Throws<ArgumentNullException>((Action)(() => Awaiter.RunUntilSuccessfulOrTimeoutAsync(null, o => { setupCalls++; })));

        Assert.Equal(0, setupCalls);
    }

    [Fact]
    public void RunUntilSuccessfulOrTimeoutAsync_ShouldThrowArgumentException_WhenSetupConfiguresInvalidOptions()
    {
        var callCount = 0;

        Task<ConditionalValue> Method()
        {
            callCount++;
            return Task.FromResult<ConditionalValue>(new SuccessfulValue());
        }

        var ex = Assert.Throws<ArgumentException>((Action)(() => Awaiter.RunUntilSuccessfulOrTimeoutAsync(Method, o => { o.Timeout = TimeSpan.FromMilliseconds(-1); })));

        Assert.Equal("setup", ex.ParamName);
        Assert.Equal(0, callCount);
        Assert.IsType<InvalidOperationException>(ex.InnerException);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldThrowInvalidOperationException_WhenDelegateReturnsNullConditionalValue()
    {
        var callCount = 0;

        Task<ConditionalValue> Method()
        {
            callCount++;
            return Task.FromResult<ConditionalValue>(null);
        }

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Run(Method, TimeSpan.FromSeconds(1), RetryDelay));

        Assert.Equal(1, callCount);
        Assert.Contains("null ConditionalValue", ex.Message);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldReturnOriginalConditionalValue_WhenFirstAttemptSucceeds()
    {
        var expected = new SuccessfulValue();
        var callCount = 0;

        Task<ConditionalValue> Method()
        {
            callCount++;
            return Task.FromResult<ConditionalValue>(expected);
        }

        var result = await Run(Method, TimeSpan.FromSeconds(1), RetryDelay);

        Assert.Same(expected, result);
        Assert.Equal(1, callCount);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldRetryAfterUnsuccessfulResultUntilSuccess()
    {
        var expected = new SuccessfulValue();
        var callCount = 0;

        Task<ConditionalValue> Method()
        {
            callCount++;
            return Task.FromResult<ConditionalValue>(callCount == 1 ? new UnsuccessfulValue() : expected);
        }

        var result = await Run(Method, TimeSpan.FromSeconds(1), RetryDelay);

        Assert.Same(expected, result);
        Assert.Equal(2, callCount);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldReturnDefaultUnsuccessful_WhenRepeatedResultsRemainUnsuccessfulUntilTimeout()
    {
        Task<ConditionalValue> Method()
        {
            return Task.FromResult<ConditionalValue>(new UnsuccessfulValue());
        }

        var unsuccessful = Assert.IsType<UnsuccessfulValue>(await Run(Method, TimeSpan.FromMilliseconds(80), RetryDelay));

        Assert.False(unsuccessful.Succeeded);
        Assert.Null(unsuccessful.Failure);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldRetryAfterExceptionUntilSuccess()
    {
        var expected = new SuccessfulValue();
        var failure = new InvalidOperationException("fail");
        var callCount = 0;

        Task<ConditionalValue> Method()
        {
            callCount++;
            if (callCount == 1) { throw failure; }
            return Task.FromResult<ConditionalValue>(expected);
        }

        var result = await Run(Method, TimeSpan.FromSeconds(1), RetryDelay);

        Assert.Same(expected, result);
        Assert.Null(result.Failure);
        Assert.Equal(2, callCount);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldReturnSingleRetainedException_WhenTimeoutElapsesAfterCaughtException()
    {
        var expected = new InvalidOperationException("fail");
        var callCount = 0;

        Task<ConditionalValue> Method()
        {
            callCount++;
            return ThrowAfterAsync(expected, AttemptDuration);
        }

        var result = await Run(Method, TimeSpan.FromMilliseconds(5), RetryDelay);

        Assert.False(result.Succeeded);
        Assert.Same(expected, result.Failure);
        Assert.Equal(1, callCount);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldReturnAggregateExceptionInEncounterOrder_WhenTimeoutElapsesAfterMultipleCaughtExceptions()
    {
        var first = new InvalidOperationException("first");
        var second = new ArgumentException("second");
        var third = new ApplicationException("third");
        AsyncRunOptions options = null;
        var callCount = 0;

        Task<ConditionalValue> Method()
        {
            callCount++;
            if (callCount == 1) { throw first; }
            if (callCount == 2) { throw second; }
            options.Timeout = TimeSpan.Zero; // closes the window during the third attempt, no matter how long the first two took
            throw third;
        }

        var result = await Awaiter.RunUntilSuccessfulOrTimeoutAsync(Method, o =>
        {
            o.Timeout = TimeSpan.FromMinutes(1);
            o.Delay = TimeSpan.Zero;
            o.MaximumAttempts = 5; // more than expected, so that only the timeout can end the policy after three
            options = o;
        });
        var aggregate = Assert.IsType<AggregateException>(result.Failure);

        Assert.False(result.Succeeded);
        Assert.Equal(3, callCount);
        Assert.Equal(3, aggregate.InnerExceptions.Count);
        Assert.Same(first, aggregate.InnerExceptions[0]);
        Assert.Same(second, aggregate.InnerExceptions[1]);
        Assert.Same(third, aggregate.InnerExceptions[2]);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldThrowOperationCanceledException_WhenCancellationIsRequestedBeforeInitialAttempt()
    {
        var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();
        var callCount = 0;

        Task<ConditionalValue> Method()
        {
            callCount++;
            return Task.FromResult<ConditionalValue>(new SuccessfulValue());
        }

        var ex = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Run(Method, TimeSpan.FromSeconds(1), RetryDelay, cancellationToken: cancellationSource.Token));

        Assert.Equal(0, callCount);
        Assert.Equal(cancellationSource.Token, ex.CancellationToken);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldPropagateOperationCanceledException_WhenDelegateCancels()
    {
        var delegateSource = new CancellationTokenSource();
        delegateSource.Cancel();
        var callCount = 0;

        Task<ConditionalValue> Method()
        {
            callCount++;
            return Task.FromCanceled<ConditionalValue>(delegateSource.Token);
        }

        var ex = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Run(Method, TimeSpan.FromSeconds(1), RetryDelay));

        Assert.Equal(1, callCount);
        Assert.Equal(delegateSource.Token, ex.CancellationToken);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldUseResolvedCancellationTokenForRetryDelay()
    {
        var attemptSource = new CancellationTokenSource();
        var delaySource = new CancellationTokenSource();
        var resolvedTokens = new Queue<CancellationToken>(new[] { attemptSource.Token, delaySource.Token });
        var attemptCompleted = new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously);
        var callCount = 0;

        Task<ConditionalValue> Method()
        {
            callCount++;
            attemptCompleted.TrySetResult(null);
            return Task.FromResult<ConditionalValue>(new UnsuccessfulValue());
        }

        var task = Run(Method, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), cancellationTokenProvider: () => resolvedTokens.Dequeue());

        await attemptCompleted.Task;
        await Task.Delay(TimeSpan.FromMilliseconds(30));
        delaySource.Cancel();

        var ex = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);

        Assert.Equal(1, callCount);
        Assert.Equal(delaySource.Token, ex.CancellationToken);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldResolveCancellationTokenProviderBeforeEveryAttempt()
    {
        var activeSource = new CancellationTokenSource();
        var canceledSource = new CancellationTokenSource();
        canceledSource.Cancel();
        var resolvedTokens = new Queue<CancellationToken>(new[] { activeSource.Token, canceledSource.Token });
        var callCount = 0;

        Task<ConditionalValue> Method()
        {
            callCount++;
            return Task.FromResult<ConditionalValue>(new UnsuccessfulValue());
        }

        var ex = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Run(Method, TimeSpan.FromSeconds(1), TimeSpan.Zero, maximumAttempts: 2, cancellationTokenProvider: () => resolvedTokens.Dequeue()));

        Assert.Equal(1, callCount);
        Assert.Equal(canceledSource.Token, ex.CancellationToken);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldSucceedOnFinalAllowedAttempt_WhenDelayIsZero()
    {
        var expected = new SuccessfulValue();
        var callCount = 0;

        Task<ConditionalValue> Method()
        {
            callCount++;
            return Task.FromResult<ConditionalValue>(callCount < 3 ? new UnsuccessfulValue() : expected);
        }

        var result = await Run(Method, TimeSpan.FromSeconds(1), TimeSpan.Zero, maximumAttempts: 3);

        Assert.Same(expected, result);
        Assert.Equal(3, callCount);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldReturnUnsuccessfulAfterMaximumAttempts_WhenDelayIsZero()
    {
        var callCount = 0;

        Task<ConditionalValue> Method()
        {
            callCount++;
            return Task.FromResult<ConditionalValue>(new UnsuccessfulValue());
        }

        var result = await Run(Method, TimeSpan.FromSeconds(1), TimeSpan.Zero, maximumAttempts: 3);

        Assert.False(result.Succeeded);
        Assert.Null(result.Failure);
        Assert.Equal(3, callCount);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldReturnAggregateExceptionAfterMaximumAttempts_WhenDelayIsZeroAndMultipleExceptionsAreCaught()
    {
        var first = new InvalidOperationException("first");
        var second = new ArgumentException("second");
        var third = new ApplicationException("third");
        var callCount = 0;

        Task<ConditionalValue> Method()
        {
            callCount++;
            if (callCount == 1) { throw first; }
            if (callCount == 2) { throw second; }
            throw third;
        }

        var result = await Run(Method, TimeSpan.FromSeconds(1), TimeSpan.Zero, maximumAttempts: 3);
        var aggregate = Assert.IsType<AggregateException>(result.Failure);

        Assert.False(result.Succeeded);
        Assert.Equal(3, callCount);
        Assert.Equal(3, aggregate.InnerExceptions.Count);
        Assert.Same(first, aggregate.InnerExceptions[0]);
        Assert.Same(second, aggregate.InnerExceptions[1]);
        Assert.Same(third, aggregate.InnerExceptions[2]);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldAllowExactlyOneAttempt_WhenTimeoutIsZero()
    {
        var callCount = 0;

        Task<ConditionalValue> Method()
        {
            callCount++;
            return Task.FromResult<ConditionalValue>(new UnsuccessfulValue());
        }

        var result = await Run(Method, TimeSpan.Zero, RetryDelay);

        Assert.False(result.Succeeded);
        Assert.Null(result.Failure);
        Assert.Equal(1, callCount);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldNotRetryAfterTimeoutElapses()
    {
        var callCount = 0;

        Task<ConditionalValue> Method()
        {
            callCount++;
            return ReturnAfterAsync(new UnsuccessfulValue(), AttemptDuration);
        }

        var result = await Run(Method, TimeSpan.FromMilliseconds(5), TimeSpan.FromMilliseconds(200));

        Assert.False(result.Succeeded);
        Assert.Null(result.Failure);
        Assert.Equal(1, callCount);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldCapDelayToRemainingTimeoutWindow()
    {
        var callCount = 0;
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.CancelAfter(TimeSpan.FromSeconds(2));

        Task<ConditionalValue> Method()
        {
            callCount++;
            return Task.FromResult<ConditionalValue>(new UnsuccessfulValue());
        }

        var result = await Run(Method, TimeSpan.FromMilliseconds(40), TimeSpan.FromSeconds(5), cancellationToken: cancellationSource.Token);

        Assert.False(result.Succeeded);
        Assert.Null(result.Failure);
        Assert.Equal(1, callCount);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldReturnSuccess_WhenInFlightAttemptCompletesAfterTimeout()
    {
        var expected = new SuccessfulValue();
        var callCount = 0;

        Task<ConditionalValue> Method()
        {
            callCount++;
            return ReturnAfterAsync(expected, AttemptDuration);
        }

        var result = await Run(Method, TimeSpan.FromMilliseconds(5), RetryDelay);

        Assert.Same(expected, result);
        Assert.Equal(1, callCount);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldReturnUnsuccessful_WhenInFlightAttemptCompletesAfterTimeout()
    {
        var callCount = 0;

        Task<ConditionalValue> Method()
        {
            callCount++;
            return ReturnAfterAsync(new UnsuccessfulValue(), AttemptDuration);
        }

        var result = await Run(Method, TimeSpan.FromMilliseconds(5), RetryDelay);

        Assert.False(result.Succeeded);
        Assert.Null(result.Failure);
        Assert.Equal(1, callCount);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldPropagateException_WhenRejectedByExceptionFilter()
    {
        var expected = new ArgumentException("programming error");
        var callCount = 0;

        Task<ConditionalValue> Method()
        {
            callCount++;
            throw expected;
        }

        var actual = await Assert.ThrowsAsync<ArgumentException>(() => Awaiter.RunUntilSuccessfulOrTimeoutAsync(Method, o =>
        {
            o.Delay = TimeSpan.Zero;
            o.MaximumAttempts = 5;
            o.ExceptionFilter = ex => ex is not ArgumentException;
        }));

        Assert.Same(expected, actual);
        Assert.Equal(1, callCount);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldRetryOnlyExceptionsAcceptedByExceptionFilter()
    {
        var first = new TimeoutException("transient");
        var second = new ArgumentException("programming error");
        var filtered = new List<Exception>();
        var callCount = 0;

        Task<ConditionalValue> Method()
        {
            callCount++;
            return Task.FromException<ConditionalValue>(callCount == 1 ? first : second);
        }

        var actual = await Assert.ThrowsAsync<ArgumentException>(() => Awaiter.RunUntilSuccessfulOrTimeoutAsync(Method, o =>
        {
            o.Delay = TimeSpan.Zero;
            o.MaximumAttempts = 5;
            o.ExceptionFilter = ex =>
            {
                filtered.Add(ex);
                return ex is TimeoutException;
            };
        }));

        Assert.Same(second, actual);
        Assert.Equal(2, callCount);
        Assert.Equal(new Exception[] { first, second }, filtered);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldCollectExceptionsAcceptedByExceptionFilter()
    {
        var expected = new TimeoutException("transient");

        var result = await Awaiter.RunUntilSuccessfulOrTimeoutAsync(() => Task.FromException<ConditionalValue>(expected), o =>
        {
            o.Delay = TimeSpan.Zero;
            o.MaximumAttempts = 2;
            o.ExceptionFilter = ex => ex is TimeoutException;
        });

        Assert.False(result.Succeeded);
        Assert.Equal(new Exception[] { expected, expected }, Assert.IsType<AggregateException>(result.Failure).InnerExceptions);
    }

    [Theory]
    [InlineData(typeof(OperationCanceledException))]
    [InlineData(typeof(TaskCanceledException))]
    [InlineData(typeof(OutOfMemoryException))]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldNotConsultExceptionFilter_WhenExceptionIsCancellationOrFatal(Type exceptionType)
    {
        var expected = (Exception)Activator.CreateInstance(exceptionType);
        var filterCalls = 0;
        var callCount = 0;

        Task<ConditionalValue> Method()
        {
            callCount++;
            throw expected;
        }

        var actual = await Assert.ThrowsAsync(exceptionType, () => Awaiter.RunUntilSuccessfulOrTimeoutAsync(Method, o =>
        {
            o.Delay = TimeSpan.Zero;
            o.MaximumAttempts = 5;
            o.ExceptionFilter = _ =>
            {
                filterCalls++;
                return true;
            };
        }));

        Assert.Same(expected, actual);
        Assert.Equal(1, callCount);
        Assert.Equal(0, filterCalls);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldPropagateOriginalException_WhenExceptionFilterThrows()
    {
        var expected = new TimeoutException("original");

        var actual = await Assert.ThrowsAsync<TimeoutException>(() => Awaiter.RunUntilSuccessfulOrTimeoutAsync(() => Task.FromException<ConditionalValue>(expected), o =>
        {
            o.Delay = TimeSpan.Zero;
            o.MaximumAttempts = 5;
            o.ExceptionFilter = _ => throw new InvalidOperationException("filter");
        }));

        Assert.Same(expected, actual);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldInvokeRetryCallback_BeforeEveryRetry()
    {
        var thrown = new TimeoutException("thrown");
        var returned = new InvalidOperationException("returned");
        var delay = TimeSpan.FromMilliseconds(1);
        var events = new List<string>();
        var attempts = new List<AsyncRunAttempt>();
        var callCount = 0;

        Task<ConditionalValue> Method()
        {
            callCount++;
            events.Add("attempt " + callCount);
            switch (callCount)
            {
                case 1:
                    throw thrown;
                case 2:
                    return Task.FromResult<ConditionalValue>(new UnsuccessfulValue(returned));
                case 3:
                    return Task.FromResult<ConditionalValue>(new UnsuccessfulValue());
                default:
                    return Task.FromResult<ConditionalValue>(new SuccessfulValue());
            }
        }

        var result = await Awaiter.RunUntilSuccessfulOrTimeoutAsync(Method, o =>
        {
            o.Timeout = TimeSpan.FromMinutes(1);
            o.Delay = delay;
            o.RetryCallback = attempt =>
            {
                events.Add("retry " + attempt.Number);
                attempts.Add(attempt);
            };
        });

        Assert.True(result.Succeeded);
        Assert.Equal(new[] { "attempt 1", "retry 1", "attempt 2", "retry 2", "attempt 3", "retry 3", "attempt 4" }, events);
        Assert.Equal(new Exception[] { thrown, returned, null }, attempts.ConvertAll(a => a.Failure));
        Assert.All(attempts, a => Assert.Equal(delay, a.Delay));
        Assert.True(attempts[0].Elapsed >= TimeSpan.Zero);
        Assert.True(attempts[1].Elapsed > attempts[0].Elapsed);
        Assert.True(attempts[2].Elapsed > attempts[1].Elapsed);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldNotInvokeRetryCallback_WhenNoAttemptFollows()
    {
        var callbacks = new List<int>();
        Action<AsyncRunAttempt> callback = attempt => callbacks.Add(attempt.Number);

        await Awaiter.RunUntilSuccessfulOrTimeoutAsync(() => Task.FromResult<ConditionalValue>(new SuccessfulValue()), o => o.RetryCallback = callback);
        Assert.Empty(callbacks);

        await Awaiter.RunUntilSuccessfulOrTimeoutAsync(() => Task.FromResult<ConditionalValue>(new UnsuccessfulValue()), o =>
        {
            o.Timeout = TimeSpan.FromMilliseconds(10);
            o.Delay = TimeSpan.FromMinutes(1); // the window closes before the delay has passed
            o.RetryCallback = callback;
        });
        Assert.Empty(callbacks);

        await Awaiter.RunUntilSuccessfulOrTimeoutAsync(() => Task.FromResult<ConditionalValue>(new UnsuccessfulValue()), o =>
        {
            o.Timeout = TimeSpan.FromMinutes(1);
            o.Delay = TimeSpan.Zero;
            o.MaximumAttempts = 3;
            o.RetryCallback = callback;
        });
        Assert.Equal(new[] { 1, 2 }, callbacks);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldNotBeginDelay_WhenTimeoutElapsesDuringRetryCallback()
    {
        AsyncRunOptions options = null;
        var callbacks = 0;
        var callCount = 0;
        var resolvedTokens = 0;

        Task<ConditionalValue> Method()
        {
            callCount++;
            return Task.FromResult<ConditionalValue>(new UnsuccessfulValue());
        }

        var result = await Awaiter.RunUntilSuccessfulOrTimeoutAsync(Method, o =>
        {
            o.Timeout = TimeSpan.FromMinutes(1);
            o.Delay = TimeSpan.FromMilliseconds(1);
            o.CancellationTokenProvider = () =>
            {
                resolvedTokens++;
                return CancellationToken.None;
            };
            o.RetryCallback = _ =>
            {
                callbacks++;
                options.Timeout = TimeSpan.Zero; // closes the window while the callback is running
            };
            options = o;
        });

        Assert.False(result.Succeeded);
        Assert.Equal(1, callCount);
        Assert.Equal(1, callbacks);
        Assert.Equal(2, resolvedTokens); // resolved for the attempt and the callback; a delay would have resolved it once more
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldNotInvokeRetryCallback_WhenAttemptRequestsCancellation()
    {
        var callbacks = 0;
        var callCount = 0;

        using (var cts = new CancellationTokenSource())
        {
            Task<ConditionalValue> Method()
            {
                callCount++;
                cts.Cancel();
                return Task.FromResult<ConditionalValue>(new UnsuccessfulValue());
            }

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Awaiter.RunUntilSuccessfulOrTimeoutAsync(Method, o =>
            {
                o.Timeout = TimeSpan.FromMinutes(1);
                o.CancellationToken = cts.Token;
                o.RetryCallback = _ =>
                {
                    callbacks++;
                    throw new InvalidOperationException("hides the cancellation");
                };
            }));
        }

        Assert.Equal(1, callCount);
        Assert.Equal(0, callbacks);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldReportDelayInWholeMilliseconds_WhenDelayIsFractional()
    {
        var delays = new List<TimeSpan>();

        await Awaiter.RunUntilSuccessfulOrTimeoutAsync(() => Task.FromResult<ConditionalValue>(new UnsuccessfulValue()), o =>
        {
            o.Timeout = TimeSpan.FromMinutes(1);
            o.Delay = TimeSpan.FromTicks(1);
            o.MaximumAttempts = 2;
            o.RetryCallback = attempt => delays.Add(attempt.Delay);
        });

        Assert.Equal(new[] { TimeSpan.FromMilliseconds(1) }, delays);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldPropagateException_WhenRetryCallbackThrows()
    {
        var expected = new InvalidOperationException("callback");
        var callCount = 0;

        Task<ConditionalValue> Method()
        {
            callCount++;
            return Task.FromResult<ConditionalValue>(new UnsuccessfulValue());
        }

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => Awaiter.RunUntilSuccessfulOrTimeoutAsync(Method, o => o.RetryCallback = _ => throw expected));

        Assert.Same(expected, actual);
        Assert.Equal(1, callCount);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldNotBeginNextAttempt_WhenRetryCallbackRequestsCancellation()
    {
        var callCount = 0;

        Task<ConditionalValue> Method()
        {
            callCount++;
            return Task.FromResult<ConditionalValue>(new UnsuccessfulValue());
        }

        using (var cts = new CancellationTokenSource())
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Awaiter.RunUntilSuccessfulOrTimeoutAsync(Method, o =>
            {
                o.Delay = TimeSpan.FromMinutes(1);
                o.Timeout = TimeSpan.FromMinutes(5);
                o.CancellationToken = cts.Token;
                o.RetryCallback = _ => cts.Cancel();
            }));
        }

        Assert.Equal(1, callCount);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldPreserveSuccessfulValueOfTResult_WhenMatchedByPattern()
    {
        var expected = new SuccessfulValue<int>(42);
        var callCount = 0;

        Task<ConditionalValue> Method()
        {
            callCount++;
            return Task.FromResult<ConditionalValue>(callCount == 1 ? new UnsuccessfulValue<int>() : expected);
        }

        var outcome = await Run(Method, TimeSpan.FromMinutes(1), TimeSpan.Zero, 5);

        Assert.Same(expected, outcome);
        Assert.True(outcome is SuccessfulValue<int> success && success.Result == 42);
        Assert.Equal(2, callCount);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutAsync_ShouldReturnConditionalValue_WhenAsynchronousLambdaExpressionProvidesResult()
    {
        static Task<ConditionalValue<int>> Method() => Task.FromResult<ConditionalValue<int>>(new SuccessfulValue<int>(42));

        Task<ConditionalValue> fromBaseType = Awaiter.RunUntilSuccessfulOrTimeoutAsync(async () => await Method());
        Task<ConditionalValue> fromDerivedType = Awaiter.RunUntilSuccessfulOrTimeoutAsync(async () =>
        {
            await Task.Yield();
            return new SuccessfulValue<int>(42);
        });

        Assert.Equal(42, Assert.IsType<SuccessfulValue<int>>(await fromBaseType).Result);
        Assert.Equal(42, Assert.IsType<SuccessfulValue<int>>(await fromDerivedType).Result);
    }

    [Fact]
    public void RunUntilSuccessfulOrTimeoutWithResultAsync_ShouldThrowArgumentNullException_WhenMethodIsNullBeforeSetupIsEvaluated()
    {
        var setupCalls = 0;

        Assert.Throws<ArgumentNullException>("method", (Action)(() => Awaiter.RunUntilSuccessfulOrTimeoutWithResultAsync<int>(null, _ => { setupCalls++; })));

        Assert.Equal(0, setupCalls);
    }

    [Fact]
    public void RunUntilSuccessfulOrTimeoutWithResultAsync_ShouldThrowArgumentException_WhenSetupConfiguresInvalidOptions()
    {
        var callCount = 0;

        Task<ConditionalValue<int>> Method()
        {
            callCount++;
            return Task.FromResult<ConditionalValue<int>>(new SuccessfulValue<int>(42));
        }

        Assert.Throws<ArgumentException>("setup", (Action)(() => Awaiter.RunUntilSuccessfulOrTimeoutWithResultAsync(Method, o => o.Timeout = TimeSpan.FromMilliseconds(-1))));

        Assert.Equal(0, callCount);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutWithResultAsync_ShouldThrowInvalidOperationException_WhenDelegateReturnsNullConditionalValue()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => Awaiter.RunUntilSuccessfulOrTimeoutWithResultAsync(() => Task.FromResult<ConditionalValue<int>>(null)));
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutWithResultAsync_ShouldReturnOriginalConditionalValue_WhenRetrySucceeds()
    {
        var expected = new SuccessfulValue<int>(42);
        var callCount = 0;

        Task<ConditionalValue<int>> Method()
        {
            callCount++;
            if (callCount == 1) { throw new TimeoutException(); }
            return Task.FromResult<ConditionalValue<int>>(callCount == 2 ? new UnsuccessfulValue<int>() : expected);
        }

        var result = await Awaiter.RunUntilSuccessfulOrTimeoutWithResultAsync(Method, Configure(TimeSpan.FromMinutes(1), TimeSpan.Zero, 5));

        Assert.Same(expected, result);
        Assert.Equal(42, result.Result);
        Assert.Equal(3, callCount);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutWithResultAsync_ShouldReturnUnsuccessfulValueOfTResult_WhenNoAttemptSucceeds()
    {
        var expected = new TimeoutException("transient");

        var single = await Awaiter.RunUntilSuccessfulOrTimeoutWithResultAsync(() => Task.FromException<ConditionalValue<string>>(expected), Configure(TimeSpan.FromMinutes(1), TimeSpan.Zero, 1));
        var multiple = await Awaiter.RunUntilSuccessfulOrTimeoutWithResultAsync(() => Task.FromException<ConditionalValue<string>>(expected), Configure(TimeSpan.FromMinutes(1), TimeSpan.Zero, 2));
        var none = await Awaiter.RunUntilSuccessfulOrTimeoutWithResultAsync(() => Task.FromResult<ConditionalValue<string>>(new UnsuccessfulValue<string>("ignored")), Configure(TimeSpan.FromMinutes(1), TimeSpan.Zero, 2));

        Assert.All(new[] { single, multiple, none }, value =>
        {
            Assert.IsType<UnsuccessfulValue<string>>(value);
            Assert.Null(value.Result);
        });
        Assert.Same(expected, single.Failure);
        Assert.Equal(new Exception[] { expected, expected }, Assert.IsType<AggregateException>(multiple.Failure).InnerExceptions);
        Assert.Null(none.Failure);
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutWithResultAsync_ShouldInferTypeOfResult_WhenDelegateReturnsConditionalValueOfTResult()
    {
        static Task<ConditionalValue<int>> Method() => Task.FromResult<ConditionalValue<int>>(new SuccessfulValue<int>(42));
        Func<Task<ConditionalValue<int>>> reusable = Method;

        ConditionalValue<int> fromMethodGroup = await Awaiter.RunUntilSuccessfulOrTimeoutWithResultAsync(Method);
        ConditionalValue<int> fromDelegate = await Awaiter.RunUntilSuccessfulOrTimeoutWithResultAsync(reusable);
        ConditionalValue<int> fromLambdaExpression = await Awaiter.RunUntilSuccessfulOrTimeoutWithResultAsync(() => Method());
        ConditionalValue<int> fromAsynchronousLambdaExpression = await Awaiter.RunUntilSuccessfulOrTimeoutWithResultAsync(async () => await Method());

        Assert.All(new[] { fromMethodGroup, fromDelegate, fromLambdaExpression, fromAsynchronousLambdaExpression }, value => Assert.Equal(42, value.Result));
    }

    [Fact]
    public async Task RunUntilSuccessfulOrTimeoutWithResultAsync_ShouldProvideResult_WhenTypeArgumentIsSpecifiedForAsynchronousLambdaExpression()
    {
        var callCount = 0;

        var result = await Awaiter.RunUntilSuccessfulOrTimeoutWithResultAsync<int>(async () =>
        {
            await Task.Yield();
            callCount++;
            if (callCount == 1) { return new UnsuccessfulValue<int>(); }
            return new SuccessfulValue<int>(42);
        }, Configure(TimeSpan.FromMinutes(1), TimeSpan.Zero, 5));

        Assert.True(result.Succeeded);
        Assert.Equal(42, result.Result);
        Assert.Equal(2, callCount);
    }

    private static Task<ConditionalValue> Run(Func<Task<ConditionalValue>> method, TimeSpan timeout, TimeSpan delay, int maximumAttempts = 0, CancellationToken? cancellationToken = null, Func<CancellationToken> cancellationTokenProvider = null)
    {
        return Awaiter.RunUntilSuccessfulOrTimeoutAsync(method, Configure(timeout, delay, maximumAttempts, cancellationToken, cancellationTokenProvider));
    }

    private static Action<AsyncRunOptions> Configure(TimeSpan timeout, TimeSpan delay, int maximumAttempts = 0, CancellationToken? cancellationToken = null, Func<CancellationToken> cancellationTokenProvider = null)
    {
        return o =>
        {
            o.Timeout = timeout;
            o.Delay = delay;
            o.MaximumAttempts = maximumAttempts;
            if (cancellationToken.HasValue) { o.CancellationToken = cancellationToken.Value; }
            if (cancellationTokenProvider != null) { o.CancellationTokenProvider = cancellationTokenProvider; }
        };
    }

    private static async Task<ConditionalValue> ReturnAfterAsync(ConditionalValue result, TimeSpan delay)
    {
        await Task.Delay(delay).ConfigureAwait(false);
        return result;
    }

    private static async Task<ConditionalValue> ThrowAfterAsync(Exception exception, TimeSpan delay)
    {
        await Task.Delay(delay).ConfigureAwait(false);
        throw exception;
    }
}
