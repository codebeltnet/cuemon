using System;
using System.Globalization;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit;
using Codebelt.Extensions.Xunit.Hosting.AspNetCore;
using Cuemon.Extensions.AspNetCore.Http.Headers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Cuemon.AspNetCore.Http.Headers;
public class ExpiresHeaderValueTest : Test
{
    public ExpiresHeaderValueTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public async Task ToString_ShouldBeRelativeToTimeOfInvocation()
    {
        var sut = new ExpiresHeaderValue(TimeSpan.FromHours(1));
        var first = Parse(sut.ToString());

        await Task.Delay(TimeSpan.FromSeconds(1.1)); // the header has a resolution of one second

        Assert.True(Parse(sut.ToString()) > first);

        DateTime Parse(string value) => DateTime.ParseExact(value, "R", CultureInfo.InvariantCulture);
    }

    [Fact]
    public async Task ToString_ShouldBeRelativeToEveryResponse_WhenUsedByCacheableMiddleware()
    {
        var maxAge = TimeSpan.FromDays(7);

        using (var filter = WebHostTestFactory.Create(pipelineSetup: app =>
               {
                   app.UseCacheControl();
                   app.Run(context => context.Response.WriteAsync("unit"));
               }))
        {
            var client = filter.Host.GetTestClient();
            await client.GetAsync("/"); // ensures that the options have been created

            await Task.Delay(TimeSpan.FromSeconds(1.1)); // the header has a resolution of one second

            var before = DateTimeOffset.UtcNow;
            var response = await client.GetAsync("/");
            var after = DateTimeOffset.UtcNow;

            Assert.InRange(response.Content.Headers.Expires!.Value, before.Add(maxAge).AddSeconds(-1), after.Add(maxAge));
        }
    }

    [Fact]
    public void Constructor_ShouldThrowArgumentOutOfRangeException_WhenPeriodCannotBeRepresented()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ExpiresHeaderValue(TimeSpan.MaxValue));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ExpiresHeaderValue(TimeSpan.MinValue));
    }

    [Fact]
    public async Task ToString_ShouldNotThrow_WhenPeriodExceedsDateTimeAsTimePasses()
    {
        var sut = new ExpiresHeaderValue(DateTime.MaxValue - DateTime.UtcNow - TimeSpan.FromSeconds(1));

        await Task.Delay(TimeSpan.FromSeconds(1.1)); // the configured period now ends later than DateTime.MaxValue

        Assert.Equal("Fri, 31 Dec 9999 23:59:59 GMT", sut.ToString());
    }
}
