using System;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Extensions;
public class TimeSpanExtensionsTest : Test
{
    public TimeSpanExtensionsTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void GetTotalNanoseconds_ShouldConvertTicksToNanoseconds()
    {
        var ts = TimeSpan.FromHours(1);
        Assert.Equal(3.6E+12, ts.GetTotalNanoseconds());
    }

    [Fact]
    public void GetTotalMicroseconds_ShouldConvertTicksToMicroseconds()
    {
        var ts = TimeSpan.FromHours(1);
        Assert.Equal(3.6E+9, ts.GetTotalMicroseconds());
    }

    [Fact]
    public void Floor_ShouldRoundDownToNearestUnit()
    {
        var ts1 = TimeSpan.FromMinutes(280);
        var ts2 = TimeSpan.FromMinutes(45);

        Assert.Equal(ts1.Floor(1, TimeUnit.Hours), ts1.Floor(TimeSpan.FromHours(1)));
        Assert.Equal(TimeSpan.FromHours(4), ts1.Floor(1, TimeUnit.Hours));

        Assert.Equal(ts2.Floor(1, TimeUnit.Hours), ts2.Floor(TimeSpan.FromHours(1)));
        Assert.Equal(TimeSpan.FromHours(0), ts2.Floor(1, TimeUnit.Hours));
    }

    [Fact]
    public void Ceiling_ShouldRoundUpToNearestUnit()
    {
        var ts1 = TimeSpan.FromMinutes(280);
        var ts2 = TimeSpan.FromMinutes(45);

        Assert.Equal(ts1.Ceiling(1, TimeUnit.Hours), ts1.Ceiling(TimeSpan.FromHours(1)));
        Assert.Equal(TimeSpan.FromHours(5), ts1.Ceiling(1, TimeUnit.Hours));

        Assert.Equal(ts2.Ceiling(1, TimeUnit.Hours), ts2.Ceiling(TimeSpan.FromHours(1)));
        Assert.Equal(TimeSpan.FromHours(1), ts2.Ceiling(1, TimeUnit.Hours));
    }

    [Theory]
    [InlineData(-120, -120, -120)]
    [InlineData(-90, -120, -60)]
    [InlineData(-61, -120, -60)]
    [InlineData(-60, -60, -60)]
    [InlineData(-59, -60, 0)]
    [InlineData(-30, -60, 0)]
    [InlineData(-1, -60, 0)]
    [InlineData(0, 0, 0)]
    [InlineData(1, 0, 60)]
    [InlineData(30, 0, 60)]
    [InlineData(60, 60, 60)]
    [InlineData(90, 60, 120)]
    public void Round_ShouldRoundTowardsInfinity_RegardlessOfSign(int minutes, int expectedFloor, int expectedCeiling)
    {
        var sut = TimeSpan.FromMinutes(minutes);
        var expectedFloorSpan = TimeSpan.FromMinutes(expectedFloor);
        var expectedCeilingSpan = TimeSpan.FromMinutes(expectedCeiling);

        Assert.Equal(expectedFloorSpan, sut.Floor(TimeSpan.FromHours(1)));
        Assert.Equal(expectedFloorSpan, sut.Floor(1, TimeUnit.Hours));
        Assert.Equal(expectedFloorSpan, sut.Round(TimeSpan.FromHours(1), VerticalDirection.Down));
        Assert.Equal(expectedFloorSpan, sut.Round(1, TimeUnit.Hours, VerticalDirection.Down));

        Assert.Equal(expectedCeilingSpan, sut.Ceiling(TimeSpan.FromHours(1)));
        Assert.Equal(expectedCeilingSpan, sut.Ceiling(1, TimeUnit.Hours));
        Assert.Equal(expectedCeilingSpan, sut.Round(TimeSpan.FromHours(1), VerticalDirection.Up));
        Assert.Equal(expectedCeilingSpan, sut.Round(1, TimeUnit.Hours, VerticalDirection.Up));
    }

