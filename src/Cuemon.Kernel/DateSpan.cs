using System;
using System.Globalization;

namespace Cuemon;
/// <summary>
/// Represents a <see cref="DateTime"/> interval between two <see cref="DateTime"/> values.
/// </summary>
/// <remarks>
/// <see cref="Years"/>, <see cref="Months"/> and <see cref="Days"/> are cumulative; each is the entire interval expressed in completed units, not what remains after the larger units. 1 January 2020 to 16 July 2021 is 1 year, 18 months and 562 days.
/// <see cref="TotalYears"/>, <see cref="TotalMonths"/> and <see cref="TotalDays"/> are the same intervals including the fraction of the unit that is not yet completed.
/// Years and months belong to the given <see cref="Calendar"/>; they are completed on the anniversaries that <see cref="Calendar.AddYears"/> and <see cref="Calendar.AddMonths"/> give for the earliest of the two dates. Hence a leap month counts as a month, and a year can have 12 or 13 months.
/// For <see cref="JulianCalendar"/>, an anniversary on 29 February is also recognized in years such as 1900, where the calendar itself gives 28 February before .NET 12.
/// Days and smaller units are the time elapsed between the two dates and do not depend on the calendar.
/// </remarks>
public readonly struct DateSpan : IEquatable<DateSpan>
{
    private readonly DateTime _lower;
    private readonly DateTime _upper;
    private readonly Calendar _calendar;
    private readonly ulong _calendarId;
    private const ulong Hash = 14695981039346656037;
    private const ulong Prime = 1099511628211;
    private const long LongestUnit = 2 * 366 * TimeSpan.TicksPerDay; // longer than any month or year; twice a year leaves room for the calendars of others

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
    /// <exception cref="ArgumentNullException">
    /// <paramref name="calendar"/> cannot be null.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="start"/> or <paramref name="end"/> is outside the range of dates supported by <paramref name="calendar"/>, or is at the start of that range and cannot be converted by <paramref name="calendar"/>.
    /// </exception>
    /// <remarks>
    /// An exception that <paramref name="calendar"/> throws from <see cref="Calendar.AddYears"/> or <see cref="Calendar.AddMonths"/> is passed on, unless it reports that the anniversary is later than the calendar supports.
    /// </remarks>
    public DateSpan(DateTime start, DateTime end, Calendar calendar) : this()
    {
        Validator.ThrowIfNull(calendar);
        ThrowIfNotSupported(calendar, start, nameof(start));
        ThrowIfNotSupported(calendar, end, nameof(end));

        _lower = start <= end ? start : end;
        _upper = start <= end ? end : start;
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

        Years = CalculateDifference(CalendarUnit.Year, out var totalYears);
        Months = CalculateDifference(CalendarUnit.Month, out var totalMonths);
        TotalYears = totalYears;
        TotalMonths = totalMonths;

        var elapsed = _upper - _lower;

        Days = elapsed.Days;
        Hours = elapsed.Hours;
        Minutes = elapsed.Minutes;
        Seconds = elapsed.Seconds;
        Milliseconds = elapsed.Milliseconds;
        Ticks = elapsed.Ticks;

        TotalDays = elapsed.TotalDays;
        TotalHours = elapsed.TotalHours;
        TotalMinutes = elapsed.TotalMinutes;
        TotalSeconds = elapsed.TotalSeconds;
        TotalMilliseconds = elapsed.TotalMilliseconds;
    }

    private enum CalendarUnit
    {
        Month,
        Year
    }

    private static void ThrowIfNotSupported(Calendar calendar, DateTime value, string paramName)
    {
        if (value < calendar.MinSupportedDateTime || value > calendar.MaxSupportedDateTime)
        {
            throw new ArgumentOutOfRangeException(paramName, value, FormattableString.Invariant($"The date must be from {calendar.MinSupportedDateTime:s} to {calendar.MaxSupportedDateTime:s} to be supported by {calendar.GetType().Name}."));
        }

        if ((value - calendar.MinSupportedDateTime).Ticks > LongestUnit) { return; }

        try
        {
            calendar.AddMonths(value, 0); // HijriCalendar does not move its first supported date along with a negative HijriAdjustment, and can then not convert the first one or two dates
        }
        catch (ArgumentOutOfRangeException)
        {
            throw new ArgumentOutOfRangeException(paramName, value, FormattableString.Invariant($"The date cannot be converted by {calendar.GetType().Name}, although it is not before {calendar.MinSupportedDateTime:s}, the first date that the calendar claims to support."));
        }
    }

    private static bool HasGregorianRules(Calendar calendar) // these differ in the numbering of years only; a derived calendar can have rules of its own
    {
        var type = calendar.GetType();
        return type == typeof(GregorianCalendar) ||
               type == typeof(JapaneseCalendar) ||
               type == typeof(KoreanCalendar) ||
               type == typeof(TaiwanCalendar) ||
               type == typeof(ThaiBuddhistCalendar);
    }

    private int CalculateDifference(CalendarUnit unit, out double total) // the length of a unit varies and the numbering of years can restart with an era; only the anniversaries themselves tell how many units are completed
    {
        var completed = 0;
        var previous = _lower;
        var notCompleted = int.MaxValue;
        DateTime? next = null;
        var candidate = GetFirstCandidate(unit);

        while (notCompleted - completed > 1)
        {
            var isSupported = TryGetAnniversary(unit, candidate, out var anniversary);
            if (isSupported && anniversary <= _upper)
            {
                completed = candidate;
                previous = anniversary;
            }
            else
            {
                notCompleted = candidate;
                next = isSupported ? anniversary : null;
            }

            var estimate = isSupported
                ? (double)(_upper - _lower).Ticks * candidate / Math.Max(1, (anniversary - _lower).Ticks) // by the average length so far; the next candidate is then almost always off by one at most
                : completed + (notCompleted - completed) / 2;
            candidate = (int)Math.Max(completed + 1, Math.Min(notCompleted - 1, estimate));
        }

        var length = next.HasValue ? (next.Value - previous).Ticks : GetUnsupportedLength(unit, completed, previous);
        total = completed + (double)(_upper - previous).Ticks / length;
        return completed;
    }

    private int GetFirstCandidate(CalendarUnit unit)
    {
        if (!HasGregorianRules(_calendar)) { return 1; }
        var years = _upper.Year - _lower.Year;
        return Math.Max(1, unit == CalendarUnit.Year ? years : years * 12 + _upper.Month - _lower.Month); // at most one too many
    }

    private DateTime GetAnniversary(CalendarUnit unit, int count) // always relative to the earliest date; the day of month would otherwise be lost after a shorter month
    {
        if (HasGregorianRules(_calendar)) { return unit == CalendarUnit.Year ? _lower.AddYears(count) : _lower.AddMonths(count); }

        var subMillisecond = _lower.Ticks % TimeSpan.TicksPerMillisecond; // EastAsianLunisolarCalendar leaves these out of the result
        var origin = _lower.AddTicks(-subMillisecond);
        var anniversary = unit == CalendarUnit.Year ? _calendar.AddYears(origin, count) : _calendar.AddMonths(origin, count);
        return AdjustJulianAnniversary(_calendar, origin, anniversary).AddTicks(subMillisecond);
    }

    // JulianCalendar.AddMonths, which AddYears uses, applies the leap years of the Gregorian calendar before .NET 12. It then ends February on the 28th in Julian leap years such as 1900.
    // A later day of the month has its anniversary on the 29th; a runtime with the correction already returns that day. See https://github.com/dotnet/runtime/pull/138360.
    private static DateTime AdjustJulianAnniversary(Calendar calendar, DateTime origin, DateTime anniversary)
    {
        var isCutShort = calendar.GetType() == typeof(JulianCalendar) &&
                         calendar.GetMonth(anniversary) == 2 &&
                         calendar.GetDayOfMonth(anniversary) == 28 &&
                         calendar.GetDayOfMonth(origin) >= 29 &&
                         calendar.IsLeapYear(calendar.GetYear(anniversary));
        return isCutShort ? anniversary.AddDays(1) : anniversary;
    }

    private bool TryGetAnniversary(CalendarUnit unit, int count, out DateTime anniversary)
    {
        anniversary = default;
        if (HasGregorianRules(_calendar) && _lower.Year * 12 + _lower.Month + (unit == CalendarUnit.Year ? count * 12 : count) > DateTime.MaxValue.Year * 12 + DateTime.MaxValue.Month) { return false; }

        try
        {
            anniversary = GetAnniversary(unit, count);
            return !IsCutOff(anniversary);
        }
        catch (ArgumentException e) when (e is ArgumentOutOfRangeException || e.GetType() == typeof(ArgumentException)) // how calendars report a date they do not support, yet also how they can report something else; see GetUnsupportedLength
        {
            return false;
        }
    }

    private bool IsCutOff(DateTime anniversary) // DateTime ends within a month of PersianCalendar, which then moves a later day of that month to the last date instead of rejecting it
    {
        return _calendar.GetType() == typeof(PersianCalendar) && anniversary.Date == DateTime.MaxValue.Date && _calendar.GetDayOfMonth(anniversary) != _calendar.GetDayOfMonth(_lower);
    }

    private long GetUnsupportedLength(CalendarUnit unit, int completed, DateTime previous) // of the unit that ends later than the calendar supports
    {
        var cycle = GetCycle(unit);
        if (cycle > 0) { return (GetAnniversary(unit, completed + 1 - cycle) - GetAnniversary(unit, completed - cycle)).Ticks; } // the same unit one cycle earlier has the same length

        var remaining = (_calendar.MaxSupportedDateTime - previous).Ticks + 1;
        if (remaining > LongestUnit) { return (GetAnniversary(unit, completed + 1) - previous).Ticks; } // the calendar supports that date, so it failed for another reason; asking again passes its exception on

        var canStartEarlier = (previous - _calendar.MinSupportedDateTime).Ticks > LongestUnit || TryGetAnniversary(unit, completed - 1, out _);
        return canStartEarlier ? Math.Max(remaining, (previous - GetAnniversary(unit, completed - 1)).Ticks) : remaining; // the length is unknown; that of the previous unit is used, yet never so little that the next unit could be completed
    }

    private int GetCycle(CalendarUnit unit) // the number of units after which the lengths of months and years repeat; zero when they do not or when it is not known
    {
        var years = 0;
        if (HasGregorianRules(_calendar)) { years = 400; }
        else if (_calendar.GetType() == typeof(JulianCalendar)) { years = 4; }
        else if (_calendar.GetType() == typeof(HijriCalendar)) { years = 30; }
        return unit == CalendarUnit.Year ? years : years * 12; // these calendars have 12 months in every year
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
    /// <remarks>
    /// Two intervals are equal when they have the same dates, the same type of <see cref="Calendar"/> and the same <see cref="Years"/>, <see cref="Months"/>, <see cref="TotalYears"/> and <see cref="TotalMonths"/>. Calendars of the same type can be configured differently, such as by <see cref="HijriCalendar.HijriAdjustment"/>, and then give different results for the same dates.
    /// The results are those of the time of construction; a later change of the calendar has no effect.
    /// </remarks>
    public bool Equals(DateSpan other)
    {
        if ((_upper != other._upper) || (_calendar?.GetType() != other._calendar?.GetType())) { return false; }
        if (_lower != other._lower) { return false; }
        return Years == other.Years &&
               Months == other.Months &&
               BitConverter.DoubleToInt64Bits(TotalYears) == BitConverter.DoubleToInt64Bits(other.TotalYears) &&
               BitConverter.DoubleToInt64Bits(TotalMonths) == BitConverter.DoubleToInt64Bits(other.TotalMonths);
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
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="start"/> or <paramref name="end"/> is outside the range of dates supported by the calendar of <paramref name="culture"/>.
    /// </exception>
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
    /// Gets the cumulative number of completed days represented by the current <see cref="DateSpan"/> structure.
    /// </summary>
    /// <value>The cumulative number of completed days represented by the current <see cref="DateSpan"/> structure.</value>
    /// <remarks>
    /// The days are those of the entire interval, not the days that remain after <see cref="Months"/>.
    /// </remarks>
    public int Days { get; }

    /// <summary>
    /// Gets the cumulative number of days represented by the current <see cref="DateSpan"/> structure, including fractional days.
    /// </summary>
    /// <value>The cumulative number of days represented by the current <see cref="DateSpan"/> structure, including fractional days.</value>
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
    /// Gets the cumulative number of completed months represented by the current <see cref="DateSpan"/> structure.
    /// </summary>
    /// <value>The cumulative number of completed months represented by the current <see cref="DateSpan"/> structure.</value>
    /// <remarks>
    /// The months are those of the entire interval, not the months that remain after <see cref="Years"/>.
    /// A month is completed on the anniversary given by <see cref="Calendar.AddMonths"/>; when a month has no such day, its last day applies. Leap months are included.
    /// </remarks>
    public int Months { get; }

    /// <summary>
    /// Gets the cumulative number of months represented by the current <see cref="DateSpan"/> structure, including fractional months.
    /// </summary>
    /// <value>The cumulative number of months represented by the current <see cref="DateSpan"/> structure, including fractional months.</value>
    /// <remarks>
    /// This is <see cref="Months"/> plus the time elapsed since the previous monthly anniversary divided by the time between the previous and the next monthly anniversary. 1 January to 15 February 2021 gives 1.5, because 14 of the 28 days between 1 February and 1 March have elapsed.
    /// When the next anniversary is later than the calendar supports, the length of the current month is taken from an earlier month if the rules of the calendar are known to repeat, which is exact. Otherwise the fraction is an estimate: the length is that of the previous month or the remainder of the supported range, whichever is longer, or only that remainder when the calendar does not support an earlier anniversary either.
    /// For the calendars of .NET the estimate differs from the actual fraction by less than a tenth of a month. When only the remainder is known, the fraction can be too high by almost a whole month. It never reaches the next whole number because of the estimate.
    /// The result is rounded to the nearest <see cref="double"/>; less than a millisecond before an anniversary it can therefore equal the next whole number. Use <see cref="Months"/> for the number of completed months.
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
    /// Gets the cumulative number of completed years represented by the current <see cref="DateSpan"/> structure.
    /// </summary>
    /// <value>The cumulative number of completed years represented by the current <see cref="DateSpan"/> structure.</value>
    /// <remarks>
    /// A year is completed on the anniversary given by <see cref="Calendar.AddYears"/>. Calendars with leap months keep the number of the month, not its name; a year from month 7 is completed in month 7 of the next year.
    /// </remarks>
    public int Years { get; }

    /// <summary>
    /// Gets the cumulative number of years represented by the current <see cref="DateSpan"/> structure, including fractional years.
    /// </summary>
    /// <value>The cumulative number of years represented by the current <see cref="DateSpan"/> structure, including fractional years.</value>
    /// <remarks>
    /// This is <see cref="Years"/> plus the time elapsed since the previous yearly anniversary divided by the time between the previous and the next yearly anniversary. 1 January 2020 to 16 July 2021 gives 1 + 196 / 365.
    /// When the next anniversary is later than the calendar supports, the length of the current year is taken from an earlier year if the rules of the calendar are known to repeat, which is exact. Otherwise the fraction is an estimate: the length is that of the previous year or the remainder of the supported range, whichever is longer, or only that remainder when the calendar does not support an earlier anniversary either.
    /// For the calendars of .NET the estimate differs from the actual fraction by less than a tenth of a year. When only the remainder is known, the fraction can be too high by almost a whole year. It never reaches the next whole number because of the estimate.
    /// The result is rounded to the nearest <see cref="double"/>; less than a millisecond before an anniversary it can therefore equal the next whole number. Use <see cref="Years"/> for the number of completed years.
    /// </remarks>
    public double TotalYears { get; }
}
