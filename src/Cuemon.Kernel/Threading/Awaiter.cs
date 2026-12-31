using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;

namespace Cuemon.Threading;
/// <summary>
/// Provides a set of static methods for awaiting asynchronous operations.
/// </summary>
public static class Awaiter
{
    /// <summary>
    /// Repeatedly invokes the specified asynchronous <paramref name="method"/> until it succeeds, cancellation is requested, the configured attempt limit is reached, or the configured <see cref="AsyncRunOptions.Timeout"/> retry window closes.
    /// </summary>
    /// <param name="method">The asynchronous function delegate to execute, returning a <see cref="ConditionalValue"/> indicating success or failure.</param>
    /// <param name="setup">The <see cref="AsyncRunOptions"/> which may be configured.</param>
    /// <returns>
    /// A task that represents the asynchronous operation. The task result contains the successful <see cref="ConditionalValue"/> returned by <paramref name="method"/>, or an unsuccessful value that aggregates caught exceptions when the retry policy completes without success.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="method"/> cannot be null.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// The configured <see cref="AsyncRunOptions"/> are not in a valid state.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="method"/> completed successfully but returned a null <see cref="ConditionalValue"/>.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// Cancellation was requested before an attempt began, while a retry delay was pending, or <paramref name="method"/> threw an <see cref="OperationCanceledException"/>.
    /// </exception>
    /// <remarks>
    /// The retry window begins immediately before the initial invocation. The initial invocation always occurs, even when <see cref="AsyncRunOptions.Timeout"/> is <see cref="TimeSpan.Zero"/>.
    /// No new invocation begins after the timeout deadline or once <see cref="AsyncRunOptions.MaximumAttempts"/> is reached. After an unsuccessful attempt or a caught exception, the next delay is capped to the smaller of <see cref="AsyncRunOptions.Delay"/> and the remaining timeout window. When the configured delay exceeds the remaining timeout window, the operation waits out the remainder of the window and completes without starting another invocation. Positive fractional-millisecond retry delays are rounded up to the next whole millisecond when the delay is scheduled.
    /// When <see cref="AsyncRunOptions.Delay"/> is <see cref="TimeSpan.Zero"/>, <see cref="AsyncRunOptions.MaximumAttempts"/> must be configured with a positive value.
    /// <para>
    /// Cancellation is resolved from <see cref="AsyncOptions.CancellationToken"/> immediately before each attempt, immediately before each invocation of <see cref="AsyncRunOptions.RetryCallback"/>, and immediately before each retry delay.
    /// Because this overload does not pass a <see cref="System.Threading.CancellationToken"/> into <paramref name="method"/>, timeout and cancellation cannot terminate work that is already executing inside the delegate; they only prevent additional retries or delays once the current invocation completes.
    /// </para>
    /// <para>
    /// A completed invocation returning <c>null</c> is treated as a programming error and causes an <see cref="InvalidOperationException"/> without retrying.
    /// Potential exceptions thrown by <paramref name="method"/> are caught and collected; <see cref="AsyncRunOptions.ExceptionFilter"/> may narrow down which. If the operation does not succeed before the retry policy completes, <see cref="UnsuccessfulValue"/> will be conditionally initialized as follows:
    /// 1: No caught exceptions; initialized with the default constructor.
    /// 2: One caught exception; initialized with the caught exception.
    /// 3: Two or more caught exceptions; initialized with an <see cref="AggregateException"/> containing the caught exceptions in encounter order.
    /// </para>
    /// <para>
    /// Timeout does not abort an invocation already in progress. The current invocation is allowed to complete, and a successful result is returned even when it arrives after the timeout deadline.
    /// If an in-flight invocation completes unsuccessfully or throws after the deadline, the retry policy ends without another delay or attempt.
    /// </para>
    /// <para>
    /// An exception that is rejected by <see cref="AsyncRunOptions.ExceptionFilter"/>, or thrown by <see cref="AsyncRunOptions.RetryCallback"/>, propagates as is; exceptions caught from earlier attempts are not included.
    /// </para>
    /// </remarks>
    public static Task<ConditionalValue> RunUntilSuccessfulOrTimeoutAsync(Func<Task<ConditionalValue>> method, Action<AsyncRunOptions> setup = null)
    {
        Validator.ThrowIfNull(method);
        Validator.ThrowIfInvalidConfigurator(setup, out var options);
        return RunUntilSuccessfulOrTimeoutCoreAsync(method, options, failure => new UnsuccessfulValue(failure));
    }

