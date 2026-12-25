using System;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit;
using Codebelt.Extensions.Xunit.Hosting.AspNetCore;
using Cuemon.Extensions.AspNetCore.Http.Headers;
using Cuemon.Messaging;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace Cuemon.AspNetCore.Http.Headers;
public class CorrelationIdentifierUniquenessTest : Test
{
    public CorrelationIdentifierUniquenessTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public async Task InvokeAsync_ShouldIdentifyEveryCorrelation_ConfiguredByDefault()
    {
        using (var filter = WebHostTestFactory.Create(pipelineSetup: app =>
               {
                   app.UseCorrelationIdentifier();
                   app.Run(context => context.Response.WriteAsync(context.Items[CorrelationIdentifierMiddleware.HttpContextItemsKey]!.ToString()!));
               }))
        {
            var client = filter.Host.GetTestClient();
            var first = await client.GetAsync("/");
            var second = await client.GetAsync("/");
            var firstId = first.Headers.GetValues("X-Correlation-ID").Single();
            var secondId = second.Headers.GetValues("X-Correlation-ID").Single();

            TestOutput.WriteLine(firstId);
            TestOutput.WriteLine(secondId);

            Assert.Equal(32, firstId.Length);
            Assert.NotEqual(firstId, secondId);
            Assert.Equal(firstId, await first.Content.ReadAsStringAsync());
            Assert.Equal(secondId, await second.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task InvokeAsync_ShouldUseSpecifiedToken()
    {
        using (var filter = WebHostTestFactory.Create(pipelineSetup: app =>
               {
                   app.UseCorrelationIdentifier(o => o.Token = new CorrelationToken("unit"));
                   app.Run(context => context.Response.WriteAsync("test"));
               }))
        {
            var client = filter.Host.GetTestClient();
            var first = await client.GetAsync("/");
            var second = await client.GetAsync("/");

            Assert.Equal("unit", first.Headers.GetValues("X-Correlation-ID").Single());
            Assert.Equal("unit", second.Headers.GetValues("X-Correlation-ID").Single());
        }
    }

    [Fact]
    public async Task InvokeAsync_ShouldIdentifyEveryCorrelation_WhenRequestsAreConcurrent()
    {
        const int concurrentRequests = 32;
        var pending = concurrentRequests;
        var allArrived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        using (var filter = WebHostTestFactory.Create(pipelineSetup: app =>
               {
                   app.UseCorrelationIdentifier(o => o.HeaderName = "X-Unit-ID"); // customizing another option must not affect the default token
                   app.Run(async context =>
                   {
                       if (Interlocked.Decrement(ref pending) == 0) { allArrived.SetResult(); }
                       await allArrived.Task.WaitAsync(TimeSpan.FromSeconds(30)); // ensures that all requests are in flight simultaneously
                       await context.Response.WriteAsync(context.Items[CorrelationIdentifierMiddleware.HttpContextItemsKey]!.ToString()!);
                   });
               }))
        {
            var client = filter.Host.GetTestClient();
            var responses = await Task.WhenAll(Enumerable.Range(0, concurrentRequests).Select(_ => client.GetAsync("/")));
            var headerIds = responses.Select(response => response.Headers.GetValues("X-Unit-ID").Single()).ToList();
            var itemIds = await Task.WhenAll(responses.Select(response => response.Content.ReadAsStringAsync()));

            Assert.Equal(concurrentRequests, headerIds.Distinct().Count());
            Assert.Equal(headerIds, itemIds);
        }
    }

    [Fact]
    public async Task InvokeAsync_ShouldRetainIdentifier_WhenPipelineIsReExecuted()
    {
        string failedId = null;

        using (var filter = WebHostTestFactory.Create(pipelineSetup: app =>
               {
                   app.UseExceptionHandler("/error"); // invokes the subsequent middleware once more for the same request
                   app.UseCorrelationIdentifier();
                   app.Run(context =>
                   {
                       var id = context.Items[CorrelationIdentifierMiddleware.HttpContextItemsKey]!.ToString()!;
                       if (context.Request.Path == "/error") { return context.Response.WriteAsync(id); }
                       failedId = id;
                       throw new InvalidOperationException();
                   });
               }))
        {
            var response = await filter.Host.GetTestClient().GetAsync("/");

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            Assert.NotNull(failedId);
            Assert.Equal(failedId, await response.Content.ReadAsStringAsync());
            Assert.Equal(failedId, response.Headers.GetValues("X-Correlation-ID").Single());
        }
    }
}
