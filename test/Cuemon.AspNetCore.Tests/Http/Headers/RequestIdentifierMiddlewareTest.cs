using System;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Cuemon.Extensions.AspNetCore.Http.Headers;
using Codebelt.Extensions.Xunit.Hosting.AspNetCore;
using Cuemon.Messaging;
using Cuemon.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Cuemon.AspNetCore.Http.Headers;
public class RequestIdentifierMiddlewareTest : WebHostTest<ManagedWebHostFixture>
{
    private readonly IServiceProvider _provider;
    private readonly IApplicationBuilder _pipeline;

    public RequestIdentifierMiddlewareTest(ManagedWebHostFixture hostFixture, ITestOutputHelper output) : base(hostFixture, output)
    {
        _pipeline = hostFixture.Application;
        _provider = hostFixture.Host.Services;
    }

    [Fact]
    public async Task InvokeAsync_ShouldCreateNewRequestIdHeader_ConfiguredByDelegate()
    {
        var context = _provider.GetRequiredService<IHttpContextAccessor>().HttpContext;
        var options = _provider.GetRequiredService<IOptions<RequestIdentifierOptions>>();
        var pipeline = _pipeline.Build();

        await pipeline(context);

        Assert.True(context.Response.Headers.TryGetValue(options.Value.HeaderName, out var xRequestIdHeader));

        var requestId = xRequestIdHeader.Single();

        Assert.False(ParserFactory.FromGuid().TryParse(requestId, out _, o => o.Formats = GuidFormats.N));
        Assert.Equal(32, requestId.Length);

        TestOutput.WriteLine(requestId);
    }

    [Fact]
    public async Task InvokeAsync_ShouldIgnoreExistingRequestIdHeader_ConfiguredByDefault()
    {
        var expected = "072a8d5aa1cc4a16bf04132482748243";
        var context = _provider.GetRequiredService<IHttpContextAccessor>().HttpContext;
        var options = _provider.GetRequiredService<IOptions<RequestIdentifierOptions>>();
        var pipeline = _pipeline.Build();

        context.Request.Headers.Add(options.Value.HeaderName, expected);

        await pipeline(context);

        Assert.True(context.Response.Headers.TryGetValue(options.Value.HeaderName, out var xRequestIdHeader));

        var requestId = xRequestIdHeader.Single();

        Assert.False(ParserFactory.FromGuid().TryParse(requestId, out _, o => o.Formats = GuidFormats.N));
        Assert.NotEqual(expected, requestId);
        Assert.Equal(32, requestId.Length);

        TestOutput.WriteLine(requestId);
    }

    [Fact]
    public async Task InvokeAsync_ShouldIdentifyEveryRequest_ConfiguredByDefault()
    {
        using (var filter = WebHostTestFactory.Create(pipelineSetup: app =>
               {
                   app.UseRequestIdentifier();
                   app.Run(context => context.Response.WriteAsync(context.Items[RequestIdentifierMiddleware.HttpContextItemsKey]!.ToString()!));
               }))
        {
            var client = filter.Host.GetTestClient();
            var first = await client.GetAsync("/");
            var second = await client.GetAsync("/");
            var firstId = first.Headers.GetValues("X-Request-ID").Single();
            var secondId = second.Headers.GetValues("X-Request-ID").Single();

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
                   app.UseRequestIdentifier(o => o.Token = new RequestToken("unit"));
                   app.Run(context => context.Response.WriteAsync("test"));
               }))
        {
            var client = filter.Host.GetTestClient();
            var first = await client.GetAsync("/");
            var second = await client.GetAsync("/");

            Assert.Equal("unit", first.Headers.GetValues("X-Request-ID").Single());
            Assert.Equal("unit", second.Headers.GetValues("X-Request-ID").Single());
        }
    }

    [Fact]
    public async Task InvokeAsync_ShouldIdentifyEveryRequest_WhenRequestsAreConcurrent()
    {
        const int concurrentRequests = 32;
        var pending = concurrentRequests;
        var allArrived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        using (var filter = WebHostTestFactory.Create(pipelineSetup: app =>
               {
                   app.UseRequestIdentifier(o => o.HeaderName = "X-Unit-ID"); // customizing another option must not affect the default token
                   app.Run(async context =>
                   {
                       if (Interlocked.Decrement(ref pending) == 0) { allArrived.SetResult(); }
                       await allArrived.Task.WaitAsync(TimeSpan.FromSeconds(30)); // ensures that all requests are in flight simultaneously
                       await context.Response.WriteAsync(context.Items[RequestIdentifierMiddleware.HttpContextItemsKey]!.ToString()!);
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
                   app.UseRequestIdentifier();
                   app.Run(context =>
                   {
                       var id = context.Items[RequestIdentifierMiddleware.HttpContextItemsKey]!.ToString()!;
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
            Assert.Equal(failedId, response.Headers.GetValues("X-Request-ID").Single());
        }
    }

    /// <summary>
    /// Adds services to the container.
    /// </summary>
    /// <param name="services">The collection of service descriptors.</param>
    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddFakeHttpContextAccessor(ServiceLifetime.Transient);
    }

    public override void ConfigureApplication(IApplicationBuilder app)
    {
        app.UseRequestIdentifier(o => o.Token = new RequestToken(Generate.RandomString(32, Alphanumeric.PunctuationMarks, Alphanumeric.Numbers)));
    }
}