    /// <summary>
    /// Repeatedly invokes the specified asynchronous <paramref name="method"/> until it succeeds, cancellation is requested, the configured attempt limit is reached, or the configured <see cref="AsyncRunOptions.Timeout"/> retry window closes.
    /// </summary>
    /// <typeparam name="TResult">The type of the result that a successful invocation of <paramref name="method"/> provides.</typeparam>
    /// <param name="method">The asynchronous function delegate to execute, returning a <see cref="ConditionalValue{TResult}"/> indicating success or failure.</param>
    /// <param name="setup">The <see cref="AsyncRunOptions"/> which may be configured.</param>
    /// <returns>
    /// A task that represents the asynchronous operation. The task result contains the successful <see cref="ConditionalValue{TResult}"/> returned by <paramref name="method"/>, or an unsuccessful value that aggregates caught exceptions when the retry policy completes without success.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="method"/> cannot be null.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// The configured <see cref="AsyncRunOptions"/> are not in a valid state.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="method"/> completed successfully but returned a null <see cref="ConditionalValue{TResult}"/>.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// Cancellation was requested before an attempt began, while a retry delay was pending, or <paramref name="method"/> threw an <see cref="OperationCanceledException"/>.
    /// </exception>
    /// <remarks>
    /// Apart from providing a strongly typed <see cref="ConditionalValue{TResult}.Result"/>, this method behaves exactly as <see cref="RunUntilSuccessfulOrTimeoutAsync(Func{Task{ConditionalValue}},Action{AsyncRunOptions})"/>.
    /// Choose this method when the result of a successful invocation is needed afterward; choose the other when it only matters whether the operation succeeded, or when the type of a successful value is determined by pattern matching.
    /// </remarks>
    public static Task<ConditionalValue<TResult>> RunUntilSuccessfulOrTimeoutWithResultAsync<TResult>(Func<Task<ConditionalValue<TResult>>> method, Action<AsyncRunOptions> setup = null)
    {
        Validator.ThrowIfNull(method);
        Validator.ThrowIfInvalidConfigurator(setup, out var options);
        return RunUntilSuccessfulOrTimeoutCoreAsync(method, options, failure => new UnsuccessfulValue<TResult>(failure));
    }

    private static async Task<TValue> RunUntilSuccessfulOrTimeoutCoreAsync<TValue>(Func<Task<TValue>> method, AsyncRunOptions options, Func<Exception, TValue> unsuccessfulValueFactory) where TValue : ConditionalValue
    {
        var startedAt = Stopwatch.GetTimestamp();
        var attemptCount = 0;
        Exception firstException = null;
        List<Exception> exceptions = null;

        while (attemptCount == 0 || !HasReachedTimeout(startedAt, options.Timeout))
        {
            var attemptToken = options.CancellationToken;
            attemptToken.ThrowIfCancellationRequested();
            attemptCount++;

            Exception failure = null;
            TValue conditionalValue = null;
            try
            {
                conditionalValue = await method().ConfigureAwait(false);
            }
            catch (Exception ex) when (CanRetry(ex, options))
            {
                failure = ex;
                CaptureException(ref firstException, ref exceptions, ex);
            }

            if (failure == null)
            {
                if (conditionalValue == null) { throw new InvalidOperationException("The specified delegate returned a null ConditionalValue."); }
                if (conditionalValue.Succeeded) { return conditionalValue; }
                failure = conditionalValue.Failure;
            }

            if (!TryScheduleRetry(startedAt, options, attemptCount, failure, out var retryDelay, out var stopAfterDelay)) { break; }
            await DelayAsync(options, retryDelay).ConfigureAwait(false);
            if (stopAfterDelay) { break; }
        }

        return unsuccessfulValueFactory(exceptions == null ? firstException : new AggregateException(exceptions));
    }

