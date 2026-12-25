using System;
using System.Buffers;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Cuemon.Extensions.AspNetCore.Http.Headers;
using Codebelt.Extensions.Xunit;
using Codebelt.Extensions.Xunit.Hosting.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using Xunit;

namespace Cuemon.AspNetCore.Http.Headers;
public class CacheableMiddlewareTest : Test
{
    public CacheableMiddlewareTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public async Task InvokeAsync_ShouldUseDefaultCacheControl()
    {
        var utcNow = DateTime.UtcNow;
        var utcExpiresLow = utcNow.AddSeconds(604795);
        var utcExpiresHigh = utcNow.AddSeconds(604805);
        var cacheControlHeaderValue = string.Empty;
        var etagHeaderValue = string.Empty;
        var calculatedExpires = utcNow;
        var expiresAsDateTime = utcNow;

        await WebHostTestFactory.RunAsync(pipelineSetup: app =>
        {
            app.UseCacheControl();

            app.Use(async (context, next) =>
            {
                await context.Response.WriteAsync("This is a test.");
                await next();
            });
            app.Run(context =>
            {
                cacheControlHeaderValue = context.Response.Headers[HeaderNames.CacheControl];
                var expiresHeaderValue = context.Response.Headers[HeaderNames.Expires];
                etagHeaderValue = context.Response.Headers[HeaderNames.ETag];

                expiresAsDateTime = DateTime.ParseExact(expiresHeaderValue, "R", null, DateTimeStyles.None);
                calculatedExpires = utcNow.AddSeconds(604800);

                TestOutput.WriteLine(cacheControlHeaderValue);
                TestOutput.WriteLine(expiresHeaderValue);
                TestOutput.WriteLine(calculatedExpires.ToString("R"));

                return Task.CompletedTask;
            });
        });

        Assert.Equal("no-transform, public, must-revalidate, max-age=604800", cacheControlHeaderValue);

        Assert.InRange(expiresAsDateTime, utcExpiresLow, utcExpiresHigh); // ideally equal - but DateTime.UtcNow can have a small skew
        Assert.InRange(calculatedExpires, utcExpiresLow, utcExpiresHigh); // ideally equal - but DateTime.UtcNow can have a small skew

        Assert.Null(etagHeaderValue);
    }

    [Fact]
    public async Task InvokeAsync_ShouldUseDefaultCacheControl_WithoutExpires()
    {
        var cacheControlHeaderValue = string.Empty;
        var expiresHeaderValue = string.Empty;
        var etagHeaderValue = string.Empty;

        await WebHostTestFactory.RunAsync(pipelineSetup: app =>
        {
            app.UseCacheControl(o => o.Expires = null);

            app.Use(async (context, next) =>
            {
                await context.Response.WriteAsync("This is a test.");
                await next();
            });
            app.Run(context =>
            {
                cacheControlHeaderValue = context.Response.Headers[HeaderNames.CacheControl];
                expiresHeaderValue = context.Response.Headers[HeaderNames.Expires];
                etagHeaderValue = context.Response.Headers[HeaderNames.ETag];

                TestOutput.WriteLine(cacheControlHeaderValue);

                return Task.CompletedTask;
            });
        });

        Assert.Equal("no-transform, public, must-revalidate, max-age=604800", cacheControlHeaderValue);

        Assert.Null(expiresHeaderValue);

        Assert.Null(etagHeaderValue);
    }

