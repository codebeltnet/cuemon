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

        Assert.Equal(10.163736044430246, span.TotalYears);
        Assert.Equal(121.02596734425681, span.TotalMonths);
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

        Assert.Equal("0:09:266:00:00:00.0", span.ToString());
        Assert.Equal(0, span.Years);
        Assert.Equal(9, span.Months);
        Assert.Equal(266, span.Days);
        Assert.Equal(0, span.Hours);
        Assert.Equal(0, span.Minutes);
        Assert.Equal(0, span.Seconds);
        Assert.Equal(0, span.Milliseconds);

        Assert.Equal(0.751412429378531, span.TotalYears);
        Assert.Equal(9, span.TotalMonths);
        Assert.Equal(266, span.TotalDays);
        Assert.Equal(6384, span.TotalHours);
        Assert.Equal(383040, span.TotalMinutes);
        Assert.Equal(22982400, span.TotalSeconds);
        Assert.Equal(22982400000, span.TotalMilliseconds);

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
        Assert.Equal(11, span.TotalMonths);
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
        yield return new object[] { new DateTime(31, 3, 5), new DateTime(31, 3, 6), (Func<Calendar>)(() => new JapaneseLunisolarCalendar()) };
        yield return new object[] { new DateTime(2021, 3, 5), new DateTime(2021, 3, 6), (Func<Calendar>)(() => new KoreanLunisolarCalendar()) };
        yield return new object[] { new DateTime(100, 3, 5), new DateTime(100, 3, 6), (Func<Calendar>)(() => new TaiwanLunisolarCalendar()) };
        yield return new object[] { new DateTime(2021, 3, 5), new DateTime(2021, 3, 6), (Func<Calendar>)(() => new GregorianCalendar()) };
        yield return new object[] { new DateTime(5343, 3, 5), new DateTime(5343, 3, 6), (Func<Calendar>)(() => new HebrewCalendar()) };
        yield return new object[] { new DateTime(2021, 3, 5), new DateTime(2021, 3, 6), (Func<Calendar>)(() => new HijriCalendar()) };
        yield return new object[] { new DateTime(2021, 3, 5), new DateTime(2021, 3, 6), (Func<Calendar>)(() => new JapaneseCalendar()) };
        yield return new object[] { new DateTime(2021, 3, 5), new DateTime(2021, 3, 6), (Func<Calendar>)(() => new JulianCalendar()) };
        yield return new object[] { new DateTime(2334, 3, 5), new DateTime(2334, 3, 6), (Func<Calendar>)(() => new KoreanCalendar()) };
        yield return new object[] { new DateTime(2021, 3, 5), new DateTime(2021, 3, 6), (Func<Calendar>)(() => new PersianCalendar()) };
        yield return new object[] { new DateTime(2021, 3, 5), new DateTime(2021, 3, 6), (Func<Calendar>)(() => new TaiwanCalendar()) };
        yield return new object[] { new DateTime(2021, 3, 5), new DateTime(2021, 3, 6), (Func<Calendar>)(() => new ThaiBuddhistCalendar()) };
        yield return new object[] { new DateTime(1400, 3, 5), new DateTime(1400, 3, 6), (Func<Calendar>)(() => new UmAlQuraCalendar()) };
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
        var shortYear = new DateSpan(start, end, new ShortYearCalendar());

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
                        var sut = new DateSpan(start, end);

                        if (sut.Days != elapsedHours / 24 || sut.Hours != elapsedHours % 24 || sut.Months != months || sut.Years != months / 12)
                        {
                            Assert.Fail($"{start:s} to {end:s}: {sut}, expected {months / 12}:{months}:{elapsedHours / 24}:{elapsedHours % 24}.");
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

    private static int GetJulianDayNumber(DateTime date) // Fliegel and Van Flandern, Communications of the ACM 11 (1968); does not subtract dates
    {
        var a = (date.Month - 14) / 12;
        return 1461 * (date.Year + 4800 + a) / 4 + 367 * (date.Month - 2 - 12 * a) / 12 - 3 * ((date.Year + 4900 + a) / 100) / 4 + date.Day - 32075;
    }

    private static Calendar CreateCalendar(string assemblyName)
    {
        var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName(assemblyName), AssemblyBuilderAccess.Run);
        var type = assembly.DefineDynamicModule(assemblyName).DefineType("Contoso.FiscalCalendar", TypeAttributes.Public, typeof(DelegatingCalendar));
        return (Calendar)Activator.CreateInstance(type.CreateTypeInfo().AsType());
    }

    private sealed class ShortYearCalendar : GregorianCalendar
    {
        public override int GetDaysInYear(int year, int era)
        {
            return 100;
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