    private static bool CanRetry(Exception exception, AsyncRunOptions options)
    {
        return exception is not OperationCanceledException && Patterns.IsRecoverableException(exception) && (options.ExceptionFilter == null || options.ExceptionFilter(exception));
    }

    private static bool HasReachedTimeout(long startedAt, TimeSpan timeout)
    {
        return GetElapsedTime(startedAt) >= timeout;
    }

    private static bool TryScheduleRetry(long startedAt, AsyncRunOptions options, int attemptCount, Exception failure, out TimeSpan delay, out bool stopAfterDelay)
    {
        if (!TryGetRetryDelay(startedAt, options, attemptCount, out delay, out stopAfterDelay)) { return false; }
        if (stopAfterDelay || options.RetryCallback == null) { return true; }

        var callbackToken = options.CancellationToken;
        callbackToken.ThrowIfCancellationRequested();
        options.RetryCallback(new AsyncRunAttempt(attemptCount, GetElapsedTime(startedAt), delay, failure));

        // The callback spends time of the retry window; cap the delay to what is left of it.
        return TryGetRetryDelay(startedAt, options, attemptCount, out delay, out stopAfterDelay);
    }

    private static bool TryGetRetryDelay(long startedAt, AsyncRunOptions options, int attemptCount, out TimeSpan delay, out bool stopAfterDelay)
    {
        stopAfterDelay = false;

        if (options.MaximumAttempts > 0 && attemptCount >= options.MaximumAttempts)
        {
            delay = TimeSpan.Zero;
            return false;
        }

        var remaining = options.Timeout - GetElapsedTime(startedAt);
        if (remaining <= TimeSpan.Zero)
        {
            delay = TimeSpan.Zero;
            return false;
        }

        if (options.Delay > remaining)
        {
            delay = NormalizeDelay(remaining);
            stopAfterDelay = true;
            return true;
        }

        delay = NormalizeDelay(options.Delay);
        return true;
    }

    private static TimeSpan GetElapsedTime(long startedAt)
    {
#if NET10_0_OR_GREATER
        return Stopwatch.GetElapsedTime(startedAt);
#else
        var elapsedTimestamp = Stopwatch.GetTimestamp() - startedAt;

        var wholeSeconds = elapsedTimestamp / Stopwatch.Frequency;

        var remainingTimestamp = elapsedTimestamp % Stopwatch.Frequency;

        var elapsedTicks =
            (wholeSeconds * TimeSpan.TicksPerSecond) +
            ((remainingTimestamp * TimeSpan.TicksPerSecond) /
             Stopwatch.Frequency);

        return TimeSpan.FromTicks(elapsedTicks);
#endif
    }

    private static Task DelayAsync(AsyncRunOptions options, TimeSpan delay)
    {
        if (delay == TimeSpan.Zero) { return Task.CompletedTask; }

        var delayToken = options.CancellationToken;
        delayToken.ThrowIfCancellationRequested();
        return Task.Delay(delay, delayToken);
    }

    private static TimeSpan NormalizeDelay(TimeSpan delay)
    {
        var remainder = delay.Ticks % TimeSpan.TicksPerMillisecond;
        if (remainder == 0) { return delay; }

        // Task.Delay uses whole-millisecond resolution; round up so capped retry windows do not collapse into zero-length delays.
        var adjustment = TimeSpan.TicksPerMillisecond - remainder;
        return delay.Ticks > TimeSpan.MaxValue.Ticks - adjustment
            ? TimeSpan.MaxValue
            : TimeSpan.FromTicks(delay.Ticks + adjustment);
    }

    private static void CaptureException(ref Exception firstException, ref List<Exception> exceptions, Exception exception)
    {
        if (firstException == null)
        {
            firstException = exception;
            return;
        }

        if (exceptions == null)
        {
            exceptions = new List<Exception>
            {
                firstException,
                exception
            };
            return;
        }

        exceptions.Add(exception);
    }
}
