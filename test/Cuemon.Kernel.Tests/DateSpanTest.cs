using Codebelt.Extensions.Xunit;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using Xunit;

namespace Cuemon;
public class DateSpanTest : Test
{
    public DateSpanTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void GetHashCode_IsStableForSameInstance()
    {
        var span = new DateSpan();

        var h1 = span.GetHashCode();
        var h2 = span.GetHashCode();
        var h3 = span.GetHashCode();

        Assert.Equal(h1, h2);
        Assert.Equal(h1, h3);
    }

    [Fact]
    public void GetHashCode_EqualInstances_HaveSameHashCode()
    {
        var a = new DateSpan();
        var b = new DateSpan();

        Assert.True(a.Equals(b));
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void GetHashCode_ChangingUpperBoundary_UsuallyChangesHashCode()
    {
        var a = new DateSpan();
        var b = new DateSpan(DateTime.UtcNow, DateTime.UtcNow.Add(TimeSpan.FromDays(1)), new ChineseLunisolarCalendar());

        Assert.NotEqual(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void GetHashCode_TwoSameTypeCalendars_MustBeEqual()
    {
        var utcNow = DateTime.UtcNow;

        var a = new DateSpan(utcNow, utcNow.Add(TimeSpan.FromDays(1)), new GregorianCalendar());
        var b = new DateSpan(utcNow, utcNow.Add(TimeSpan.FromDays(1)), new GregorianCalendar());

        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void GetHashCode_TwoDifferentTypeCalendars_MustBeNotEqual()
    {
        var utcNow = DateTime.UtcNow;

        var a = new DateSpan(utcNow, utcNow.Add(TimeSpan.FromDays(1)), new JulianCalendar());
        var b = new DateSpan(utcNow, utcNow.Add(TimeSpan.FromDays(1)), new GregorianCalendar());

        Assert.NotEqual(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void Parse_ShouldGetPastDecadeDifference_UsingIso8601String()
    {
        var start = new DateTime(2010, 1, 15, 22, 10, 28, 256).ToString("O");
        var end = new DateTime(2020, 3, 15, 17, 17, 17, 512).ToString("O");

        var span = DateSpan.Parse(start, end);

        Assert.Equal("10:121:3711:19:06:49.256", span.ToString());
        Assert.Equal(10, span.Years);
        Assert.Equal(121, span.Months);
        Assert.Equal(3711, span.Days);
        Assert.Equal(19, span.Hours);
        Assert.Equal(6, span.Minutes);
        Assert.Equal(49, span.Seconds);
        Assert.Equal(256, span.Milliseconds);

        Assert.Equal(10.163378151436955, span.TotalYears); // 10 years + 59.19:06:49.256 of the 366 days from 15 January 2020 to 15 January 2021
        Assert.Equal(121.99297942848021, span.TotalMonths); // 121 months + 28.19:06:49.256 of the 29 days from 15 February to 15 March 2020
        Assert.Equal(3711.7964034259257, span.TotalDays);
        Assert.Equal(89083.11368222222, span.TotalHours);
        Assert.Equal(5344986.820933334, span.TotalMinutes);
        Assert.Equal(320699209.256, span.TotalSeconds);
        Assert.Equal(320699209256, span.TotalMilliseconds);

        Assert.Equal(531, span.GetWeeks());

        TestOutput.WriteLine(span.ToString());
    }

    [Fact]
    public void Parse_ShouldGetOneMonthOfDifference_UsingIso8601String()
    {
        var start = new DateTime(2021, 3, 5).ToString("O");
        var end = new DateTime(2021, 4, 5).ToString("O");

        var span = DateSpan.Parse(start, end);

        Assert.Equal("0:01:31:00:00:00.0", span.ToString());
        Assert.Equal(0, span.Years);
        Assert.Equal(1, span.Months);
        Assert.Equal(31, span.Days);
        Assert.Equal(0, span.Hours);
        Assert.Equal(0, span.Minutes);
        Assert.Equal(0, span.Seconds);
        Assert.Equal(0, span.Milliseconds);

        Assert.Equal(0.08493150684931507, span.TotalYears);
        Assert.Equal(1, span.TotalMonths);
        Assert.Equal(31, span.TotalDays);
        Assert.Equal(744, span.TotalHours);
        Assert.Equal(44640, span.TotalMinutes);
        Assert.Equal(2678400, span.TotalSeconds);
        Assert.Equal(2678400000, span.TotalMilliseconds);

        Assert.Equal(6, span.GetWeeks());

        TestOutput.WriteLine(span.ToString());
    }

    [Fact]
    public void Parse_ShouldGetThreeMonthOfDifference_UsingIso8601String()
    {
        var start = new DateTime(2021, 3, 5).ToString("O");
        var end = new DateTime(2021, 6, 5).ToString("O");

        var span = DateSpan.Parse(start, end);

        Assert.Equal("0:03:92:00:00:00.0", span.ToString());
        Assert.Equal(0, span.Years);
        Assert.Equal(3, span.Months);
        Assert.Equal(92, span.Days);
        Assert.Equal(0, span.Hours);
        Assert.Equal(0, span.Minutes);
        Assert.Equal(0, span.Seconds);
        Assert.Equal(0, span.Milliseconds);

        Assert.Equal(0.25205479452054796, span.TotalYears);
        Assert.Equal(3, span.TotalMonths);
        Assert.Equal(92, span.TotalDays);
        Assert.Equal(2208, span.TotalHours);
        Assert.Equal(132480, span.TotalMinutes);
        Assert.Equal(7948800, span.TotalSeconds);
        Assert.Equal(7948800000, span.TotalMilliseconds);

        Assert.Equal(14, span.GetWeeks());

        TestOutput.WriteLine(span.ToString());
    }

    [Fact]
    public void Parse_ShouldGetSixMonthOfDifference_UsingIso8601String()
    {
        var start = new DateTime(2021, 3, 5).ToString("O");
        var end = new DateTime(2021, 9, 5).ToString("O");

        var span = DateSpan.Parse(start, end);

        Assert.Equal("0:06:184:00:00:00.0", span.ToString());
        Assert.Equal(0, span.Years);
        Assert.Equal(6, span.Months);
        Assert.Equal(184, span.Days);
        Assert.Equal(0, span.Hours);
        Assert.Equal(0, span.Minutes);
        Assert.Equal(0, span.Seconds);
        Assert.Equal(0, span.Milliseconds);

        Assert.Equal(0.5041095890410959, span.TotalYears);
        Assert.Equal(6, span.TotalMonths);
        Assert.Equal(184, span.TotalDays);
        Assert.Equal(4416, span.TotalHours);
        Assert.Equal(264960, span.TotalMinutes);
        Assert.Equal(15897600, span.TotalSeconds);
        Assert.Equal(15897600000, span.TotalMilliseconds);

        Assert.Equal(27, span.GetWeeks());

        TestOutput.WriteLine(span.ToString());
    }

    [Fact]
    public void Parse_ShouldGetNineMonthOfDifference_UsingIso8601String()
    {
        var start = new DateTime(2021, 3, 5).ToString("O");
        var end = new DateTime(2021, 12, 5).ToString("O");

        var span = DateSpan.Parse(start, end);

        Assert.Equal("0:09:275:00:00:00.0", span.ToString());
        Assert.Equal(0, span.Years);
        Assert.Equal(9, span.Months);
        Assert.Equal(275, span.Days);
        Assert.Equal(0, span.Hours);
        Assert.Equal(0, span.Minutes);
        Assert.Equal(0, span.Seconds);
        Assert.Equal(0, span.Milliseconds);

        Assert.Equal(0.7534246575342466, span.TotalYears);
        Assert.Equal(9, span.TotalMonths);
        Assert.Equal(275, span.TotalDays);
        Assert.Equal(6600, span.TotalHours);
        Assert.Equal(396000, span.TotalMinutes);
        Assert.Equal(23760000, span.TotalSeconds);
        Assert.Equal(23760000000, span.TotalMilliseconds);

        Assert.Equal(40, span.GetWeeks());

        TestOutput.WriteLine(span.ToString());
    }

    [Fact]
    public void DateSpan_ShouldHandleOverlapInMonthAndDays()
    {
        var sut0 = new DateTime(2020, 5, 12);
        var sut1 = new[]
        {
            new DateTime(2021, 5, 10),
            new DateTime(2021, 5, 11),
            new DateTime(2021, 5, 12),
            new DateTime(2021, 5, 13),
            new DateTime(2021, 5, 14)
        };

        Assert.Collection(sut1,
            dt => Assert.Equal("0:11:363:00:00:00.0", new DateSpan(sut0, dt).ToString()),
            dt => Assert.Equal("0:11:364:00:00:00.0", new DateSpan(sut0, dt).ToString()),
            dt => Assert.Equal("1:12:365:00:00:00.0", new DateSpan(sut0, dt).ToString()),
            dt => Assert.Equal("1:12:366:00:00:00.0", new DateSpan(sut0, dt).ToString()),
            dt => Assert.Equal("1:12:367:00:00:00.0", new DateSpan(sut0, dt).ToString()));
    }

    [Fact]
    public void DateSpan_ShouldGetNineMonthOfDifference_UsingChineseLunisolarCalendar()
    {
        var span = new DateSpan(new DateTime(2021, 3, 5), new DateTime(2021, 12, 5), new ChineseLunisolarCalendar());

        Assert.Equal("0:09:275:00:00:00.0", span.ToString());
        Assert.Equal(0, span.Years);
        Assert.Equal(9, span.Months);
        Assert.Equal(275, span.Days); // the time elapsed; the calendar decides what a month is, not how much time has passed
        Assert.Equal(0, span.Hours);
        Assert.Equal(0, span.Minutes);
        Assert.Equal(0, span.Seconds);
        Assert.Equal(0, span.Milliseconds);

        Assert.Equal(275d / 354d, span.TotalYears); // from day 22 of month 1 of 2021 (5 March 2021) to the same day of 2022 (22 February 2022)
        Assert.Equal(9 + 9d / 29d, span.TotalMonths); // from day 22 of month 10 (26 November) to day 22 of month 11 (25 December)
        Assert.Equal(275, span.TotalDays);
        Assert.Equal(6600, span.TotalHours);
        Assert.Equal(396000, span.TotalMinutes);
        Assert.Equal(23760000, span.TotalSeconds);
        Assert.Equal(23760000000, span.TotalMilliseconds);

        Assert.Equal(40, span.GetWeeks());

        TestOutput.WriteLine(span.ToString());
    }

    [Fact]
    public void Parse_ShouldGetTwelveMonthOfDifference_UsingIso8601String()
    {
        var start = new DateTime(2021, 3, 5).ToString("O");
        var end = new DateTime(2022, 3, 5).ToString("O");

        var span = DateSpan.Parse(start, end);

        Assert.Equal("1:12:365:00:00:00.0", span.ToString());
        Assert.Equal(1, span.Years);
        Assert.Equal(12, span.Months);
        Assert.Equal(365, span.Days);
        Assert.Equal(0, span.Hours);
        Assert.Equal(0, span.Minutes);
        Assert.Equal(0, span.Seconds);
        Assert.Equal(0, span.Milliseconds);

        Assert.Equal(1, span.TotalYears);
        Assert.Equal(12, span.TotalMonths);
        Assert.Equal(365, span.TotalDays);
        Assert.Equal(8760, span.TotalHours);
        Assert.Equal(525600, span.TotalMinutes);
        Assert.Equal(31536000, span.TotalSeconds);
        Assert.Equal(31536000000, span.TotalMilliseconds);

        Assert.Equal(53, span.GetWeeks());

        TestOutput.WriteLine(span.ToString());
    }

    [Fact]
    public void Parse_ShouldGetLeapYear_UsingIso8601String()
    {
        var start = new DateTime(2020, 1, 1).ToString("O");
        var end = new DateTime(2020, 12, 31).ToString("O");

        var span = DateSpan.Parse(start, end);

        Assert.Equal("0:11:365:00:00:00.0", span.ToString());
        Assert.Equal(0, span.Years);
        Assert.Equal(11, span.Months);
        Assert.Equal(365, span.Days);
        Assert.Equal(0, span.Hours);
        Assert.Equal(0, span.Minutes);
        Assert.Equal(0, span.Seconds);
        Assert.Equal(0, span.Milliseconds);

        Assert.Equal(0.9972677595628415, span.TotalYears);
        Assert.Equal(11 + 30d / 31d, span.TotalMonths); // 30 of the 31 days from 1 December 2020 to 1 January 2021
        Assert.Equal(365, span.TotalDays);
        Assert.Equal(8760, span.TotalHours);
        Assert.Equal(525600, span.TotalMinutes);
        Assert.Equal(31536000, span.TotalSeconds);
        Assert.Equal(31536000000, span.TotalMilliseconds);

        Assert.Equal(53, span.GetWeeks());

        TestOutput.WriteLine(span.ToString());
    }

    [Fact]
    public void Parse_ShouldGetTwelveMonthOfDifferenceWithinLeapYear_UsingIso8601String()
    {
        var start = new DateTime(2020, 1, 1).ToString("O");
        var end = new DateTime(2021, 1, 1).ToString("O");

        var span = DateSpan.Parse(start, end);

        Assert.Equal("1:12:366:00:00:00.0", span.ToString());
        Assert.Equal(1, span.Years);
        Assert.Equal(12, span.Months);
        Assert.Equal(366, span.Days);
        Assert.Equal(0, span.Hours);
        Assert.Equal(0, span.Minutes);
        Assert.Equal(0, span.Seconds);
        Assert.Equal(0, span.Milliseconds);

        Assert.Equal(1, span.TotalYears);
        Assert.Equal(12, span.TotalMonths);
        Assert.Equal(366, span.TotalDays);
        Assert.Equal(8784, span.TotalHours);
        Assert.Equal(527040, span.TotalMinutes);
        Assert.Equal(31622400, span.TotalSeconds);
        Assert.Equal(31622400000, span.TotalMilliseconds);

        Assert.Equal(53, span.GetWeeks());

        TestOutput.WriteLine(span.ToString());
    }

    [Fact]
    public void Constructor_ShouldThrowArgumentNullExceptionWhenCalendarIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => new DateSpan(DateTime.UtcNow, DateTime.UtcNow, null));
    }

    [Fact]
    public void Constructor_WithSingleDate_ShouldUseTodayAsUpperBoundary()
    {
        var today = DateTime.Today;
        var sut = new DateSpan(today);
        var expected = new DateSpan(today, today);

        Assert.Equal(expected, sut);
        Assert.Equal(0, sut.Years);
        Assert.Equal(0, sut.Months);
        Assert.Equal(0, sut.Days);
    }

    [Fact]
    public void Constructor_ShouldNormalizeReversedRange()
    {
        var earlier = new DateTime(2021, 3, 5);
        var later = new DateTime(2021, 4, 5);

        var sut = new DateSpan(later, earlier);
        var expected = new DateSpan(earlier, later);

        Assert.Equal(expected, sut);
        Assert.True(sut == expected);
        Assert.False(sut != expected);
    }

    [Fact]
    public void Constructor_ShouldAdjustYearWhenFullYearHasNotElapsed()
    {
        var sut = new DateSpan(new DateTime(2020, 3, 1), new DateTime(2021, 2, 28));

        Assert.Equal(0, sut.Years);
        Assert.Equal(11, sut.Months);
        Assert.Equal(364, sut.Days);
    }

    [Fact]
    public void Constructor_ShouldCapturePartialMonthTimeDifference()
    {
        var sut = new DateSpan(new DateTime(2021, 1, 31, 23, 0, 0, 0), new DateTime(2021, 2, 1, 22, 0, 0, 500));

        Assert.Equal(0, sut.Years);
        Assert.Equal(0, sut.Months);
        Assert.Equal(0, sut.Days);
        Assert.Equal(23, sut.Hours);
        Assert.Equal(0, sut.Minutes);
        Assert.Equal(0, sut.Seconds);
        Assert.Equal(500, sut.Milliseconds);
        Assert.Equal(TimeSpan.FromHours(23).Add(TimeSpan.FromMilliseconds(500)).Ticks, sut.Ticks);
    }

    [Fact]
    public void Parse_WithSingleDate_ShouldUseTodayAsUpperBoundary()
    {
        var today = DateTime.Today;
        var sut = DateSpan.Parse(today.ToString("s", CultureInfo.InvariantCulture));
        var expected = new DateSpan(today, today);

        Assert.Equal(expected, sut);
    }

    [Fact]
    public void Parse_WithCulture_ShouldUseProvidedCultureCalendar()
    {
        var culture = CultureInfo.InvariantCulture;
        var start = new DateTime(2021, 3, 5).ToString("s", culture);
        var end = new DateTime(2021, 4, 5).ToString("s", culture);

        var sut = DateSpan.Parse(start, end, culture);
        var expected = new DateSpan(new DateTime(2021, 3, 5), new DateTime(2021, 4, 5), culture.Calendar);

        Assert.Equal(expected, sut);
    }

    [Fact]
    public void Equals_ShouldReturnFalseForNonDateSpanObject()
    {
        Assert.False(new DateSpan().Equals("DateSpan"));
    }

    [Fact]
    public void Equals_ShouldReturnFalseForDifferentCalendarTypes()
    {
        var start = new DateTime(2021, 3, 5);
        var end = new DateTime(2021, 4, 5);
        var left = new DateSpan(start, end, new GregorianCalendar());
        var right = new DateSpan(start, end, new JulianCalendar());

        Assert.False(left.Equals(right));
        Assert.True(left != right);
    }

    [Theory]
    [InlineData(2021, 3, 1, 2021, 3, 3, 2)]
    [InlineData(2021, 3, 5, 2021, 3, 7, 2)]
    public void GetWeeks_ShouldHandleShortRanges(int startYear, int startMonth, int startDay, int endYear, int endMonth, int endDay, int expected)
    {
        var sut = new DateSpan(new DateTime(startYear, startMonth, startDay), new DateTime(endYear, endMonth, endDay));

        Assert.Equal(expected, sut.GetWeeks());
    }

    [Theory]
    [MemberData(nameof(GetSupportedCalendars))]
    public void Constructor_ShouldSupportCalendarImplementations(DateTime start, DateTime end, Func<Calendar> calendarFactory)
    {
        var sut = new DateSpan(start, end, calendarFactory());
        var expected = new DateSpan(start, end, calendarFactory());

        Assert.Equal(expected, sut);
        Assert.Equal(1, sut.Days);
    }

    public static IEnumerable<object[]> GetSupportedCalendars()
    {
        yield return new object[] { new DateTime(2021, 3, 5), new DateTime(2021, 3, 6), (Func<Calendar>)(() => new ChineseLunisolarCalendar()) };
        yield return new object[] { new DateTime(2021, 3, 5), new DateTime(2021, 3, 6), (Func<Calendar>)(() => new JapaneseLunisolarCalendar()) };
        yield return new object[] { new DateTime(2021, 3, 5), new DateTime(2021, 3, 6), (Func<Calendar>)(() => new KoreanLunisolarCalendar()) };
        yield return new object[] { new DateTime(2021, 3, 5), new DateTime(2021, 3, 6), (Func<Calendar>)(() => new TaiwanLunisolarCalendar()) };
        yield return new object[] { new DateTime(2021, 3, 5), new DateTime(2021, 3, 6), (Func<Calendar>)(() => new GregorianCalendar()) };
        yield return new object[] { new DateTime(2021, 3, 5), new DateTime(2021, 3, 6), (Func<Calendar>)(() => new HebrewCalendar()) };
        yield return new object[] { new DateTime(2021, 3, 5), new DateTime(2021, 3, 6), (Func<Calendar>)(() => new HijriCalendar()) };
        yield return new object[] { new DateTime(2021, 3, 5), new DateTime(2021, 3, 6), (Func<Calendar>)(() => new JapaneseCalendar()) };
        yield return new object[] { new DateTime(2021, 3, 5), new DateTime(2021, 3, 6), (Func<Calendar>)(() => new JulianCalendar()) };
        yield return new object[] { new DateTime(2334, 3, 5), new DateTime(2334, 3, 6), (Func<Calendar>)(() => new KoreanCalendar()) };
        yield return new object[] { new DateTime(2021, 3, 5), new DateTime(2021, 3, 6), (Func<Calendar>)(() => new PersianCalendar()) };
        yield return new object[] { new DateTime(2021, 3, 5), new DateTime(2021, 3, 6), (Func<Calendar>)(() => new TaiwanCalendar()) };
        yield return new object[] { new DateTime(2021, 3, 5), new DateTime(2021, 3, 6), (Func<Calendar>)(() => new ThaiBuddhistCalendar()) };
        yield return new object[] { new DateTime(2021, 3, 5), new DateTime(2021, 3, 6), (Func<Calendar>)(() => new UmAlQuraCalendar()) };
        yield return new object[] { new DateTime(2021, 3, 5), new DateTime(2021, 3, 6), (Func<Calendar>)(() => new DelegatingCalendar()) };
    }

    [Fact]
    public void Equals_ShouldReturnFalse_WhenCustomCalendarsOnlyShareFullName()
    {
        var start = new DateTime(2021, 3, 5);
        var end = new DateTime(2021, 4, 5);
        var first = CreateCalendar("Contoso.First");
        var second = CreateCalendar("Contoso.Second");

        Assert.Equal(first.GetType().FullName, second.GetType().FullName);
        Assert.NotEqual(first.GetType(), second.GetType());
        Assert.False(new DateSpan(start, end, first).Equals(new DateSpan(start, end, second)));
    }

    [Fact]
    public void Equals_ShouldReturnFalse_WhenCalendarDerivesFromSupportedCalendar()
    {
        var start = new DateTime(2021, 3, 5);
        var end = new DateTime(2023, 3, 5);
        var gregorian = new DateSpan(start, end, new GregorianCalendar());
        var shortYear = new DateSpan(start, end, new ThirteenMonthCalendar());

        Assert.NotEqual(gregorian.TotalYears, shortYear.TotalYears);
        Assert.False(gregorian.Equals(shortYear));
        Assert.False(shortYear.Equals(gregorian));
    }

    [Fact]
    public void Equals_ShouldReturnTrue_WhenCalendarsAreOfSameCustomType()
    {
        var start = new DateTime(2021, 3, 5);
        var end = new DateTime(2021, 4, 5);
        var left = new DateSpan(start, end, new DelegatingCalendar());
        var right = new DateSpan(start, end, new DelegatingCalendar());

        Assert.True(left.Equals(right));
        Assert.Equal(left.GetHashCode(), right.GetHashCode());
        Assert.True(default(DateSpan).Equals(new DateSpan()));
        Assert.False(default(DateSpan).Equals(left));
    }

    [Theory]
    [InlineData("2021-09-06", "2021-10-05", 0, 0, 0, 1)] // the month ends on 6 October, or a day earlier when adjusted
    [InlineData("2021-08-07", "2022-07-27", 0, 11, 1, 12)]
    [InlineData("2021-08-07", "2021-08-08", 0, 0, 0, 0)] // only TotalYears differs
    [InlineData("2021-01-12", "2021-01-13", 0, 0, 0, 0)] // only TotalMonths differs
    public void Equals_ShouldReturnFalse_WhenCalendarsOfSameTypeGiveDifferentResults(string start, string end, int years, int months, int adjustedYears, int adjustedMonths)
    {
        var sut = new DateSpan(ParseDate(start), ParseDate(end), new HijriCalendar { HijriAdjustment = 0 });
        var same = new DateSpan(ParseDate(end), ParseDate(start), new HijriCalendar { HijriAdjustment = 0 });
        var adjusted = new DateSpan(ParseDate(start), ParseDate(end), new HijriCalendar { HijriAdjustment = 1 });

        Assert.Equal(years, sut.Years);
        Assert.Equal(months, sut.Months);
        Assert.Equal(adjustedYears, adjusted.Years);
        Assert.Equal(adjustedMonths, adjusted.Months);

        Assert.False(sut.Equals(adjusted));
        Assert.False(adjusted.Equals((object)sut));
        Assert.False(sut == adjusted);
        Assert.True(sut != adjusted);

        Assert.True(sut == same);
        Assert.Equal(sut.GetHashCode(), same.GetHashCode());

        Assert.Equal(2, new HashSet<DateSpan> { sut, same, adjusted }.Count);

        var names = new Dictionary<DateSpan, string> { { sut, "sut" }, { adjusted, "adjusted" } };
        Assert.Equal("sut", names[same]);
        Assert.Equal("adjusted", names[adjusted]);
    }

    [Fact]
    public void Equals_ShouldReturnTrue_WhenDifferentConfigurationGivesSameResults()
    {
        var start = new DateTime(2021, 3, 5);
        var end = new DateTime(2022, 4, 6);
        var left = new DateSpan(start, end, new GregorianCalendar(GregorianCalendarTypes.Localized));
        var right = new DateSpan(start, end, new GregorianCalendar(GregorianCalendarTypes.USEnglish) { TwoDigitYearMax = 1999 });

        Assert.True(left == right);
        Assert.Equal(left.GetHashCode(), right.GetHashCode());
        Assert.Single(new HashSet<DateSpan> { left, right });
    }

    [Fact]
    public void Equals_ShouldNotBeAffected_WhenCalendarIsChangedAfterConstruction()
    {
        var start = new DateTime(2021, 9, 6);
        var end = new DateTime(2021, 10, 5);
        var calendar = new HijriCalendar { HijriAdjustment = 0 };
        var sut = new DateSpan(start, end, calendar);
        var expected = new DateSpan(start, end, new HijriCalendar { HijriAdjustment = 0 });
        var hashCode = sut.GetHashCode();
        var spans = new HashSet<DateSpan> { sut };

        calendar.HijriAdjustment = 1;
        var adjusted = new DateSpan(start, end, calendar); // shares the calendar with the first one

        Assert.Equal(hashCode, sut.GetHashCode());
        Assert.True(sut == expected);
        Assert.False(sut == adjusted);
        Assert.Contains(sut, spans);
        Assert.Contains(expected, spans);
        Assert.DoesNotContain(adjusted, spans);
    }

    [Theory]
    [InlineData("2021-03-05T00:00:00", "2021-03-05T00:00:00", 0)]
    [InlineData("2021-03-05T00:00:00", "2021-03-05T05:00:00", 0)] // same day
    [InlineData("2021-03-05T22:00:00", "2021-03-06T01:00:00", 0)] // less than a day across midnight
    [InlineData("2021-03-05T00:00:00", "2021-03-06T05:00:00", 0)]
    [InlineData("2021-03-31T22:00:00", "2021-04-01T01:00:00", 0)] // less than a day across a month
    [InlineData("2021-03-05T00:00:00", "2021-04-05T05:00:00", 1)]
    [InlineData("2021-03-05T10:00:00", "2021-04-05T09:00:00", 0)]
    [InlineData("2021-03-05T00:00:00", "2021-04-14T00:00:00", 1)]
    [InlineData("2021-01-31T00:00:00", "2021-03-31T00:00:00", 2)] // passes a month without a 31st day
    [InlineData("2021-01-31T00:00:00", "2021-03-30T12:30:15", 1)]
    [InlineData("2020-02-29T00:00:00", "2021-02-28T23:59:59", 12)] // the 12th month ends on the last day of February
    [InlineData("9999-10-15T00:00:00", "9999-12-31T23:59:59", 2)]
    public void Constructor_ShouldPreserveElapsedTime_UsingGregorianCalendar(string start, string end, int expectedMonths)
    {
        var lower = DateTime.Parse(start, CultureInfo.InvariantCulture);
        var upper = DateTime.Parse(end, CultureInfo.InvariantCulture);
        var expected = upper - lower;

        foreach (var span in new[] { new DateSpan(lower, upper), new DateSpan(upper, lower) })
        {
            Assert.Equal(expected.Ticks, span.Ticks);
            Assert.Equal(expected.Days, span.Days);
            Assert.Equal(expected.Hours, span.Hours);
            Assert.Equal(expected.Minutes, span.Minutes);
            Assert.Equal(expected.Seconds, span.Seconds);
            Assert.Equal(expected.TotalHours, span.TotalHours);
            Assert.Equal(expectedMonths, span.Months);
        }
    }

    [Fact]
    public void TotalMonths_ShouldBeFractionOfMonth_WhenSpanIsLessThanOneMonth()
    {
        var start = new DateTime(2021, 3, 5);

        Assert.Equal(0, new DateSpan(start, start).TotalMonths);
        Assert.Equal(10d / 31d, new DateSpan(start, start.AddDays(10)).TotalMonths, 10);
        Assert.Equal(0.5d / 31d, new DateSpan(start, start.AddHours(12)).TotalMonths, 10);
    }

    [Theory]
    [InlineData(1, 0.9)] // 27.9 of the 31 days of January; the calendar below claims that every month has 10 days
    [InlineData(2, 1.0)]
    public void TotalMonths_ShouldNotReachOneMonth_BeforeOneMonthHasElapsed(int endMonth, double expected)
    {
        var start = new DateTime(2021, 1, 1);
        var end = endMonth == 1 ? start.AddDays(27.9) : new DateTime(2021, 2, 1);

        var sut = new DateSpan(start, end, new ShortMonthCalendar());

        Assert.Equal(endMonth - 1, sut.Months);
        Assert.Equal(expected, sut.TotalMonths, 10);
    }

    [Fact]
    public void Constructor_ShouldNotRequestMonthFromCalendar_WhenSpanIsWithinOneMonth()
    {
        var start = new DateTime(9666, 12, 1); // HijriCalendar supports year 9666, but only the first months of it
        Assert.Throws<ArgumentOutOfRangeException>(() => new HijriCalendar().GetDaysInMonth(start.Year, start.Month));

        var sut = new DateSpan(start, start.AddDays(2), new HijriCalendar());

        Assert.Equal(2, sut.Days);
    }

    [Theory]
    [InlineData("2020-02-29T00:00:00", "2021-02-27T00:00:00", 0, 11)]
    [InlineData("2020-02-29T00:00:00", "2021-02-28T00:00:00", 1, 12)] // a common year has no 29 February; the last day of the month applies
    [InlineData("2020-02-29T00:00:00", "2024-02-28T00:00:00", 3, 47)]
    [InlineData("2020-02-29T00:00:00", "2024-02-28T23:59:59", 3, 47)]
    [InlineData("2020-02-29T00:00:00", "2024-02-29T00:00:00", 4, 48)]
    [InlineData("2020-02-29T12:00:00", "2024-02-29T11:59:59", 3, 47)]
    [InlineData("1896-02-29T00:00:00", "1904-02-28T00:00:00", 7, 95)] // 1900 is not a leap year
    public void Years_ShouldCountAnniversaries_WhenStartIsLeapDay(string start, string end, int expectedYears, int expectedMonths)
    {
        var sut = new DateSpan(DateTime.Parse(start, CultureInfo.InvariantCulture), DateTime.Parse(end, CultureInfo.InvariantCulture));

        Assert.Equal(expectedYears, sut.Years);
        Assert.Equal(expectedMonths, sut.Months);
    }

    [Fact]
    public void Constructor_ShouldPreserveTicks_WhenDifferenceIsLessThanOneMillisecond()
    {
        var start = new DateTime(2021, 3, 5);

        Assert.Equal(1, new DateSpan(start, start.AddTicks(1)).Ticks);
    }

    [Fact]
    public void Constructor_ShouldSupportTheEntireRangeOfDateTime()
    {
        var sut = new DateSpan(DateTime.MinValue, DateTime.MaxValue);

        Assert.Equal(DateTime.MaxValue.Ticks, sut.Ticks);
        Assert.Equal(9998, sut.Years);
        Assert.Equal(119987, sut.Months);
        Assert.Equal(3652058, sut.Days);
        Assert.Equal(9999, sut.TotalYears, 9); // one tick short of 9999 years
        Assert.Equal(119988, sut.TotalMonths, 9);
    }

    [Theory]
    [InlineData("2021-01-01T00:00:00", "2021-01-01T00:00:00", 0, 0, 0, 0, 0d, 0d)]
    [InlineData("2021-01-01T00:00:00", "2021-02-01T00:00:00", 0, 1, 31, 0, 31d / 365d, 1d)]
    [InlineData("2021-01-01T00:00:00", "2021-02-01T12:00:00", 0, 1, 31, 12, 31.5d / 365d, 1 + 0.5d / 28d)]
    [InlineData("2021-01-01T00:00:00", "2021-02-02T00:00:00", 0, 1, 32, 0, 32d / 365d, 1 + 1d / 28d)]
    [InlineData("2021-01-01T00:00:00", "2021-02-15T00:00:00", 0, 1, 45, 0, 45d / 365d, 1.5d)]
    [InlineData("2021-01-01T00:00:00", "2021-03-01T00:00:00", 0, 2, 59, 0, 59d / 365d, 2d)]
    [InlineData("2021-01-31T00:00:00", "2021-02-28T00:00:00", 0, 1, 28, 0, 28d / 365d, 1d)]
    [InlineData("2021-01-31T00:00:00", "2021-03-30T00:00:00", 0, 1, 58, 0, 58d / 365d, 1 + 30d / 31d)] // from 28 February to 31 March
    [InlineData("2021-01-31T00:00:00", "2021-03-31T00:00:00", 0, 2, 59, 0, 59d / 365d, 2d)]
    [InlineData("2020-02-29T00:00:00", "2021-02-28T00:00:00", 1, 12, 365, 0, 1d, 12d)]
    [InlineData("2020-02-29T00:00:00", "2024-02-28T00:00:00", 3, 47, 1460, 0, 3 + 365d / 366d, 47 + 30d / 31d)]
    [InlineData("2020-02-29T00:00:00", "2024-02-29T00:00:00", 4, 48, 1461, 0, 4d, 48d)]
    [InlineData("2020-01-01T00:00:00", "2021-07-16T12:00:00", 1, 18, 562, 12, 1 + 196.5d / 365d, 18.5d)]
    [InlineData("1900-02-28T00:00:00", "1900-03-01T00:00:00", 0, 0, 1, 0, 1d / 365d, 1d / 28d)] // 1900 is not a leap year
    [InlineData("2000-02-28T00:00:00", "2000-03-01T00:00:00", 0, 0, 2, 0, 2d / 366d, 2d / 29d)]
    [InlineData("9999-02-28T00:00:00", "9999-12-31T00:00:00", 0, 10, 306, 0, 306d / 365d, 10 + 3d / 31d)] // the next anniversary is after DateTime.MaxValue
    [InlineData("9999-03-01T00:00:00", "9999-12-31T00:00:00", 0, 9, 305, 0, 305d / 366d, 9 + 30d / 31d)] // year 10000 would be a leap year
    [InlineData("9996-02-29T00:00:00", "9999-12-31T00:00:00", 3, 46, 1401, 0, 3 + 306d / 366d, 46 + 2d / 31d)]
    public void Constructor_ShouldInterpolateBetweenAnniversaries_UsingGregorianCalendar(string start, string end, int years, int months, int days, int hours, double totalYears, double totalMonths)
    {
        var lower = DateTime.Parse(start, CultureInfo.InvariantCulture);
        var upper = DateTime.Parse(end, CultureInfo.InvariantCulture);

        foreach (var span in new[] { new DateSpan(lower, upper), new DateSpan(upper, lower) })
        {
            Assert.Equal(years, span.Years);
            Assert.Equal(months, span.Months);
            Assert.Equal(days, span.Days);
            Assert.Equal(hours, span.Hours);
            Assert.Equal(totalYears, span.TotalYears, 12);
            Assert.Equal(totalMonths, span.TotalMonths, 12);
            Assert.Equal(days + hours / 24d, span.TotalDays);
            Assert.Equal(days * 24d + hours, span.TotalHours);
        }
    }

    [Theory]
    [InlineData("2019-01-01T00:00:00")]
    [InlineData("2019-01-15T12:00:00")]
    [InlineData("2019-12-28T00:00:00")]
    [InlineData("2019-12-29T18:00:00")]
    [InlineData("2019-12-30T00:00:00")]
    [InlineData("2019-12-31T12:00:00")]
    [InlineData("2020-02-29T12:00:00")]
    public void Totals_ShouldIncreaseAndAgreeWithCompletedUnits_WhenEndAdvances(string start)
    {
        var lower = DateTime.Parse(start, CultureInfo.InvariantCulture);
        var previous = new DateSpan(lower, lower);

        for (var upper = lower.AddHours(6); upper < lower.AddYears(5); upper = upper.AddHours(6))
        {
            var current = new DateSpan(lower, upper);

            if (current.TotalMonths <= previous.TotalMonths || current.TotalYears <= previous.TotalYears || current.TotalDays <= previous.TotalDays)
            {
                Assert.Fail($"{lower:s} to {upper:s}: {current.TotalYears} years, {current.TotalMonths} months and {current.TotalDays} days do not exceed {previous.TotalYears}, {previous.TotalMonths} and {previous.TotalDays}.");
            }

            if (Math.Floor(current.TotalMonths) != current.Months || Math.Floor(current.TotalYears) != current.Years)
            {
                Assert.Fail($"{lower:s} to {upper:s}: {current.TotalYears} years and {current.TotalMonths} months do not agree with {current.Years} and {current.Months}.");
            }

            previous = current;
        }
    }

    [Theory]
    [InlineData("2021-01-28T00:00:00", "2021-02-28T00:00:00", 1)]
    [InlineData("2021-01-29T00:00:00", "2021-02-28T00:00:00", 1)]
    [InlineData("2021-01-30T12:00:00", "2021-02-28T12:00:00", 1)]
    [InlineData("2020-01-31T00:00:00", "2020-02-29T00:00:00", 1)]
    [InlineData("2021-01-31T00:00:00", "2021-04-30T00:00:00", 3)]
    [InlineData("2020-02-29T00:00:00", "2021-02-28T00:00:00", 12)]
    [InlineData("2020-02-29T00:00:00", "2024-02-29T00:00:00", 48)]
    [InlineData("1900-01-01T00:00:00", "2100-01-01T00:00:00", 2400)]
    public void Totals_ShouldBeIntegral_WhenEndIsExactlyOnAnniversary(string start, string end, int months)
    {
        var lower = DateTime.Parse(start, CultureInfo.InvariantCulture);
        var upper = DateTime.Parse(end, CultureInfo.InvariantCulture);

        var before = new DateSpan(lower, upper.AddTicks(-1));
        var sut = new DateSpan(lower, upper);
        var after = new DateSpan(lower, upper.AddTicks(1));

        Assert.Equal(months - 1, before.Months); // a tick before the anniversary can be lost in TotalMonths and TotalYears, but never in Months and Years
        Assert.Equal((months - 1) / 12, before.Years);
        Assert.InRange(before.TotalMonths, months - 1e-9, months);
        Assert.Equal(months, sut.Months);
        Assert.Equal(months / 12, sut.Years);
        Assert.Equal(months, sut.TotalMonths);
        if (months % 12 == 0) { Assert.Equal(months / 12, sut.TotalYears); }
        Assert.Equal(months, after.Months);
        Assert.InRange(after.TotalMonths, months, months + 1e-9);
    }

    [Theory]
    [MemberData(nameof(GetKnownCalendarDates))]
    public void Constructor_ShouldCountByCalendar_UsingKnownDates(string name, Func<Calendar> calendarFactory, DateTime start, DateTime end, int years, int months, double totalYears, double totalMonths)
    {
        foreach (var span in new[] { new DateSpan(start, end, calendarFactory()), new DateSpan(end, start, calendarFactory()) })
        {
            TestOutput.WriteLine($"{name}: {span}");

            Assert.Equal(years, span.Years);
            Assert.Equal(months, span.Months);
            Assert.Equal(totalYears, span.TotalYears, 12);
            Assert.Equal(totalMonths, span.TotalMonths, 12);
            Assert.Equal((end - start).Ticks, span.Ticks);
            Assert.Equal((end - start).Days, span.Days);
            Assert.Equal((end - start).TotalDays, span.TotalDays);
        }
    }

    public static IEnumerable<object[]> GetKnownCalendarDates()
    {
        object[] Create(string name, Func<Calendar> calendarFactory, DateTime start, DateTime end, int years, int months, double totalYears, double totalMonths)
        {
            return new object[] { name, calendarFactory, start, end, years, months, totalYears, totalMonths };
        }

        Calendar Hijri()
        {
            return new HijriCalendar { HijriAdjustment = 0 }; // otherwise a setting of the operating system
        }

        yield return Create("Chinese New Year 2020 to 2021, with a leap month", () => new ChineseLunisolarCalendar(), new DateTime(2020, 1, 25), new DateTime(2021, 2, 12), 1, 13, 1, 13);
        yield return Create("Chinese New Year 2021 to 2022", () => new ChineseLunisolarCalendar(), new DateTime(2021, 2, 12), new DateTime(2022, 2, 1), 1, 12, 1, 12);
        yield return Create("Chinese New Year 2020 to the day before 2021", () => new ChineseLunisolarCalendar(), new DateTime(2020, 1, 25), new DateTime(2021, 2, 11), 0, 12, 383d / 384d, 12 + 29d / 30d);
        yield return Create("Chinese New Year 2020 to 2023, 13 + 12 + 12 months", () => new ChineseLunisolarCalendar(), new DateTime(2020, 1, 25), new DateTime(2023, 1, 22), 3, 37, 3, 37);
        yield return Create("Korean New Year 2020 to 2021", () => new KoreanLunisolarCalendar(), new DateTime(2020, 1, 25), new DateTime(2021, 2, 12), 1, 13, 1, 13);
        yield return Create("Taiwanese New Year 2020 to 2021", () => new TaiwanLunisolarCalendar(), new DateTime(2020, 1, 25), new DateTime(2021, 2, 12), 1, 13, 1, 13);
        yield return Create("Japanese lunisolar New Year 2019 to 2020, where the era changes from Heisei to Reiwa", () => new JapaneseLunisolarCalendar(), new DateTime(2019, 2, 5), new DateTime(2020, 1, 25), 1, 12, 1, 12);
        yield return Create("Rosh Hashanah 5782 to 5783, with a leap month", () => new HebrewCalendar(), new DateTime(2021, 9, 7), new DateTime(2022, 9, 26), 1, 13, 1, 13);
        yield return Create("Rosh Hashanah 5783 to 5784", () => new HebrewCalendar(), new DateTime(2022, 9, 26), new DateTime(2023, 9, 16), 1, 12, 1, 12);
        yield return Create("Hebrew 30 Tishrei to 29 Cheshvan 5782, a month without a 30th day", () => new HebrewCalendar(), new DateTime(2021, 10, 6), new DateTime(2021, 11, 4), 0, 1, 29d / 384d, 1);
        yield return Create("Hebrew 15 Nisan 5781 to 15 Adar II 5782; both are month 7, which HebrewCalendar.AddYears keeps", () => new HebrewCalendar(), new DateTime(2021, 3, 28), new DateTime(2022, 3, 18), 1, 12, 1, 12);
        yield return Create("1 Muharram 1442 to 1443, a leap year", Hijri, new DateTime(2020, 8, 19), new DateTime(2021, 8, 9), 1, 12, 1, 12);
        yield return Create("Hijri, 31 August to 29 September 2021", Hijri, new DateTime(2021, 8, 31), new DateTime(2021, 9, 29), 0, 0, 29d / 354d, 29d / 30d);
        yield return Create("Hijri, 31 August to 30 September 2021", Hijri, new DateTime(2021, 8, 31), new DateTime(2021, 9, 30), 0, 1, 30d / 354d, 1);
        yield return Create("1 Muharram 1442 to 1443, Um Al Qura", () => new UmAlQuraCalendar(), new DateTime(2020, 8, 20), new DateTime(2021, 8, 9), 1, 12, 1, 12);
        yield return Create("Nowruz 1399 to 1400, a leap year", () => new PersianCalendar(), new DateTime(2020, 3, 20), new DateTime(2021, 3, 21), 1, 12, 1, 12);
        yield return Create("Nowruz 1400 to 15 Farvardin", () => new PersianCalendar(), new DateTime(2021, 3, 21), new DateTime(2021, 4, 4), 0, 0, 14d / 365d, 14d / 31d);
        yield return Create("Julian New Year 1900 to 1901; 1900 is a leap year", () => new JulianCalendar(), new DateTime(1900, 1, 13), new DateTime(1901, 1, 14), 1, 12, 1, 12);
        yield return Create("Thai Buddhist, 31 January to 31 March 2021", () => new ThaiBuddhistCalendar(), new DateTime(2021, 1, 31), new DateTime(2021, 3, 31), 0, 2, 59d / 365d, 2);
        yield return Create("Thai Buddhist, a leap year of the Gregorian calendar", () => new ThaiBuddhistCalendar(), new DateTime(2020, 1, 1), new DateTime(2021, 1, 1), 1, 12, 1, 12);
        yield return Create("Korean, from 29 February", () => new KoreanCalendar(), new DateTime(2020, 2, 29), new DateTime(2024, 2, 28), 3, 47, 3 + 365d / 366d, 47 + 30d / 31d);
        yield return Create("Taiwan, from 29 February", () => new TaiwanCalendar(), new DateTime(2020, 2, 29), new DateTime(2024, 2, 29), 4, 48, 4, 48);
        yield return Create("Japanese, Heisei 30 to Reiwa 1", () => new JapaneseCalendar(), new DateTime(2018, 7, 1), new DateTime(2019, 7, 1), 1, 12, 1, 12);
        yield return Create("Japanese, across the change of era", () => new JapaneseCalendar(), new DateTime(2019, 4, 30), new DateTime(2019, 5, 1), 0, 0, 1d / 366d, 1d / 30d);
        yield return Create("13 months of 28 days", () => new ThirteenMonthCalendar(), new DateTime(2021, 1, 1), new DateTime(2022, 1, 1), 1, 13, 1 + 1d / 364d, 13 + 1d / 28d);
    }

    [Theory]
    [MemberData(nameof(GetCalendars))]
    public void Constructor_ShouldAgreeWithDayAndMonthOfCalendar_WhenEndAdvances(Func<Calendar> calendarFactory)
    {
        var calendar = calendarFactory();
        var start = new DateTime(2018, 3, 1, 9, 0, 0);
        while (calendar.GetDayOfMonth(start) != 11) { start = start.AddDays(1); } // a day that every month has

        for (var i = 0; i < 3; i++) // three consecutive months
        {
            var day = calendar.GetDayOfMonth(start);
            var month = calendar.GetMonth(start);
            var months = 0;
            var years = 0;
            var previous = new DateSpan(start, start, calendar);
            var nextStart = start;

            for (var end = start.AddHours(12); end < start.AddYears(5); end = end.AddHours(12)) // does not add months or years by calendar; only reads the day and the month
            {
                var isAnniversary = end.TimeOfDay == start.TimeOfDay && calendar.GetDayOfMonth(end) == day;
                if (isAnniversary)
                {
                    months++;
                    if (months == 1) { nextStart = end; }
                    if (calendar.GetMonth(end) == month) { years++; }
                }

                var sut = new DateSpan(start, end, calendar);

                if (sut.Months != months || sut.Years != years || sut.Ticks != (end - start).Ticks || Math.Floor(sut.TotalMonths) != months || Math.Floor(sut.TotalYears) != years)
                {
                    Assert.Fail($"{start:s} to {end:s}: {sut}, {sut.TotalYears} years and {sut.TotalMonths} months, expected {years} and {months}.");
                }

                if ((isAnniversary && sut.TotalMonths != months) || sut.TotalMonths <= previous.TotalMonths || sut.TotalYears <= previous.TotalYears)
                {
                    Assert.Fail($"{start:s} to {end:s}: {sut.TotalYears} years and {sut.TotalMonths} months, after {previous.TotalYears} and {previous.TotalMonths}.");
                }

                previous = sut;
            }

            start = nextStart;
        }
    }

    [Theory]
    [MemberData(nameof(GetCalendars))]
    public void Constructor_ShouldSupportTheEntireRangeOfCalendar(Func<Calendar> calendarFactory)
    {
        var calendar = calendarFactory();
        var min = calendar.MinSupportedDateTime;
        var max = calendar.MaxSupportedDateTime;

        Assert.Equal((max - min).Ticks, new DateSpan(min, max, calendar).Ticks);

        for (var days = 800; days >= 0; days -= 4) // the next anniversary can be later than the calendar supports
        {
            var start = max.Date.AddDays(-days);
            var atEnd = new DateSpan(start, max, calendar);
            var before = new DateSpan(start, max.AddTicks(-TimeSpan.TicksPerHour), calendar);

            Assert.InRange(atEnd.TotalMonths, atEnd.Months, atEnd.Months + 1);
            Assert.InRange(atEnd.TotalYears, atEnd.Years, atEnd.Years + 1);
            Assert.True(atEnd.TotalMonths > before.TotalMonths);
            Assert.True(atEnd.TotalYears > before.TotalYears);
        }
    }

    [Theory]
    [MemberData(nameof(GetCalendars))]
    public void Constructor_ShouldCompleteMonthExactlyOnTick_UsingAnyCalendar(Func<Calendar> calendarFactory)
    {
        var calendar = calendarFactory();
        var start = new DateTime(2021, 3, 5, 13, 14, 15, 678).AddTicks(1234); // EastAsianLunisolarCalendar leaves out anything below a millisecond
        var end = start.AddDays(1);
        while (calendar.GetDayOfMonth(end) != calendar.GetDayOfMonth(start)) { end = end.AddDays(1); }

        Assert.Equal(0, new DateSpan(start, start, calendar).TotalMonths);
        Assert.Equal(0, new DateSpan(start, start, calendar).TotalYears);
        Assert.Equal(0, new DateSpan(start, end.AddTicks(-1), calendar).Months);
        Assert.Equal(1, new DateSpan(start, end, calendar).Months);
        Assert.Equal(1, new DateSpan(start, end, calendar).TotalMonths);
        Assert.Equal(1, new DateSpan(start, end.AddTicks(1), calendar).Ticks - new DateSpan(start, end, calendar).Ticks);
    }

    [Fact]
    public void TotalYears_ShouldUseLengthOfPreviousYear_WhenNextAnniversaryIsNotSupported()
    {
        var calendar = new HebrewCalendar(); // supports no date after the year 5999, which has 13 months
        var start = calendar.ToDateTime(5999, 1, 1, 0, 0, 0, 0);
        var previousYear = (start - calendar.ToDateTime(5998, 1, 1, 0, 0, 0, 0)).TotalDays;

        Assert.Throws<ArgumentOutOfRangeException>(() => calendar.AddYears(start, 1));
        Assert.Equal(100 / Math.Max(previousYear, (calendar.MaxSupportedDateTime.Date - start).TotalDays + 1), new DateSpan(start, start.AddDays(100), calendar).TotalYears, 12);
    }

    [Theory]
    [InlineData(9378, 8, 15, 0, 1)]
    [InlineData(9377, 10, 15, 0, 11)]
    [InlineData(9378, 9, 13, 0, 1)]
    [InlineData(9377, 10, 13, 1, 12)]
    public void Constructor_ShouldNotCompleteUnitEarly_WhenLastMonthOfPersianCalendarIsCutOff(int year, int month, int day, int expectedYears, int expectedMonths)
    {
        var calendar = new PersianCalendar(); // 9999-12-31 is day 13 of month 10 of year 9378; AddMonths and AddYears move later days to it
        var sut = new DateSpan(calendar.ToDateTime(year, month, day, 0, 0, 0, 0), DateTime.MaxValue, calendar);

        Assert.Equal(expectedYears, sut.Years);
        Assert.Equal(expectedMonths, sut.Months);
        Assert.True(sut.TotalYears >= expectedYears && sut.TotalYears < expectedYears + 1);
        Assert.True(sut.TotalMonths >= expectedMonths && sut.TotalMonths < expectedMonths + 1);
    }

    [Fact]
    public void TotalYears_ShouldUseRemainderOfSupportedRange_WhenNoOtherAnniversaryIsSupported()
    {
        var sut = new DateSpan(new DateTime(2021, 3, 1), new DateTime(2021, 6, 1), new SingleYearCalendar());

        Assert.Equal(0, sut.Years);
        Assert.Equal(92d / 306d, sut.TotalYears, 12); // 1 March to 31 December
        Assert.Equal(3, sut.Months);
        Assert.Equal(3, sut.TotalMonths);
    }

    [Theory]
    [InlineData("2021-01-15", "2022-01-20", 7, int.MaxValue)] // months 7 and later fail; 12 months are completed, not 6
    [InlineData("2021-01-15", "2022-01-20", 13, 13)] // only the next anniversary fails
    [InlineData("2021-01-15", "2021-01-20", 1, 1)]
    [InlineData("9990-01-15", "9999-12-31", 7, int.MaxValue)]
    [InlineData("9999-12-05", "9999-12-31", -1, -1)] // the next anniversary is not supported, the previous one fails
    public void Constructor_ShouldThrowExceptionOfCalendar_WhenAnniversaryIsWithinSupportedRange(string start, string end, int firstFailure, int lastFailure)
    {
        var expected = new ArgumentException("The month table is corrupt.");
        var calendar = new FailingCalendar(months => months >= firstFailure && months <= lastFailure, expected);

        var actual = Assert.Throws<ArgumentException>(() => new DateSpan(ParseDate(start), ParseDate(end), calendar));

        Assert.Same(expected, actual);
    }

    [Fact]
    public void Constructor_ShouldThrowExceptionOfCalendar_WhenExceptionIsNotAboutRange()
    {
        var expected = new ArgumentNullException("table");
        var calendar = new FailingCalendar(months => months > 0, expected);

        var actual = Assert.Throws<ArgumentNullException>(() => new DateSpan(new DateTime(9999, 12, 5), new DateTime(9999, 12, 31), calendar));

        Assert.Same(expected, actual);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TotalMonths_ShouldEstimate_WhenNextAnniversaryIsNotSupportedByCustomCalendar(bool isOutOfRange)
    {
        var exception = isOutOfRange ? new ArgumentOutOfRangeException("months") : new ArgumentException("The result is not supported."); // calendars of .NET use both
        var calendar = new FailingCalendar(months => months > 0, exception);

        var sut = new DateSpan(new DateTime(9999, 12, 5), new DateTime(9999, 12, 31), calendar);

        Assert.Equal(0, sut.Months);
        Assert.Equal(26d / 30d, sut.TotalMonths, 12); // 5 November to 5 December
    }

    [Theory]
    [InlineData("9998-07-05", 1, 17)]
    [InlineData("9999-12-05", 0, 0)]
    public void Constructor_ShouldSupportLastDate_WhenCalendarDerivesFromSupportedCalendar(string start, int expectedYears, int expectedMonths)
    {
        foreach (var calendar in new Calendar[] { new DerivedJapaneseCalendar(), new DerivedTaiwanCalendar(), new DerivedJulianCalendar() }) // these report the end of their range with an ArgumentException
        {
            var sut = new DateSpan(ParseDate(start), DateTime.MaxValue, calendar);

            Assert.Equal(expectedYears, sut.Years);
            Assert.Equal(expectedMonths, sut.Months);
            Assert.InRange(sut.TotalYears, expectedYears, expectedYears + 1);
            Assert.InRange(sut.TotalMonths, expectedMonths, expectedMonths + 1);
        }
    }

    [Fact]
    public void Constructor_ShouldCountByDerivedCalendar_WhenAnniversaryIsLastDateOfPersianCalendar()
    {
        var calendar = new ThirtyDayMonthCalendar();
        var start = DateTime.MaxValue.Date.AddDays(-120);

        var sut = new DateSpan(start, DateTime.MaxValue.Date, calendar);

        Assert.NotEqual(calendar.GetDayOfMonth(start), calendar.GetDayOfMonth(DateTime.MaxValue)); // the days of PersianCalendar say nothing about the months of this calendar
        Assert.Equal(4, sut.Months);
        Assert.Equal(4, sut.TotalMonths);
    }

    [Theory]
    [InlineData(typeof(HebrewCalendar), "1582-12-31T23:59:59", "2021-01-01T00:00:00", "start")]
    [InlineData(typeof(HebrewCalendar), "2021-01-01T00:00:00", "5343-03-05T00:00:00", "end")]
    [InlineData(typeof(UmAlQuraCalendar), "1400-03-05T00:00:00", "1400-03-06T00:00:00", "start")]
    [InlineData(typeof(TaiwanCalendar), "1911-12-31T00:00:00", "2021-01-01T00:00:00", "start")]
    [InlineData(typeof(ChineseLunisolarCalendar), "2101-01-29T00:00:00", "2021-01-01T00:00:00", "start")]
    public void Constructor_ShouldThrowArgumentOutOfRangeException_WhenDateIsNotSupportedByCalendar(Type calendarType, string start, string end, string expectedParamName)
    {
        var calendar = (Calendar)Activator.CreateInstance(calendarType);

        var sut = Assert.Throws<ArgumentOutOfRangeException>(() => new DateSpan(DateTime.Parse(start, CultureInfo.InvariantCulture), DateTime.Parse(end, CultureInfo.InvariantCulture), calendar));

        Assert.Equal(expectedParamName, sut.ParamName);
    }

    [Theory]
    [InlineData(-2, "0622-07-18", "0622-07-20")] // HijriCalendar reads the first date as a day of year 0, and throws for the second
    [InlineData(-2, "0622-07-19", "0622-07-20")]
    [InlineData(-1, "0622-07-18", "0622-07-19")]
    public void Constructor_ShouldThrowArgumentOutOfRangeException_WhenCalendarCannotConvertItsFirstDates(int adjustment, string unsupported, string firstSupported)
    {
        var calendar = new HijriCalendar { HijriAdjustment = adjustment };
        var date = ParseDate(unsupported);

        Assert.True(date >= calendar.MinSupportedDateTime);

        var asStart = Assert.Throws<ArgumentOutOfRangeException>(() => new DateSpan(date, new DateTime(2021, 1, 1), calendar));
        var asEnd = Assert.Throws<ArgumentOutOfRangeException>(() => new DateSpan(new DateTime(2021, 1, 1), date, calendar));

        Assert.Equal("start", asStart.ParamName);
        Assert.Equal("end", asEnd.ParamName);
        Assert.Equal(date, asStart.ActualValue);
        Assert.Contains(nameof(HijriCalendar), asStart.Message);
        Assert.Equal(1, new DateSpan(ParseDate(firstSupported), ParseDate(firstSupported).AddDays(1), calendar).Days);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Constructor_ShouldSupportFirstDate_WhenHijriAdjustmentIsNotNegative(int adjustment)
    {
        var calendar = new HijriCalendar { HijriAdjustment = adjustment };
        var start = calendar.MinSupportedDateTime;

        var sut = new DateSpan(start, calendar.AddMonths(start, 13), calendar);

        Assert.Equal(1, sut.Years);
        Assert.Equal(13, sut.Months);
        Assert.Equal(13, sut.TotalMonths);
    }

    [Theory]
    [InlineData(100, 29, 29)] // leap years in which JulianCalendar.AddMonths gives 28 February before .NET 12, https://github.com/dotnet/runtime/pull/138360
    [InlineData(1700, 31, 29)]
    [InlineData(1900, 29, 29)]
    [InlineData(1900, 30, 29)]
    [InlineData(1900, 31, 29)]
    [InlineData(2100, 31, 29)]
    [InlineData(9900, 31, 29)]
    [InlineData(400, 31, 29)] // divisible by 400
    [InlineData(2000, 29, 29)]
    [InlineData(2000, 31, 29)]
    [InlineData(1904, 30, 29)] // ordinary leap years
    [InlineData(2024, 31, 29)]
    [InlineData(1901, 29, 28)] // common years
    [InlineData(2023, 31, 28)]
    [InlineData(100, 28, 28)] // 28 February is the anniversary of 28 January
    [InlineData(1900, 28, 28)]
    [InlineData(2000, 28, 28)]
    public void Months_ShouldBeCompletedExactlyOnTick_WhenFebruaryOfJulianCalendarEnds(int year, int startDay, int expectedDay)
    {
        var calendar = new JulianCalendar();
        var start = calendar.ToDateTime(year, 1, startDay, 13, 14, 15, 16).AddTicks(17);
        var anniversary = calendar.ToDateTime(year, 2, expectedDay, 13, 14, 15, 16).AddTicks(17);

        var before = new DateSpan(start, anniversary.AddTicks(-1), calendar);
        var sut = new DateSpan(start, anniversary, calendar);
        var after = new DateSpan(start, anniversary.AddTicks(1), calendar);

        Assert.Equal(0, before.Months);
        Assert.InRange(before.TotalMonths, 0.999999, 1);
        Assert.Equal(1, sut.Months);
        Assert.Equal(1, sut.TotalMonths);
        Assert.Equal((anniversary - start).Ticks, sut.Ticks);
        Assert.Equal(1, after.Months);
        Assert.InRange(after.TotalMonths, 1, 1.000001);
        Assert.Equal(sut, new DateSpan(anniversary, start, calendar));
    }

    [Theory]
    [InlineData(96, 4, 29)] // to a leap year in which JulianCalendar.AddYears gives 28 February before .NET 12
    [InlineData(1896, 4, 29)]
    [InlineData(1704, 196, 29)]
    [InlineData(2096, 4, 29)]
    [InlineData(1996, 4, 29)] // to a year divisible by 400
    [InlineData(1900, 4, 29)] // to an ordinary leap year
    [InlineData(2020, 4, 29)]
    [InlineData(1900, 1, 28)] // to a common year
    [InlineData(2020, 3, 28)]
    public void Years_ShouldBeCompletedExactlyOnTick_WhenStartIsLeapDayOfJulianCalendar(int year, int years, int expectedDay)
    {
        var calendar = new JulianCalendar();
        var start = calendar.ToDateTime(year, 2, 29, 13, 14, 15, 16).AddTicks(17);
        var anniversary = calendar.ToDateTime(year + years, 2, expectedDay, 13, 14, 15, 16).AddTicks(17);

        var before = new DateSpan(start, anniversary.AddTicks(-1), calendar);
        var sut = new DateSpan(start, anniversary, calendar);

        Assert.Equal(years - 1, before.Years);
        Assert.Equal(years * 12 - 1, before.Months);
        Assert.Equal(years, sut.Years);
        Assert.Equal(years, sut.TotalYears);
        Assert.Equal(years * 12, sut.Months);
        Assert.Equal(years * 12, sut.TotalMonths);
    }

    [Fact]
    public void Years_ShouldBeCompletedOnTwentyEighthOfFebruary_WhenStartIsTwentyEighthOfFebruaryInJulianCalendar()
    {
        var calendar = new JulianCalendar();
        var start = calendar.ToDateTime(1896, 2, 28, 0, 0, 0, 0);

        var sut = new DateSpan(start, calendar.ToDateTime(1900, 2, 28, 0, 0, 0, 0), calendar);

        Assert.Equal(4, sut.Years);
        Assert.Equal(4, sut.TotalYears);
        Assert.Equal(48, sut.Months);
    }

    [Theory]
    [InlineData(1, 31, 2, 15, 15d / 29d)] // to 29 February
    [InlineData(1, 31, 3, 15, 1 + 15d / 31d)] // from 29 February to 31 March
    public void TotalMonths_ShouldUseLeapDay_WhenJulianYearIsNotLeapYearInGregorianCalendar(int startMonth, int startDay, int endMonth, int endDay, double expected)
    {
        var calendar = new JulianCalendar();

        var sut = new DateSpan(calendar.ToDateTime(1900, startMonth, startDay, 0, 0, 0, 0), calendar.ToDateTime(1900, endMonth, endDay, 0, 0, 0, 0), calendar);

        Assert.Equal(expected, sut.TotalMonths, 12);
    }

    [Fact]
    public void Months_ShouldFollowCalendar_WhenCalendarDerivesFromJulianCalendar()
    {
        foreach (var calendar in new JulianCalendar[] { new DerivedJulianCalendar(), new ShortFebruaryCalendar() })
        {
            var start = calendar.ToDateTime(1900, 1, 31, 0, 0, 0, 0);
            var anniversary = calendar.AddMonths(start, 1); // 28 or 29 February; the calendar decides

            Assert.Equal(0, new DateSpan(start, anniversary.AddTicks(-1), calendar).Months);
            Assert.Equal(1, new DateSpan(start, anniversary, calendar).Months);
            Assert.Equal(1, new DateSpan(start, anniversary, calendar).TotalMonths);
        }
    }

    public static IEnumerable<object[]> GetCalendars()
    {
        yield return new object[] { (Func<Calendar>)(() => new ChineseLunisolarCalendar()) };
        yield return new object[] { (Func<Calendar>)(() => new JapaneseLunisolarCalendar()) };
        yield return new object[] { (Func<Calendar>)(() => new KoreanLunisolarCalendar()) };
        yield return new object[] { (Func<Calendar>)(() => new TaiwanLunisolarCalendar()) };
        yield return new object[] { (Func<Calendar>)(() => new GregorianCalendar()) };
        yield return new object[] { (Func<Calendar>)(() => new HebrewCalendar()) };
        yield return new object[] { (Func<Calendar>)(() => new HijriCalendar { HijriAdjustment = 0 }) }; // otherwise a setting of the operating system
        yield return new object[] { (Func<Calendar>)(() => new JapaneseCalendar()) };
        yield return new object[] { (Func<Calendar>)(() => new JulianCalendar()) };
        yield return new object[] { (Func<Calendar>)(() => new KoreanCalendar()) };
        yield return new object[] { (Func<Calendar>)(() => new PersianCalendar()) };
        yield return new object[] { (Func<Calendar>)(() => new TaiwanCalendar()) };
        yield return new object[] { (Func<Calendar>)(() => new ThaiBuddhistCalendar()) };
        yield return new object[] { (Func<Calendar>)(() => new UmAlQuraCalendar()) };
        yield return new object[] { (Func<Calendar>)(() => new DelegatingCalendar()) };
    }

    [Fact]
    public void GetHashCode_ShouldBeEqual_WhenEndpointsAreReversed()
    {
        var start = new DateTime(2020, 2, 29, 22, 0, 0);
        var end = new DateTime(2021, 3, 31, 1, 0, 0);

        Assert.Equal(new DateSpan(start, end), new DateSpan(end, start));
        Assert.Equal(new DateSpan(start, end).GetHashCode(), new DateSpan(end, start).GetHashCode());
    }

    [Fact]
    public void Constructor_ShouldAgreeWithCivilCalendar_ForEveryStartOfTwoYears()
    {
        var hours = new[] { 0, 9, 22 };
        var offsets = new[] { 0, 1, 27, 28, 29, 30, 31, 32, 58, 59, 60, 61, 89, 90, 92, 364, 365, 366, 367, 730, 731, 1460, 1461 };

        for (var day = new DateTime(2019, 3, 1); day < new DateTime(2021, 3, 1); day = day.AddDays(1))
        {
            foreach (var startHour in hours)
            {
                foreach (var endHour in hours)
                {
                    foreach (var offset in offsets)
                    {
                        var start = day.AddHours(startHour);
                        var end = day.AddDays(offset).AddHours(endHour);
                        if (end < start) { continue; }

                        var elapsedHours = (GetJulianDayNumber(end) - GetJulianDayNumber(start)) * 24 + endHour - startHour;
                        var months = CountMonths(start, end);
                        var totalMonths = GetTotal(start, end, months, 1);
                        var totalYears = GetTotal(start, end, months / 12, 12);
                        var sut = new DateSpan(start, end);

                        if (sut.Days != elapsedHours / 24 || sut.Hours != elapsedHours % 24 || sut.Months != months || sut.Years != months / 12)
                        {
                            Assert.Fail($"{start:s} to {end:s}: {sut}, expected {months / 12}:{months}:{elapsedHours / 24}:{elapsedHours % 24}.");
                        }

                        if (Math.Abs(sut.TotalMonths - totalMonths) > 1e-12 || Math.Abs(sut.TotalYears - totalYears) > 1e-12)
                        {
                            Assert.Fail($"{start:s} to {end:s}: {sut.TotalYears} years and {sut.TotalMonths} months, expected {totalYears} and {totalMonths}.");
                        }
                    }
                }
            }
        }
    }

    private static int CountMonths(DateTime start, DateTime end) // compares the fields of the dates; does not add months
    {
        var dueDay = Math.Min(start.Day, DateTime.DaysInMonth(end.Year, end.Month));
        var isDue = end.Day > dueDay || (end.Day == dueDay && end.TimeOfDay >= start.TimeOfDay);
        return (end.Year - start.Year) * 12 + end.Month - start.Month - (isDue ? 0 : 1);
    }

    private static double GetTotal(DateTime start, DateTime end, int completed, int monthsPerUnit) // interpolates between anniversaries given as day numbers; does not add months
    {
        var previous = GetAnniversaryHour(start, completed * monthsPerUnit);
        var next = GetAnniversaryHour(start, (completed + 1) * monthsPerUnit);
        return completed + (GetJulianDayNumber(end) * 24 + end.Hour - previous) / (double)(next - previous);
    }

    private static int GetAnniversaryHour(DateTime start, int months)
    {
        var month = start.Year * 12 + start.Month - 1 + months;
        var firstDay = new DateTime(month / 12, month % 12 + 1, 1);
        return (GetJulianDayNumber(firstDay) + Math.Min(start.Day, DateTime.DaysInMonth(firstDay.Year, firstDay.Month)) - 1) * 24 + start.Hour;
    }

    private static int GetJulianDayNumber(DateTime date) // Fliegel and Van Flandern, Communications of the ACM 11 (1968); does not subtract dates
    {
        var a = (date.Month - 14) / 12;
        return 1461 * (date.Year + 4800 + a) / 4 + 367 * (date.Month - 2 - 12 * a) / 12 - 3 * ((date.Year + 4900 + a) / 100) / 4 + date.Day - 32075;
    }

    private static DateTime ParseDate(string value)
    {
        return DateTime.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    private static Calendar CreateCalendar(string assemblyName)
    {
        var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName(assemblyName), AssemblyBuilderAccess.Run);
        var type = assembly.DefineDynamicModule(assemblyName).DefineType("Contoso.FiscalCalendar", TypeAttributes.Public, typeof(DelegatingCalendar));
        return (Calendar)Activator.CreateInstance(type.CreateTypeInfo().AsType());
    }

    private sealed class ThirteenMonthCalendar : GregorianCalendar // every year has 13 months of 28 days
    {
        public override DateTime AddMonths(DateTime time, int months)
        {
            return time.AddDays(months * 28);
        }

        public override DateTime AddYears(DateTime time, int years)
        {
            return time.AddDays(years * 364);
        }
    }

    private sealed class FailingCalendar : GregorianCalendar
    {
        private readonly Func<int, bool> _fails;
        private readonly Exception _exception;

        public FailingCalendar(Func<int, bool> fails, Exception exception)
        {
            _fails = fails;
            _exception = exception;
        }

        public override DateTime AddMonths(DateTime time, int months)
        {
            return _fails(months) ? throw _exception : base.AddMonths(time, months);
        }
    }

    private sealed class ThirtyDayMonthCalendar : PersianCalendar // has months and years of its own
    {
        public override DateTime AddMonths(DateTime time, int months)
        {
            return time.AddDays(months * 30);
        }

        public override DateTime AddYears(DateTime time, int years)
        {
            return time.AddDays(years * 360);
        }
    }

    private sealed class DerivedJapaneseCalendar : JapaneseCalendar
    {
    }

    private sealed class DerivedTaiwanCalendar : TaiwanCalendar
    {
    }

    private sealed class DerivedJulianCalendar : JulianCalendar
    {
    }

    private sealed class ShortFebruaryCalendar : JulianCalendar // never uses 29 February as an anniversary
    {
        public override DateTime AddMonths(DateTime time, int months)
        {
            var result = base.AddMonths(time, months);
            return GetMonth(result) == 2 && GetDayOfMonth(result) == 29 ? result.AddDays(-1) : result;
        }
    }

    private sealed class SingleYearCalendar : GregorianCalendar // supports 2021 only
    {
        public override DateTime MinSupportedDateTime => new DateTime(2021, 1, 1);

        public override DateTime MaxSupportedDateTime => new DateTime(2022, 1, 1).AddTicks(-1);

        public override DateTime AddYears(DateTime time, int years)
        {
            return years == 0 ? time : throw new ArgumentOutOfRangeException(nameof(years));
        }
    }

    private sealed class ShortMonthCalendar : GregorianCalendar
    {
        public override int GetDaysInMonth(int year, int month, int era)
        {
            return 10;
        }
    }

    public class DelegatingCalendar : Calendar // public and not sealed; CreateCalendar derives from it in another assembly
    {
        private readonly GregorianCalendar _inner = new GregorianCalendar();

        public override DateTime MinSupportedDateTime => _inner.MinSupportedDateTime;

        public override DateTime MaxSupportedDateTime => _inner.MaxSupportedDateTime;

        public override CalendarAlgorithmType AlgorithmType => _inner.AlgorithmType;

        public override int[] Eras => _inner.Eras;

        public override int TwoDigitYearMax
        {
            get => _inner.TwoDigitYearMax;
            set => _inner.TwoDigitYearMax = value;
        }

        public override DateTime AddMonths(DateTime time, int months)
        {
            return _inner.AddMonths(time, months);
        }

        public override DateTime AddYears(DateTime time, int years)
        {
            return _inner.AddYears(time, years);
        }

        public override int GetDayOfMonth(DateTime time)
        {
            return _inner.GetDayOfMonth(time);
        }

        public override DayOfWeek GetDayOfWeek(DateTime time)
        {
            return _inner.GetDayOfWeek(time);
        }

        public override int GetDayOfYear(DateTime time)
        {
            return _inner.GetDayOfYear(time);
        }

        public override int GetDaysInMonth(int year, int month, int era)
        {
            return _inner.GetDaysInMonth(year, month, era);
        }

        public override int GetDaysInYear(int year, int era)
        {
            return _inner.GetDaysInYear(year, era);
        }

        public override int GetEra(DateTime time)
        {
            return _inner.GetEra(time);
        }

        public override int GetMonth(DateTime time)
        {
            return _inner.GetMonth(time);
        }

        public override int GetMonthsInYear(int year, int era)
        {
            return _inner.GetMonthsInYear(year, era);
        }

        public override int GetYear(DateTime time)
        {
            return _inner.GetYear(time);
        }

        public override bool IsLeapDay(int year, int month, int day, int era)
        {
            return _inner.IsLeapDay(year, month, day, era);
        }

        public override bool IsLeapMonth(int year, int month, int era)
        {
            return _inner.IsLeapMonth(year, month, era);
        }

        public override bool IsLeapYear(int year, int era)
        {
            return _inner.IsLeapYear(year, era);
        }

        public override DateTime ToDateTime(int year, int month, int day, int hour, int minute, int second, int millisecond, int era)
        {
            return _inner.ToDateTime(year, month, day, hour, minute, second, millisecond, era);
        }

        public override int ToFourDigitYear(int year)
        {
            return _inner.ToFourDigitYear(year);
        }
    }
}
