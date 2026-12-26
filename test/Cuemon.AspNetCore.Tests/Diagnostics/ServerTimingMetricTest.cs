using System;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.AspNetCore.Diagnostics;
public class ServerTimingMetricTest : Test
{
    public ServerTimingMetricTest(ITestOutputHelper output) : base(output)
    {
    }

    [Theory]
    [InlineData("plain text", "db;dur=1.5;desc=\"plain text\"")]
    [InlineData("", "db;dur=1.5;desc=\"\"")]
    [InlineData("   ", "db;dur=1.5;desc=\"   \"")]
    [InlineData("a;b=c, 'd'", "db;dur=1.5;desc=\"a;b=c, 'd'\"")]
    [InlineData("say \"hi\"", "db;dur=1.5;desc=\"say \\\"hi\\\"\"")]
    [InlineData("C:\\temp", "db;dur=1.5;desc=\"C:\\\\temp\"")]
    [InlineData("C:\\temp\\", "db;dur=1.5;desc=\"C:\\\\temp\\\\\"")]
    [InlineData("a\\\"b", "db;dur=1.5;desc=\"a\\\\\\\"b\"")]
    [InlineData("\\\\\"\"\\\"", "db;dur=1.5;desc=\"\\\\\\\\\\\"\\\"\\\\\\\"\"")]
    public void ToString_ShouldEscapeDescription(string description, string expected)
    {
        var sut = new ServerTimingMetric("db", TimeSpan.FromMilliseconds(1.5), description);

        Assert.Equal(expected, sut.ToString());
        Assert.Equal("db", sut.Name);
        Assert.Equal(TimeSpan.FromMilliseconds(1.5), sut.Duration);
        Assert.Equal(description, sut.Description);
    }

    [Fact]
    public void ToString_ShouldHandleOptionalDurationAndNullDescription()
    {
        var nameOnly = new ServerTimingMetric("cache");
        var clampedDuration = new ServerTimingMetric("db", TimeSpan.FromMilliseconds(-5), null);
        var descriptionOnly = new ServerTimingMetric("api", null, "path \"C:\\v1\"");

        Assert.Equal("cache", nameOnly.ToString());
        Assert.Null(nameOnly.Duration);
        Assert.Null(nameOnly.Description);

        Assert.Equal("db;dur=0.0", clampedDuration.ToString());
        Assert.Equal(TimeSpan.Zero, clampedDuration.Duration);
        Assert.Null(clampedDuration.Description);

        Assert.Equal("api;desc=\"path \\\"C:\\\\v1\\\"\"", descriptionOnly.ToString());
        Assert.Null(descriptionOnly.Duration);
        Assert.Equal("path \"C:\\v1\"", descriptionOnly.Description);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Ctor_ShouldThrow_WhenNameIsNullOrWhitespace(string name)
    {
        Assert.ThrowsAny<ArgumentException>(() => new ServerTimingMetric(name));
    }
}