    [Theory]
    [InlineData(1L, TimeSpan.TicksPerHour)]
    [InlineData(TimeSpan.TicksPerSecond, TimeSpan.TicksPerMinute)]
    [InlineData(90 * TimeSpan.TicksPerMinute, TimeSpan.TicksPerHour)]
    [InlineData(2 * TimeSpan.TicksPerHour, TimeSpan.TicksPerHour)]
    public void FloorAndCeiling_ShouldBeSymmetricAcrossZero(long valueTicks, long intervalTicks)
    {
        var positive = TimeSpan.FromTicks(valueTicks);
        var negative = TimeSpan.FromTicks(-valueTicks);
        var interval = TimeSpan.FromTicks(intervalTicks);

        Assert.Equal(-positive.Ceiling(interval), negative.Floor(interval));
        Assert.Equal(-positive.Floor(interval), negative.Ceiling(interval));
    }

    [Theory]
    [InlineData(-15_000_000L, 10_000_000L, -20_000_000L, -10_000_000L)]
    [InlineData(-5_000_000L, 2_500_000L, -5_000_000L, -5_000_000L)]
    [InlineData(-5_010_000L, 2_500_000L, -7_500_000L, -5_000_000L)]
    [InlineData(-11L, 10L, -20L, -10L)]
    [InlineData(-10L, 10L, -10L, -10L)]
    [InlineData(-1L, 10L, -10L, 0L)]
    [InlineData(-1L, 1L, -1L, -1L)]
    [InlineData(1L, 10L, 0L, 10L)]
    [InlineData(11L, 10L, 10L, 20L)]
    public void Round_ShouldPreserveSubSecondAndTickPrecision(long valueTicks, long intervalTicks, long expectedFloorTicks, long expectedCeilingTicks)
    {
        var sut = TimeSpan.FromTicks(valueTicks);
        var interval = TimeSpan.FromTicks(intervalTicks);
        var expectedFloor = TimeSpan.FromTicks(expectedFloorTicks);
        var expectedCeiling = TimeSpan.FromTicks(expectedCeilingTicks);

        Assert.Equal(expectedFloor, sut.Floor(interval));
        Assert.Equal(expectedFloor, sut.Floor(intervalTicks, TimeUnit.Ticks));
        Assert.Equal(expectedCeiling, sut.Ceiling(interval));
        Assert.Equal(expectedCeiling, sut.Ceiling(intervalTicks, TimeUnit.Ticks));
    }

    [Theory]
    [InlineData(90, -60, 0, 60)]
    [InlineData(60, -60, 0, 0)]
    [InlineData(30, -60, -60, 0)]
    [InlineData(0, -60, -60, -60)]
    [InlineData(-30, -60, -120, -60)]
    [InlineData(-60, -60, -120, -120)]
    [InlineData(-90, -60, -180, -120)]
    public void Round_ShouldPreserveNegativeIntervalShiftSemantics(int minutes, int intervalMinutes, int expectedFloor, int expectedCeiling)
    {
        var sut = TimeSpan.FromMinutes(minutes);
        var interval = TimeSpan.FromMinutes(intervalMinutes);
        var expectedFloorSpan = TimeSpan.FromMinutes(expectedFloor);
        var expectedCeilingSpan = TimeSpan.FromMinutes(expectedCeiling);

        Assert.Equal(expectedFloorSpan, sut.Floor(interval));
        Assert.Equal(expectedFloorSpan, sut.Floor(intervalMinutes, TimeUnit.Minutes));
        Assert.Equal(expectedCeilingSpan, sut.Ceiling(interval));
        Assert.Equal(expectedCeilingSpan, sut.Ceiling(intervalMinutes, TimeUnit.Minutes));
    }

    [Fact]
    public void Round_ShouldNotOverflowAdjustment_WhenNegativeValueAndLargeInterval()
    {
        var sut = TimeSpan.FromTicks(-5_000_000_000_000_000_000L);
        var interval = TimeSpan.FromTicks(6_000_000_000_000_000_000L);

        Assert.Equal(TimeSpan.FromTicks(-6_000_000_000_000_000_000L), sut.Floor(interval));
        Assert.Equal(TimeSpan.Zero, sut.Ceiling(interval));
    }

