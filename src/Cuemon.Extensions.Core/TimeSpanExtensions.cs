using System;

namespace Cuemon.Extensions;
/// <summary>
/// Extension methods for the <see cref="TimeSpan"/> struct.
/// </summary>
public static class TimeSpanExtensions
{
    /// <summary>
    /// Represents the number of ticks in 1 nanosecond. This field is constant.
    /// </summary>
    public const double TicksPerNanosecond = 0.01;

    /// <summary>
    /// Represents the number of ticks in 1 microsecond. This field is constant.
    /// </summary>
    public const double TicksPerMicrosecond = TicksPerNanosecond * 1000;

    /// <summary>
    /// Gets the total number of nanoseconds represented by the specified <see cref="TimeSpan"/> structure.
    /// </summary>
    /// <param name="value">The <see cref="TimeSpan"/> to extend.</param>
    /// <returns>The total number of nanoseconds represented by the specified <see cref="TimeSpan"/> structure.</returns>
    public static double GetTotalNanoseconds(this TimeSpan value)
    {
        return value.Ticks / TicksPerNanosecond;
    }

    /// <summary>
    /// Gets the total number of microseconds represented by the specified <see cref="TimeSpan"/> structure.
    /// </summary>
    /// <param name="value">The <see cref="TimeSpan"/> to extend.</param>
    /// <returns>The total number of microseconds represented by the specified <see cref="TimeSpan"/> structure.</returns>
    public static double GetTotalMicroseconds(this TimeSpan value)
    {
        return value.Ticks / TicksPerMicrosecond;
    }

    /// <summary>
    /// Returns a <see cref="TimeSpan"/> value that is rounded towards negative infinity.
    /// </summary>
    /// <param name="value">A <see cref="TimeSpan"/> value to be rounded.</param>
    /// <param name="interval">The <see cref="TimeSpan"/> value that specifies the rounding of <paramref name="value"/>.</param>
    /// <returns>A <see cref="TimeSpan"/> value that is rounded towards negative infinity.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="interval"/> is <see cref="TimeSpan.Zero"/>.
    /// </exception>
    /// <exception cref="OverflowException">
    /// The rounded result is outside the range of <see cref="TimeSpan"/>.
    /// </exception>
    public static TimeSpan Floor(this TimeSpan value, TimeSpan interval)
    {
        return Round(value, interval, VerticalDirection.Down);
    }

    /// <summary>
    /// Returns a <see cref="TimeSpan"/> value that is rounded towards negative infinity.
    /// </summary>
    /// <param name="value">A <see cref="TimeSpan"/> value to be rounded.</param>
    /// <param name="interval">The <see cref="double"/> value that in combination with <paramref name="timeUnit"/> specifies the rounding of <paramref name="value"/>.</param>
    /// <param name="timeUnit">One of the enumeration values that specifies the time unit of <paramref name="interval"/>.</param>
    /// <returns>A <see cref="TimeSpan"/> value that is rounded towards negative infinity.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="interval"/> is 0.
    /// </exception>
    /// <exception cref="OverflowException">
    /// The rounded result is outside the range of <see cref="TimeSpan"/>.
    /// </exception>
    public static TimeSpan Floor(this TimeSpan value, double interval, TimeUnit timeUnit)
    {
        return Round(value, interval, timeUnit, VerticalDirection.Down);
    }

    /// <summary>
    /// Returns a <see cref="TimeSpan"/> value that is rounded towards positive infinity.
    /// </summary>
    /// <param name="value">A <see cref="TimeSpan"/> value to be rounded.</param>
    /// <param name="interval">The <see cref="TimeSpan"/> value that specifies the rounding of <paramref name="value"/>.</param>
    /// <returns>A <see cref="TimeSpan"/> value that is rounded towards positive infinity.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="interval"/> is <see cref="TimeSpan.Zero"/>.
    /// </exception>
    /// <exception cref="OverflowException">
    /// The rounded result is outside the range of <see cref="TimeSpan"/>.
    /// </exception>
    public static TimeSpan Ceiling(this TimeSpan value, TimeSpan interval)
    {
        return Round(value, interval, VerticalDirection.Up);
    }