    [Fact]
    public async Task InvokeAsync_ShouldUseDefaultCacheControl_WithoutCacheControl()
    {
        var utcNow = DateTime.UtcNow;
        var utcExpiresLow = utcNow.AddSeconds(604795);
        var utcExpiresHigh = utcNow.AddSeconds(604805);
        var cacheControlHeaderValue = string.Empty;
        var etagHeaderValue = string.Empty;
        var expiresAsDateTime = utcNow;

        await WebHostTestFactory.RunAsync(pipelineSetup: app =>
        {
            app.UseCacheControl(o => o.CacheControl = null);

            app.Use(async (context, next) =>
            {
                await context.Response.WriteAsync("This is a test.");
                await next();
            });
            app.Run(context =>
            {
                cacheControlHeaderValue = context.Response.Headers[HeaderNames.CacheControl];
                var expiresHeaderValue = context.Response.Headers[HeaderNames.Expires];
                etagHeaderValue = context.Response.Headers[HeaderNames.ETag];

                expiresAsDateTime = DateTime.ParseExact(expiresHeaderValue, "R", null, DateTimeStyles.None);

                TestOutput.WriteLine(expiresHeaderValue);

                return Task.CompletedTask;
            });
        });

        Assert.Null(cacheControlHeaderValue);

        Assert.InRange(expiresAsDateTime, utcExpiresLow, utcExpiresHigh); // ideally equal - but DateTime.UtcNow can have a small skew

        Assert.Null(etagHeaderValue);
    }

    [Fact]
    public async Task InvokeAsync_ShouldUseDefaultCacheControl_WithEtagValidator()
    {
        var utcNow = DateTime.UtcNow;
        var utcExpiresLow = utcNow.AddSeconds(604795);
        var utcExpiresHigh = utcNow.AddSeconds(604805);

        using (var middleware = WebHostTestFactory.Create(pipelineSetup: app =>
        {
            app.UseCacheControl(o => o.Validators.Add(new EntityTagCacheableValidator()));
            app.Run(async context => // simulate route to something writing to the body
            {
                await context.Response.WriteAsync("This is a test.");
            });
        }))
        {
            var context = middleware.Host.Services.GetRequiredService<IHttpContextAccessor>().HttpContext;
            var pipeline = middleware.Application.Build();

            await pipeline(context);

            var cacheControlHeaderValue = context.Response.Headers[HeaderNames.CacheControl];
            var expiresHeaderValue = context.Response.Headers[HeaderNames.Expires];
            var etagHeaderValue = context.Response.Headers[HeaderNames.ETag];

            var expiresAsDateTime = DateTime.ParseExact(expiresHeaderValue, "R", null, DateTimeStyles.None);
            var calculatedExpires = utcNow.AddSeconds(604800);

            TestOutput.WriteLine(cacheControlHeaderValue);
            TestOutput.WriteLine(expiresHeaderValue);
            TestOutput.WriteLine(calculatedExpires.ToString("R"));
            TestOutput.WriteLine(etagHeaderValue);

            Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
            Assert.Equal("no-transform, public, must-revalidate, max-age=604800", cacheControlHeaderValue);
            Assert.Equal("\"88b96039b6d7d57e7c7f30f4198882d5\"", etagHeaderValue);
            Assert.InRange(expiresAsDateTime, utcExpiresLow, utcExpiresHigh); // ideally equal - but DateTime.UtcNow can have a small skew
            Assert.InRange(calculatedExpires, utcExpiresLow, utcExpiresHigh); // ideally equal - but DateTime.UtcNow can have a small skew
        }
    }