    [Fact]
    public void Round_ShouldSucceedAtMinValueAndMaxValue_WhenResultFitsInTimeSpan()
    {
        var oneHour = TimeSpan.FromHours(1);
        var twoTicks = TimeSpan.FromTicks(2);
        var oneTick = TimeSpan.FromTicks(1);

        Assert.Equal(TimeSpan.MinValue, TimeSpan.MinValue.Floor(oneTick));
        Assert.Equal(TimeSpan.MinValue, TimeSpan.MinValue.Ceiling(oneTick));
        Assert.Equal(TimeSpan.MinValue, TimeSpan.MinValue.Floor(twoTicks));
        Assert.Equal(TimeSpan.MinValue, TimeSpan.MinValue.Ceiling(twoTicks));
        Assert.Equal(TimeSpan.MinValue, TimeSpan.FromTicks(long.MinValue + 1).Floor(twoTicks));
        Assert.Equal(TimeSpan.FromTicks(-9_223_372_008_000_000_000L), TimeSpan.MinValue.Ceiling(oneHour));

        Assert.Equal(TimeSpan.MaxValue, TimeSpan.MaxValue.Floor(oneTick));
        Assert.Equal(TimeSpan.MaxValue, TimeSpan.MaxValue.Ceiling(oneTick));
        Assert.Equal(TimeSpan.FromTicks(9_223_372_008_000_000_000L), TimeSpan.MaxValue.Floor(oneHour));
    }

    [Fact]
    public void Round_ShouldThrowOverflowException_WhenRoundedResultExceedsTimeSpanBounds()
    {
        Assert.Throws<OverflowException>(() => TimeSpan.MinValue.Floor(TimeSpan.FromHours(1)));
        Assert.Throws<OverflowException>(() => TimeSpan.MinValue.Floor(TimeSpan.FromTicks(3)));
        Assert.Throws<OverflowException>(() => TimeSpan.FromTicks(-5_000_000_000_000_000_001L).Floor(TimeSpan.FromTicks(5_000_000_000_000_000_000L)));

        Assert.Throws<OverflowException>(() => TimeSpan.MaxValue.Ceiling(TimeSpan.FromHours(1)));
        Assert.Throws<OverflowException>(() => TimeSpan.MaxValue.Ceiling(TimeSpan.FromTicks(2)));
    }

    [Fact]
    public void Round_ShouldHandleMinValueInterval_WithoutNegationOverflow()
    {
        Assert.Equal(TimeSpan.MinValue, TimeSpan.Zero.Floor(TimeSpan.MinValue));
        Assert.Equal(TimeSpan.MinValue, TimeSpan.Zero.Ceiling(TimeSpan.MinValue));

        Assert.Equal(TimeSpan.MinValue, TimeSpan.FromTicks(1).Floor(TimeSpan.MinValue));
        Assert.Equal(TimeSpan.Zero, TimeSpan.FromTicks(1).Ceiling(TimeSpan.MinValue));

        Assert.Equal(TimeSpan.MinValue, TimeSpan.MaxValue.Floor(TimeSpan.MinValue));
        Assert.Equal(TimeSpan.Zero, TimeSpan.MaxValue.Ceiling(TimeSpan.MinValue));

        Assert.Throws<OverflowException>(() => TimeSpan.FromTicks(-1).Floor(TimeSpan.MinValue));
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => TimeSpan.Zero.Round(TimeSpan.MinValue, (VerticalDirection)99));
        Assert.Equal("direction", ex.ParamName);
    }

    [Fact]
    public void Round_ShouldThrowArgumentOutOfRangeException_WhenIntervalIsZeroOrDirectionIsInvalid()
    {
        var exFloor = Assert.Throws<ArgumentOutOfRangeException>(() => TimeSpan.FromMinutes(30).Floor(TimeSpan.Zero));
        Assert.Equal("interval", exFloor.ParamName);

        var exCeiling = Assert.Throws<ArgumentOutOfRangeException>(() => TimeSpan.FromMinutes(-30).Ceiling(0, TimeUnit.Hours));
        Assert.Equal("interval", exCeiling.ParamName);

        var exDirection = Assert.Throws<ArgumentOutOfRangeException>(() => TimeSpan.FromMinutes(30).Round(TimeSpan.FromHours(1), (VerticalDirection)99));
        Assert.Equal("direction", exDirection.ParamName);
    }
}