    /// <summary>
    /// Returns a <see cref="TimeSpan"/> value that is rounded towards positive infinity.
    /// </summary>
    /// <param name="value">A <see cref="TimeSpan"/> value to be rounded.</param>
    /// <param name="interval">The <see cref="double"/> value that in combination with <paramref name="timeUnit"/> specifies the rounding of <paramref name="value"/>.</param>
    /// <param name="timeUnit">One of the enumeration values that specifies the time unit of <paramref name="interval"/>.</param>
    /// <returns>A <see cref="TimeSpan"/> value that is rounded towards positive infinity.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="interval"/> is 0.
    /// </exception>
    /// <exception cref="OverflowException">
    /// The rounded result is outside the range of <see cref="TimeSpan"/>.
    /// </exception>
    public static TimeSpan Ceiling(this TimeSpan value, double interval, TimeUnit timeUnit)
    {
        return Round(value, interval, timeUnit, VerticalDirection.Up);
    }

    /// <summary>
    /// Returns a <see cref="TimeSpan"/> value that is rounded either towards negative infinity or positive infinity.
    /// </summary>
    /// <param name="value">A <see cref="TimeSpan"/> value to be rounded.</param>
    /// <param name="interval">The <see cref="double"/> value that in combination with <paramref name="timeUnit"/> specifies the rounding of <paramref name="value"/>.</param>
    /// <param name="timeUnit">One of the enumeration values that specifies the time unit of <paramref name="interval"/>.</param>
    /// <param name="direction">One of the enumeration values that specifies the direction of the rounding.</param>
    /// <returns>A <see cref="TimeSpan"/> value that is rounded either towards negative infinity or positive infinity.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="direction"/> is an invalid enumeration value -or- <paramref name="interval"/> is 0.
    /// </exception>
    /// <exception cref="OverflowException">
    /// The rounded result is outside the range of <see cref="TimeSpan"/>.
    /// </exception>
    public static TimeSpan Round(this TimeSpan value, double interval, TimeUnit timeUnit, VerticalDirection direction)
    {
        return Round(value, Decorator.Enclose(interval).ToTimeSpan(timeUnit), direction);
    }

    /// <summary>
    /// Returns a <see cref="TimeSpan"/> value that is rounded either towards negative infinity or positive infinity.
    /// </summary>
    /// <param name="value">A <see cref="TimeSpan"/> value to be rounded.</param>
    /// <param name="interval">The <see cref="TimeSpan"/> value that specifies the rounding of <paramref name="value"/>.</param>
    /// <param name="direction">One of the enumeration values that specifies the direction of the rounding.</param>
    /// <returns>A <see cref="TimeSpan"/> value that is rounded either towards negative infinity or positive infinity.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="direction"/> is an invalid enumeration value -or- <paramref name="interval"/> is <see cref="TimeSpan.Zero"/>.
    /// </exception>
    /// <exception cref="OverflowException">
    /// The rounded result is outside the range of <see cref="TimeSpan"/>.
    /// </exception>
    public static TimeSpan Round(this TimeSpan value, TimeSpan interval, VerticalDirection direction)
    {
        Validator.ThrowIfEqual(interval, TimeSpan.Zero, nameof(interval));
        long valueTicks = interval < TimeSpan.Zero ? value.Add(interval).Ticks : value.Ticks;
        long remainder;
        long adjustment;
        if (interval == TimeSpan.MinValue)
        {
            remainder = value.Ticks;
            adjustment = remainder == 0 ? 0 : -valueTicks;
        }
        else
        {
            long absoluteIntervalTicks = Math.Abs(interval.Ticks);
            remainder = valueTicks % absoluteIntervalTicks;
            if (remainder < 0) { remainder += absoluteIntervalTicks; } // the remainder has the sign of the dividend; the distance to the lower interval is never negative
            adjustment = remainder == 0 ? 0 : absoluteIntervalTicks - remainder;
        }

        switch (direction)
        {
            case VerticalDirection.Up:
                return new TimeSpan(checked(valueTicks + adjustment));
            case VerticalDirection.Down:
                return new TimeSpan(checked(valueTicks - remainder));
            default:
                throw new ArgumentOutOfRangeException(nameof(direction));
        }
    }
}
