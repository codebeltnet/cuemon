using System;
using System.Globalization;
using System.Linq;
using Cuemon.Collections.Generic;

namespace Cuemon;
/// <summary>
/// Represents a <see cref="DateTime"/> interval between two <see cref="DateTime"/> values.
/// </summary>
public readonly struct DateSpan : IEquatable<DateSpan>
{
    private readonly DateTime _lower;
    private readonly DateTime _upper;
    private readonly Calendar _calendar;
    private readonly ulong _calendarId;
    private const ulong Hash = 14695981039346656037;
    private const ulong Prime = 1099511628211;

    /// <summary>
	/// Initializes a new instance of the <see cref="DateSpan"/> structure with a default <see cref="DateTime"/> value set to <see cref="DateTime.Today"/>.
	/// </summary>
	/// <param name="start">A <see cref="DateTime"/> value for the <see cref="DateSpan"/> calculation.</param>
	public DateSpan(DateTime start) : this(start, DateTime.Today)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DateSpan"/> structure with a default <see cref="Calendar"/> value from the <see cref="CultureInfo.InvariantCulture"/> class.
    /// </summary>
    /// <param name="start">A <see cref="DateTime"/> value for the <see cref="DateSpan"/> calculation.</param>
    /// <param name="end">A <see cref="DateTime"/> value for the <see cref="DateSpan"/> calculation.</param>
    public DateSpan(DateTime start, DateTime end) : this(start, end, CultureInfo.InvariantCulture.Calendar)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DateSpan"/> structure.
    /// </summary>
    /// <param name="start">A <see cref="DateTime"/> value for the <see cref="DateSpan"/> calculation.</param>
    /// <param name="end">A <see cref="DateTime"/> value for the <see cref="DateSpan"/> calculation.</param>
    /// <param name="calendar">The <see cref="Calendar"/> that applies to this <see cref="DateSpan"/>.</param>
    public DateSpan(DateTime start, DateTime end, Calendar calendar) : this()
    {
        Validator.ThrowIfNull(calendar);

        _lower = Arguments.ToEnumerableOf(start, end).Min();
        _upper = Arguments.ToEnumerableOf(start, end).Max();
        _calendar = calendar;

        _calendarId = _calendar switch
        {
            ChineseLunisolarCalendar => 1,
            JapaneseLunisolarCalendar => 2,
            KoreanLunisolarCalendar => 3,
            TaiwanLunisolarCalendar => 4,
            EastAsianLunisolarCalendar => 5,
            GregorianCalendar => 6,
            HebrewCalendar => 7,
            HijriCalendar => 8,
            JapaneseCalendar => 9,
            JulianCalendar => 10,
            KoreanCalendar => 11,
            PersianCalendar => 12,
            TaiwanCalendar => 13,
            ThaiBuddhistCalendar => 14,
            UmAlQuraCalendar => 15,
            _ => (ulong)_calendar.GetType().FullName!.GetHashCode()
        };

        var lower = _lower;
        var upper = _upper;

        var years = GetYears(upper, lower, out var adjustYearsMinusOne);

        var daysPerYearsAverage = CalculateAverageDaysPerYear(lower, upper, years);

        var remainder = CalculateDifference(lower, upper, out var months);
        var days = remainder.Days;

        var averageDaysPerMonth = months == 0 ? DateTime.DaysInMonth(lower.Year, lower.Month) : Convert.ToDouble(days) / Convert.ToDouble(months);

        Years = adjustYearsMinusOne ? --years : years;
        Months = months;
        Days = days;
        Hours = remainder.Hours;
        Minutes = remainder.Minutes;
        Seconds = remainder.Seconds;
        Milliseconds = remainder.Milliseconds;
        Ticks = remainder.Ticks;

        TotalYears = remainder.TotalDays / daysPerYearsAverage;
        TotalMonths = remainder.TotalDays / averageDaysPerMonth;
        TotalDays = remainder.TotalDays;
        TotalHours = remainder.TotalHours;
        TotalMinutes = remainder.TotalMinutes;
        TotalSeconds = remainder.TotalSeconds;
        TotalMilliseconds = remainder.TotalMilliseconds;
    }

    private static int GetYears(DateTime upper, DateTime lower, out bool adjustYearsMinusOne)
    {
        var years = upper.Year - lower.Year;

        adjustYearsMinusOne = lower.AddYears(years) > upper; // always relative to the origin; 29 February would otherwise be lost after the first common year

        return years;
    }

    private double CalculateAverageDaysPerYear(DateTime lower, DateTime upper, int years)
    {
        var daysPerYears = 0;
        var y = lower.Year;
        do
        {
            daysPerYears += _calendar.GetDaysInYear(y);
            y++;
        } while (y < upper.Year);

        return years == 0 ? daysPerYears : Convert.ToDouble(daysPerYears) / Convert.ToDouble(years);
    }

    private TimeSpan CalculateDifference(DateTime lower, DateTime upper, out int months)
    {
        months = 0;
        var calendarDays = 0;
        var current = lower;

        while (current.Year != upper.Year || current.Month != upper.Month)
        {
            var next = lower.AddMonths(months + 1); // always relative to the origin; the day of month would otherwise be lost after a shorter month
            if (next > upper) { break; }
            calendarDays += _calendar.GetDaysInMonth(current.Year, current.Month) - DateTime.DaysInMonth(current.Year, current.Month);
            current = next;
            months++;
        }

        return upper - lower + TimeSpan.FromDays(calendarDays); // a whole month has the length given by the calendar; zero difference for a Gregorian calendar
    }

    /// <summary>
	/// Calculates the number of weeks represented by the current <see cref="DateSpan"/> structure.
	/// </summary>
	/// <value>Calculates the number of weeks represented by the current <see cref="DateSpan"/> structure.</value>
	public int GetWeeks()
    {
        var range = _upper.Subtract(_lower);
        int totalDays;
        if (range.Days <= 7)
        {
            totalDays = _lower.DayOfWeek > _upper.DayOfWeek ? 2 : 1;
        }
        else
        {
            totalDays = range.Days - 7 + (int)_lower.DayOfWeek;
        }
        var weeks = 1 + ((totalDays + 6) / 7);
        return weeks;
    }


    /// <summary>
    /// Returns a hash code for this instance.
    /// </summary>
    /// <returns>
    /// A hash code for this instance, suitable for use in hashing algorithms and data structures like a hash table.
    /// </returns>
    public override int GetHashCode()
    {
        unchecked
        {
            var hash = Hash;
            var prime = Prime;

            hash ^= (ulong)_upper.Ticks;
            hash *= prime;

            hash ^= (ulong)_lower.Ticks;
            hash *= prime;

            hash ^= _calendarId;
            hash *= prime;

            return (int)(hash ^ (hash >> 32));
        }
    }

    /// <summary>
    /// Determines whether the specified <see cref="object"/> is equal to this instance.
    /// </summary>
    /// <param name="obj">The <see cref="object"/> to compare with this instance.</param>
    /// <returns>
    /// 	<c>true</c> if the specified <see cref="object"/> is equal to this instance; otherwise, <c>false</c>.
    /// </returns>
    public override bool Equals(object obj)
    {
        if (obj is not DateSpan span) { return false; }
        return Equals(span);
    }

    /// <summary>
    /// Indicates whether the current object is equal to another object of the same type.
    /// </summary>
    /// <param name="other">An object to compare with this object.</param>
    /// <returns><c>true</c> if the current object is equal to the other parameter; otherwise, <c>false</c>. </returns>
    public bool Equals(DateSpan other)
    {
        if ((_upper != other._upper) || (_calendar?.GetType() != other._calendar?.GetType())) { return false; }
        return (_lower == other._lower);
    }

    /// <summary>
    /// Indicates whether two <see cref="DateSpan"/> instances are equal.
    /// </summary>
    /// <param name="dateSpan1">The first date interval to compare.</param>
    /// <param name="dateSpan2">The second date interval to compare.</param>
    /// <returns><c>true</c> if the values of <paramref name="dateSpan1"/> and <paramref name="dateSpan2"/> are equal; otherwise, false. </returns>
    public static bool operator ==(DateSpan dateSpan1, DateSpan dateSpan2)
    {
        return dateSpan1.Equals(dateSpan2);
    }

    /// <summary>
    /// Indicates whether two <see cref="DateSpan"/> instances are not equal.
    /// </summary>
    /// <param name="dateSpan1">The first date interval to compare.</param>
    /// <param name="dateSpan2">The second date interval to compare.</param>
    /// <returns><c>true</c> if the values of <paramref name="dateSpan1"/> and <paramref name="dateSpan2"/> are not equal; otherwise, false.</returns>
    public static bool operator !=(DateSpan dateSpan1, DateSpan dateSpan2)
    {
        return !dateSpan1.Equals(dateSpan2);
    }

    /// <summary>
    /// Constructs a new <see cref="DateSpan"/> object from a date and time interval specified in a string.
    /// </summary>
    /// <param name="start">A string that specifies the starting date and time value for the <see cref="DateSpan"/> interval.</param>
    /// <returns>A <see cref="DateSpan"/> that corresponds to <paramref name="start"/> and <see cref="DateTime.Today"/> for the last part of the interval.</returns>
    public static DateSpan Parse(string start)
    {
        return Parse(start, DateTime.Today.ToString("s", CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Constructs a new <see cref="DateSpan"/> object from a date and time interval specified in a string.
    /// </summary>
    /// <param name="start">A string that specifies the starting date and time value for the <see cref="DateSpan"/> interval.</param>
    /// <param name="end">A string that specifies the ending date and time value for the <see cref="DateSpan"/> interval.</param>
    /// <returns>A <see cref="DateSpan"/> that corresponds to <paramref name="start"/> and <paramref name="end"/> of the interval.</returns>
    public static DateSpan Parse(string start, string end)
    {
        return Parse(start, end, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Constructs a new <see cref="DateSpan"/> object from a date and time interval specified in a string.
    /// </summary>
    /// <param name="start">A string that specifies the starting date and time value for the <see cref="DateSpan"/> interval.</param>
    /// <param name="end">A string that specifies the ending date and time value for the <see cref="DateSpan"/> interval.</param>
    /// <param name="culture">A <see cref="CultureInfo"/> to resolve a <see cref="Calendar"/> object from.</param>
    /// <returns>A <see cref="DateSpan"/> that corresponds to <paramref name="start"/> and <paramref name="end"/> of the interval.</returns>
    public static DateSpan Parse(string start, string end, CultureInfo culture)
    {
        return new DateSpan(DateTime.Parse(start, culture), DateTime.Parse(end, culture), culture.Calendar);
    }

    /// <summary>
    /// Converts the value of the current <see cref="DateSpan"/> object to its equivalent string representation.
    /// </summary>
    /// <returns>
    /// The <see cref="string"/> representation of the current <see cref="DateSpan"/> value.
    /// </returns>
    /// <remarks>The returned string has the following format: y*:MM:dd:hh:mm:ss.f*, where y* is the actual calculated years and f* is the actual calculated milliseconds.</remarks>
    public override string ToString()
    {
        return string.Format(CultureInfo.InvariantCulture, "{0}:{1:D2}:{2:D2}:{3:D2}:{4:D2}:{5:D2}.{6}", Years, Months, Days, Hours, Minutes, Seconds, Milliseconds);
    }

    /// <summary>
    /// Gets the number of days represented by the current <see cref="DateSpan"/> structure.
    /// </summary>
    /// <value>The number of days represented by the current <see cref="DateSpan"/> structure.</value>
    public int Days { get; }

    /// <summary>
    /// Gets the total number of days represented by the current <see cref="DateSpan"/> structure.
    /// </summary>
    /// <value>The total number of days represented by the current <see cref="DateSpan"/> structure.</value>
    public double TotalDays { get; }

    /// <summary>
    /// Gets the number of hours represented by the current <see cref="DateSpan"/> structure.
    /// </summary>
    /// <value>The number of hours represented by the current <see cref="DateSpan"/> structure.</value>
    public int Hours { get; }

    /// <summary>
    /// Gets the total number of hours represented by the current <see cref="DateSpan"/> structure.
    /// </summary>
    /// <value>The total number of hours represented by the current <see cref="DateSpan"/> structure.</value>
    public double TotalHours { get; }

    /// <summary>
    /// Gets the number of milliseconds represented by the current <see cref="DateSpan"/> structure.
    /// </summary>
    /// <value>The number of milliseconds represented by the current <see cref="DateSpan"/> structure.</value>
    public int Milliseconds { get; }

    /// <summary>
    /// Gets the total number of milliseconds represented by the current <see cref="DateSpan"/> structure.
    /// </summary>
    /// <value>The total number of milliseconds represented by the current <see cref="DateSpan"/> structure.</value>
    public double TotalMilliseconds { get; }

    /// <summary>
    /// Gets the number of minutes represented by the current <see cref="DateSpan"/> structure.
    /// </summary>
    /// <value>The number of minutes represented by the current <see cref="DateSpan"/> structure.</value>
    public int Minutes { get; }

    /// <summary>
    /// Gets the total number of minutes represented by the current <see cref="DateSpan"/> structure.
    /// </summary>
    /// <value>The total number of minutes represented by the current <see cref="DateSpan"/> structure.</value>
    public double TotalMinutes { get; }

    /// <summary>
    /// Gets the number of months represented by the current <see cref="DateSpan"/> structure.
    /// </summary>
    /// <value>The number of months represented by the current <see cref="DateSpan"/> structure.</value>
    public int Months { get; }

    /// <summary>
    /// Gets the total number of months represented by the current <see cref="DateSpan"/> structure.
    /// </summary>
    /// <value>The total number of months represented by the current <see cref="DateSpan"/> structure.</value>
    /// <remarks>
    /// This is <see cref="TotalDays"/> divided by the average number of days per month, where the average is that of the range itself: <see cref="Days"/> divided by <see cref="Months"/>. Hence the days that follow the last whole month do not count towards a fraction; both 1 January to 1 February and 1 January to 20 February give 1.
    /// When the range is shorter than a month, the number of days in the first month is used; 1 February to 15 February of a year that is not a leap year gives 0.5.
    /// </remarks>
    public double TotalMonths { get; }

    /// <summary>
    /// Gets the number of seconds represented by the current <see cref="DateSpan"/> structure.
    /// </summary>
    /// <value>The number of seconds represented by the current <see cref="DateSpan"/> structure.</value>
    public int Seconds { get; }

    /// <summary>
    /// Gets the total number of seconds represented by the current <see cref="DateSpan"/> structure.
    /// </summary>
    /// <value>The total number of seconds represented by the current <see cref="DateSpan"/> structure.</value>
    public double TotalSeconds { get; }

    /// <summary>
    /// Gets the number of ticks represented by the current <see cref="DateSpan"/> structure.
    /// </summary>
    /// <value>The number of ticks represented by the current <see cref="DateSpan"/> structure.</value>
    public long Ticks { get; }

    /// <summary>
    /// Gets the number of years represented by the current <see cref="DateSpan"/> structure.
    /// </summary>
    /// <value>The number of years represented by the current <see cref="DateSpan"/> structure.</value>
    public int Years { get; }

    /// <summary>
    /// Gets the total number of years represented by the current <see cref="DateSpan"/> structure.
    /// </summary>
    /// <value>The total number of years represented by the current <see cref="DateSpan"/> structure.</value>
    public double TotalYears { get; }
}
