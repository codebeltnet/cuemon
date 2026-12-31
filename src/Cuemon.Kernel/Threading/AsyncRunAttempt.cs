using System;

namespace Cuemon.Threading;
/// <summary>
/// Provides information about an unsuccessful attempt for which a retry is scheduled. This class cannot be inherited.
/// </summary>
/// <seealso cref="AsyncRunOptions.RetryCallback"/>
/// <seealso cref="Awaiter"/>
public sealed class AsyncRunAttempt
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AsyncRunAttempt"/> class.
    /// </summary>
    /// <param name="number">The number of the unsuccessful attempt, where the initial attempt is 1.</param>
    /// <param name="elapsed">The time elapsed since the initial attempt began.</param>
    /// <param name="delay">The scheduled time to wait before the next attempt begins.</param>
    /// <param name="failure">The reason that the attempt was unsuccessful, if known.</param>
    public AsyncRunAttempt(int number, TimeSpan elapsed, TimeSpan delay, Exception failure = null)
    {
        Number = number;
        Elapsed = elapsed;
        Delay = delay;
        Failure = failure;
    }

    /// <summary>
    /// Gets the number of the unsuccessful attempt.
    /// </summary>
    /// <value>The number of the unsuccessful attempt, where the initial attempt is 1.</value>
    public int Number { get; }

    /// <summary>
    /// Gets the time elapsed since the initial attempt began.
    /// </summary>
    /// <value>The time elapsed since the initial attempt began.</value>
    public TimeSpan Elapsed { get; }

    /// <summary>
    /// Gets the scheduled time to wait before the next attempt begins.
    /// </summary>
    /// <value>The scheduled time to wait before the next attempt begins.</value>
    public TimeSpan Delay { get; }

    /// <summary>
    /// Gets the reason that the attempt was unsuccessful.
    /// </summary>
    /// <value>The exception that was thrown by the attempt -or- the <see cref="ConditionalValue.Failure"/> of the value it returned; <c>null</c> when an unsuccessful value was returned without a reason.</value>
    public Exception Failure { get; }
}