    [Fact]
    public async Task InvokeAsync_ShouldUseDefaultCacheControl_WithEtagValidator_Expect_304()
    {
        var utcNow = DateTime.UtcNow;
        var utcExpiresLow = utcNow.AddSeconds(604795);
        var utcExpiresHigh = utcNow.AddSeconds(604805);

        using (var middleware = WebHostTestFactory.Create(pipelineSetup: app =>
        {
            app.UseCacheControl(o => o.Validators.Add(new EntityTagCacheableValidator()));
            app.Run(async context => // simulate route to something writing to the body
            {
                context.Request.Headers.Add(HeaderNames.IfNoneMatch, "\"88b96039b6d7d57e7c7f30f4198882d5\"");
                await context.Response.WriteAsync("This is a test.");
            });
        }))
        {
            var context = middleware.Host.Services.GetRequiredService<IHttpContextAccessor>().HttpContext;
            var pipeline = middleware.Application.Build();

            await pipeline(context);

            var cacheControlHeaderValue = context.Response.Headers[HeaderNames.CacheControl];
            var expiresHeaderValue = context.Response.Headers[HeaderNames.Expires];
            var etagHeaderValue = context.Response.Headers[HeaderNames.ETag];

            var expiresAsDateTime = DateTime.ParseExact(expiresHeaderValue, "R", null, DateTimeStyles.None);
            var calculatedExpires = utcNow.AddSeconds(604800);

            TestOutput.WriteLine(cacheControlHeaderValue);
            TestOutput.WriteLine(expiresHeaderValue);
            TestOutput.WriteLine(calculatedExpires.ToString("R"));
            TestOutput.WriteLine(etagHeaderValue);

            Assert.Equal(StatusCodes.Status304NotModified, context.Response.StatusCode);
            Assert.Equal("no-transform, public, must-revalidate, max-age=604800", cacheControlHeaderValue);
            Assert.Equal("\"88b96039b6d7d57e7c7f30f4198882d5\"", etagHeaderValue);
            Assert.InRange(expiresAsDateTime, utcExpiresLow, utcExpiresHigh); // ideally equal - but DateTime.UtcNow can have a small skew
            Assert.InRange(calculatedExpires, utcExpiresLow, utcExpiresHigh); // ideally equal - but DateTime.UtcNow can have a small skew
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task InvokeAsync_ShouldDeliverBody_WithAndWithoutValidators(bool useValidators)
    {
        using (var filter = WebHostTestFactory.Create(pipelineSetup: app =>
               {
                   app.UseCacheControl(o =>
                   {
                       o.Validators.Clear();
                       if (useValidators) { o.Validators.Add(new EntityTagCacheableValidator()); }
                   });
                   app.Run(async context =>
                   {
                       await context.Response.Body.WriteAsync(Encoding.UTF8.GetBytes("This is "));
                       context.Response.BodyWriter.Write(Encoding.UTF8.GetBytes("a test.")); // not flushed on purpose
                   });
               }))
        {
            var response = await filter.Host.GetTestClient().GetAsync("/");

            Assert.Equal("This is a test.", await response.Content.ReadAsStringAsync());
            Assert.Equal(useValidators, response.Headers.ETag != null);
        }
    }

    [Fact]
    public async Task InvokeAsync_ShouldLeaveResponseToExceptionHandler_WhenPipelineFails()
    {
        using (var filter = WebHostTestFactory.Create(services => services.AddRouting(), app =>
               {
                   app.UseExceptionHandler(builder => builder.Run(context => context.Response.WriteAsync("Handled.")));
                   app.UseCacheControl();
                   app.Run(async context =>
                   {
                       await context.Response.WriteAsync("Partial.");
                       throw new InvalidOperationException();
                   });
               }))
        {
            var response = await filter.Host.GetTestClient().GetAsync("/");

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            Assert.Equal("Handled.", await response.Content.ReadAsStringAsync());
        }
    }

    [Theory]
    [InlineData("success", "Body.")]
    [InlineData("304", "")]
    [InlineData("exception", "")]
    [InlineData("cancellation", "")]
    [InlineData("validator", "")]
    public async Task InvokeAsync_ShouldRestoreResponseBody_ForEveryOutcome(string outcome, string expectedBody)
    {
        var context = CreateContext(out var destination);
        var feature = context.Features.Get<IHttpResponseBodyFeature>();
        Exception failure = outcome == "cancellation" ? new OperationCanceledException() : new InvalidOperationException();
        var sut = new CacheableMiddleware(async c =>
        {
            await c.Response.WriteAsync("Body.");
            if (outcome == "304") { c.Response.StatusCode = StatusCodes.Status304NotModified; }
            if (outcome is "exception" or "cancellation") { throw failure; }
        }, o =>
        {
            if (outcome == "validator") { o.Validators.Add(new FakeValidator((_, _) => throw failure)); }
        });

        var actual = await Record.ExceptionAsync(() => sut.InvokeAsync(context));

        Assert.Same(outcome is "success" or "304" ? null : failure, actual);
        Assert.Same(feature, context.Features.Get<IHttpResponseBodyFeature>());
        Assert.Equal(expectedBody, Encoding.UTF8.GetString(destination.ToArray()));

        await context.Response.WriteAsync("After.");

        Assert.Equal(expectedBody + "After.", Encoding.UTF8.GetString(destination.ToArray()));
    }

    [Fact]
    public async Task InvokeAsync_ShouldPreserveOriginalException_WhenRequestIsAbortedWithUnflushedContent()
    {
        var context = CreateContext(out var destination);
        var failure = new InvalidOperationException();
        context.RequestAborted = new CancellationToken(true);
        var sut = new CacheableMiddleware(c =>
        {
            c.Response.BodyWriter.Write(Encoding.UTF8.GetBytes("Partial."));
            throw failure;
        }, _ => { });

        Assert.Same(failure, await Record.ExceptionAsync(() => sut.InvokeAsync(context)));
        Assert.Equal(0, destination.Length);
    }

    [Fact]
    public async Task InvokeAsync_ShouldKeepResponseBodyIntercepted_WhileValidatorsAreProcessed()
    {
        var context = CreateContext(out var destination);
        var lengthDuringValidation = -1L;
        var sut = new CacheableMiddleware(c => c.Response.WriteAsync("Body."), o => o.Validators.Add(new FakeValidator(async (c, bodyStream) =>
        {
            Assert.Same(bodyStream, c.Response.Body);
            bodyStream.Seek(0, SeekOrigin.End); // leaves the position at the end on purpose
            await c.Response.Body.WriteAsync(Encoding.UTF8.GetBytes("Appended."));
            lengthDuringValidation = destination.Length;
        })));

        await sut.InvokeAsync(context);

        Assert.Equal(0, lengthDuringValidation);
        Assert.Equal("Body.Appended.", Encoding.UTF8.GetString(destination.ToArray()));
    }

    [Fact]
    public async Task InvokeAsync_ShouldAppendBody_WhenResponseHasStarted()
    {
        using (var filter = WebHostTestFactory.Create(pipelineSetup: app =>
               {
                   app.Use(async (context, next) =>
                   {
                       await context.Response.WriteAsync("Before.");
                       await next();
                       Assert.True(context.Response.HasStarted);
                       await context.Response.WriteAsync("After.");
                   });
                   app.UseCacheControl(o =>
                   {
                       o.CacheControl = null; // headers are read-only once the response has started
                       o.Expires = null;
                   });
                   app.Run(context => context.Response.WriteAsync("Body."));
               }))
        {
            var response = await filter.Host.GetTestClient().GetAsync("/");

            Assert.Equal("Before.Body.After.", await response.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task InvokeAsync_ShouldDeliverBody_WhenPipelineCompletesResponse()
    {
        var context = CreateContext(out var destination);
        var sut = new CacheableMiddleware(async c =>
        {
            c.Response.BodyWriter.Write(Encoding.UTF8.GetBytes("Body."));
            await c.Response.CompleteAsync();
        }, _ => { });

        await sut.InvokeAsync(context);

        Assert.Equal("Body.", Encoding.UTF8.GetString(destination.ToArray()));
    }

    private static DefaultHttpContext CreateContext(out MemoryStream destination)
    {
        destination = new MemoryStream();
        var context = new DefaultHttpContext { RequestServices = new ServiceCollection().BuildServiceProvider() };
        context.Response.Body = destination;
        return context;
    }

    private sealed class FakeValidator : ICacheableValidator
    {
        private readonly Func<HttpContext, Stream, Task> _process;

        public FakeValidator(Func<HttpContext, Stream, Task> process)
        {
            _process = process;
        }

        public Task ProcessAsync(HttpContext context, Stream bodyStream)
        {
            return _process(context, bodyStream);
        }
    }
}
