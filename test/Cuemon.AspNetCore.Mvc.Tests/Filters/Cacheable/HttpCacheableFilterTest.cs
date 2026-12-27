using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit;
using Codebelt.Extensions.Xunit.Hosting.AspNetCore;
using Cuemon.AspNetCore.Http;
using Cuemon.AspNetCore.Mvc.Assets;
using Cuemon.Data.Integrity;
using Cuemon.Extensions.AspNetCore.Mvc.Filters;
using Cuemon.Extensions.AspNetCore.Mvc.Filters.Cacheable;
using Cuemon.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Xunit;

namespace Cuemon.AspNetCore.Mvc.Filters.Cacheable;
public class HttpCacheableFilterTest : Test
{
    public HttpCacheableFilterTest(ITestOutputHelper output) : base(output)
    {
    }

    [Theory]
    [InlineData("/fake/getCacheByEtag")]
    [InlineData("/fake/it")]
    public async Task GetEtag_ShouldReturnOkWithEtagAndSubsequentlyNotModified(string relativeEndpoint)
    {
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddControllers(o => { o.Filters.AddHttpCacheable(); }).AddApplicationPart(typeof(FakeController).Assembly).AddHttpCacheableOptions(o =>
            {
                o.Filters.AddEntityTagHeader(io => io.UseEntityTagResponseParser = true);
            });
        }, app =>
               {
                   app.UseRouting();
                   app.UseEndpoints(routes => { routes.MapControllers(); });
               }))
        {
            var client = filter.Host.GetTestClient();
            var result = await client.GetAsync(relativeEndpoint);
            var etag = result.Headers.ETag.ToString();

            Assert.Equal(StatusCodes.Status200OK, (int)result.StatusCode);
            TestOutput.WriteLine(etag);

            client.DefaultRequestHeaders.Add(HeaderNames.IfNoneMatch, etag);

            result = await client.GetAsync(relativeEndpoint);
            Assert.Equal(StatusCodes.Status304NotModified, (int)result.StatusCode);
        }
    }

    [Fact]
    public async Task GetLastModified_ShouldReturnOkWithLastModifiedAndSubsequentlyNotModified()
    {
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddControllers(o => { o.Filters.AddHttpCacheable(); }).AddApplicationPart(typeof(FakeController).Assembly).AddHttpCacheableOptions(o =>
            {
                o.Filters.AddLastModifiedHeader();
            });
        }, app =>
               {
                   app.UseRouting();
                   app.UseEndpoints(routes => { routes.MapControllers(); });
               }))
        {
            var client = filter.Host.GetTestClient();
            var result = await client.GetAsync("/fake/getCacheByLastModified");
            var lastModified = result.Content.Headers.LastModified.Value;

            Assert.Equal(StatusCodes.Status200OK, (int)result.StatusCode);
            TestOutput.WriteLine(lastModified.ToString("O"));

            client.DefaultRequestHeaders.Add(HeaderNames.IfModifiedSince, lastModified.ToString("R"));

            result = await client.GetAsync("/fake/getCacheByLastModified");
            Assert.Equal(StatusCodes.Status304NotModified, (int)result.StatusCode);
        }
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldLeaveResponseToExceptionHandler_WhenResultFails()
    {
        var tracker = new ResultExecutionTracker();
        using (var filter = CreateHost(tracker))
        {
            var result = await filter.Host.GetTestClient().GetAsync("/result/failing");

            Assert.Equal(StatusCodes.Status500InternalServerError, (int)result.StatusCode);
            Assert.Equal("Handled.", await result.Content.ReadAsStringAsync());
            Assert.True(result.Headers.CacheControl.NoStore);
            Assert.Null(result.Headers.CacheControl.MaxAge);
            Assert.Equal(1, tracker.Executions);
        }
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldLeaveResponseToExceptionHandlerAndExecuteOnce_WhenResultFailsBeforeWriting()
    {
        var tracker = new ResultExecutionTracker();
        using (var filter = CreateHost(tracker))
        {
            var result = await filter.Host.GetTestClient().GetAsync("/result/failing-before-write");

            Assert.Equal(StatusCodes.Status500InternalServerError, (int)result.StatusCode);
            Assert.Equal("Handled.", await result.Content.ReadAsStringAsync());
            Assert.True(result.Headers.CacheControl.NoStore);
            Assert.Null(result.Headers.CacheControl.MaxAge);
            Assert.Equal(1, tracker.Executions);
        }
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldOnlyExecuteResultOnce_WhenBodyIsEmpty()
    {
        var tracker = new ResultExecutionTracker();
        using (var filter = CreateHost(tracker))
        {
            var result = await filter.Host.GetTestClient().GetAsync("/result/empty");

            Assert.Equal(StatusCodes.Status200OK, (int)result.StatusCode);
            Assert.Single(result.Headers.GetValues("X-Executed"));
            Assert.NotNull(result.Headers.ETag);
            Assert.NotNull(result.Headers.CacheControl);
            Assert.Equal(1, tracker.Executions);
        }
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldAddCacheControl_WhenEntityTagIsParsedFromBody()
    {
        var tracker = new ResultExecutionTracker();
        using (var filter = CreateHost(tracker))
        {
            var result = await filter.Host.GetTestClient().GetAsync("/result/content");

            Assert.Equal("Unit Test", await result.Content.ReadAsStringAsync());
            Assert.NotNull(result.Headers.ETag);
            Assert.NotNull(result.Headers.CacheControl);
            Assert.Equal(1, tracker.Executions);
        }
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldExecuteOnceOnNormalResult_WithDefaultCacheableOptions()
    {
        var tracker = new ResultExecutionTracker();
        using (var filter = CreateHost(tracker, configureCacheable: _ => { }))
        {
            var result = await filter.Host.GetTestClient().GetAsync("/result/content");

            Assert.Equal(StatusCodes.Status200OK, (int)result.StatusCode);
            Assert.Equal("Unit Test", await result.Content.ReadAsStringAsync());
            Assert.Null(result.Headers.ETag);
            Assert.NotNull(result.Headers.CacheControl);
            Assert.Equal(1, tracker.Executions);
        }
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldOmitCacheControl_WhenCacheControlIsNull()
    {
        var tracker = new ResultExecutionTracker();
        using (var filter = CreateHost(tracker, configureCacheable: o =>
        {
            o.CacheControl = null;
            o.Filters.AddEntityTagHeader(io => io.UseEntityTagResponseParser = true);
        }))
        {
            var result = await filter.Host.GetTestClient().GetAsync("/result/content");

            Assert.Equal(StatusCodes.Status200OK, (int)result.StatusCode);
            Assert.Equal("Unit Test", await result.Content.ReadAsStringAsync());
            Assert.NotNull(result.Headers.ETag);
            Assert.Null(result.Headers.CacheControl);
            Assert.Equal(1, tracker.Executions);
        }
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldExecuteOnceOnMissAndZeroTimesOnHit_WhenUsingEntityTagProvider()
    {
        var tracker = new ResultExecutionTracker();
        using (var filter = CreateHost(tracker))
        {
            var client = filter.Host.GetTestClient();
            var miss = await client.GetAsync("/result/etag-provider");

            Assert.Equal(StatusCodes.Status200OK, (int)miss.StatusCode);
            Assert.Equal("Unit Test", await miss.Content.ReadAsStringAsync());
            Assert.NotNull(miss.Headers.ETag);
            Assert.NotNull(miss.Headers.CacheControl);
            Assert.Equal(1, tracker.Executions);

            tracker.Reset();
            client.DefaultRequestHeaders.Add(HeaderNames.IfNoneMatch, miss.Headers.ETag.ToString());

            var hit = await client.GetAsync("/result/etag-provider");

            Assert.Equal(StatusCodes.Status304NotModified, (int)hit.StatusCode);
            Assert.Equal(string.Empty, await hit.Content.ReadAsStringAsync());
            Assert.Equal(miss.Headers.ETag.ToString(), hit.Headers.ETag.ToString());
            Assert.NotNull(hit.Headers.CacheControl);
            Assert.Equal(0, tracker.Executions);
        }
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldExecuteOnceOnMissAndZeroTimesOnHit_WhenUsingLastModifiedFilter()
    {
        var tracker = new ResultExecutionTracker();
        using (var filter = CreateHost(tracker, configureCacheable: o => o.Filters.AddLastModifiedHeader()))
        {
            var client = filter.Host.GetTestClient();
            var miss = await client.GetAsync("/result/last-modified");

            Assert.Equal(StatusCodes.Status200OK, (int)miss.StatusCode);
            Assert.Equal("Unit Test", await miss.Content.ReadAsStringAsync());
            Assert.NotNull(miss.Content.Headers.LastModified);
            Assert.NotNull(miss.Headers.CacheControl);
            Assert.Equal(1, tracker.Executions);

            tracker.Reset();
            client.DefaultRequestHeaders.Add(HeaderNames.IfModifiedSince, miss.Content.Headers.LastModified.Value.ToString("R"));

            var hit = await client.GetAsync("/result/last-modified");

            Assert.Equal(StatusCodes.Status304NotModified, (int)hit.StatusCode);
            Assert.Equal(string.Empty, await hit.Content.ReadAsStringAsync());
            Assert.NotNull(hit.Content.Headers.LastModified);
            Assert.NotNull(hit.Headers.CacheControl);
            Assert.Equal(0, tracker.Executions);
        }
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldExecuteOnceAndSuppressBodyOnHit_WhenUsingEntityTagResponseParser()
    {
        var tracker = new ResultExecutionTracker();
        using (var filter = CreateHost(tracker))
        {
            var client = filter.Host.GetTestClient();
            var miss = await client.GetAsync("/result/content");
            var etag = miss.Headers.ETag.ToString();

            Assert.Equal(StatusCodes.Status200OK, (int)miss.StatusCode);
            Assert.Equal("Unit Test", await miss.Content.ReadAsStringAsync());
            Assert.Equal(1, tracker.Executions);

            tracker.Reset();
            client.DefaultRequestHeaders.Add(HeaderNames.IfNoneMatch, etag);

            var hit = await client.GetAsync("/result/content");

            Assert.Equal(StatusCodes.Status304NotModified, (int)hit.StatusCode);
            Assert.Equal(string.Empty, await hit.Content.ReadAsStringAsync());
            Assert.Equal(etag, hit.Headers.ETag.ToString());
            Assert.NotNull(hit.Headers.CacheControl);
            Assert.Equal(1, tracker.Executions);
        }
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldPreserve304AndEmitEntityTag_WhenLastModifiedHitsWithResponseParser()
    {
        var tracker = new ResultExecutionTracker();
        using (var filter = CreateHost(tracker, configureCacheable: o =>
        {
            o.Filters.AddLastModifiedHeader();
            o.Filters.AddEntityTagHeader(io => io.UseEntityTagResponseParser = true);
        }))
        {
            var client = filter.Host.GetTestClient();
            var miss = await client.GetAsync("/result/last-modified");
            var lastModified = miss.Content.Headers.LastModified.Value;
            var etag = miss.Headers.ETag.ToString();

            Assert.Equal(StatusCodes.Status200OK, (int)miss.StatusCode);
            Assert.Equal("Unit Test", await miss.Content.ReadAsStringAsync());
            Assert.Equal(1, tracker.Executions);

            tracker.Reset();
            client.DefaultRequestHeaders.Add(HeaderNames.IfModifiedSince, lastModified.ToString("R"));

            var hit = await client.GetAsync("/result/last-modified");

            Assert.Equal(StatusCodes.Status304NotModified, (int)hit.StatusCode);
            Assert.Equal(string.Empty, await hit.Content.ReadAsStringAsync());
            Assert.Equal(etag, hit.Headers.ETag.ToString());
            Assert.NotNull(hit.Content.Headers.LastModified);
            Assert.NotNull(hit.Headers.CacheControl);
            Assert.Equal(1, tracker.Executions);
        }
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldSupportHeadRequestsWithMatchingEntityTag()
    {
        var tracker = new ResultExecutionTracker();
        using (var filter = CreateHost(tracker))
        {
            var client = filter.Host.GetTestClient();
            var getResponse = await client.GetAsync("/result/content");
            var expectedEtag = getResponse.Headers.ETag.ToString();

            tracker.Reset();
            using (var headRequest = new HttpRequestMessage(HttpMethod.Head, "/result/content"))
            {
                var headResponse = await client.SendAsync(headRequest);

                Assert.Equal(StatusCodes.Status200OK, (int)headResponse.StatusCode);
                Assert.Equal(expectedEtag, headResponse.Headers.ETag.ToString());
                Assert.Equal(string.Empty, await headResponse.Content.ReadAsStringAsync());
                Assert.Equal(1, tracker.Executions);
            }

            tracker.Reset();
            using (var conditionalHead = new HttpRequestMessage(HttpMethod.Head, "/result/content"))
            {
                conditionalHead.Headers.Add(HeaderNames.IfNoneMatch, expectedEtag);
                var headNotModified = await client.SendAsync(conditionalHead);

                Assert.Equal(StatusCodes.Status304NotModified, (int)headNotModified.StatusCode);
                Assert.Equal(expectedEtag, headNotModified.Headers.ETag.ToString());
                Assert.Equal(1, tracker.Executions);
            }
        }
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldExecuteOnceWithoutBuffering_WhenRequestMethodIsPost()
    {
        var tracker = new ResultExecutionTracker();
        var parserCalls = 0;
        using (var filter = CreateHost(tracker, configureCacheable: o =>
        {
            o.Filters.AddEntityTagHeader(io =>
            {
                io.UseEntityTagResponseParser = true;
                io.EntityTagResponseParser = (_, _, _) => parserCalls++;
            });
        }))
        {
            var result = await filter.Host.GetTestClient().PostAsync("/result/post", null);

            Assert.Equal(StatusCodes.Status200OK, (int)result.StatusCode);
            Assert.Equal("Posted", await result.Content.ReadAsStringAsync());
            Assert.Null(result.Headers.ETag);
            Assert.Equal(0, parserCalls);
            Assert.Equal(1, tracker.Executions);
        }
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldPreserveBodyAndSkipBuffering_WhenStatusCodeResultIsNotFound()
    {
        var tracker = new ResultExecutionTracker();
        var parserCalls = 0;
        using (var filter = CreateHost(tracker, configureCacheable: o =>
        {
            o.Filters.AddEntityTagHeader(io =>
            {
                io.UseEntityTagResponseParser = true;
                io.EntityTagResponseParser = (_, _, _) => parserCalls++;
            });
        }))
        {
            var result = await filter.Host.GetTestClient().GetAsync("/result/not-found");

            Assert.Equal(StatusCodes.Status404NotFound, (int)result.StatusCode);
            Assert.Equal("Missing", await result.Content.ReadAsStringAsync());
            Assert.Null(result.Headers.ETag);
            Assert.Equal(0, parserCalls);
            Assert.Equal(1, tracker.Executions);
        }
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldPreserveBodyAndSkipEntityTag_WhenCustomResultSetsNonSuccessStatusCode()
    {
        var tracker = new ResultExecutionTracker();
        var parserCalls = 0;
        using (var filter = CreateHost(tracker, configureCacheable: o =>
        {
            o.Filters.AddEntityTagHeader(io =>
            {
                io.UseEntityTagResponseParser = true;
                io.EntityTagResponseParser = (_, _, _) => parserCalls++;
            });
        }))
        {
            var result = await filter.Host.GetTestClient().GetAsync("/result/dynamic-not-found");

            Assert.Equal(StatusCodes.Status404NotFound, (int)result.StatusCode);
            Assert.Equal("Dynamic Missing", await result.Content.ReadAsStringAsync());
            Assert.Null(result.Headers.ETag);
            Assert.Equal(0, parserCalls);
            Assert.Equal(1, tracker.Executions);
        }
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldExecuteOnce_WhenResultIsNoContent()
    {
        var tracker = new ResultExecutionTracker();
        using (var filter = CreateHost(tracker))
        {
            var result = await filter.Host.GetTestClient().GetAsync("/result/no-content");

            Assert.Equal(StatusCodes.Status204NoContent, (int)result.StatusCode);
            Assert.Equal(string.Empty, await result.Content.ReadAsStringAsync());
            Assert.Equal(1, tracker.Executions);
        }
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldFlushBodyWriterAndComputeEntityTag_WhenResultWritesToBodyWriter()
    {
        var tracker = new ResultExecutionTracker();
        using (var filter = CreateHost(tracker))
        {
            var client = filter.Host.GetTestClient();
            var miss = await client.GetAsync("/result/body-writer");

            Assert.Equal(StatusCodes.Status200OK, (int)miss.StatusCode);
            Assert.Equal("From BodyWriter", await miss.Content.ReadAsStringAsync());
            Assert.NotNull(miss.Headers.ETag);
            Assert.NotNull(miss.Headers.CacheControl);
            Assert.Equal(1, tracker.Executions);

            tracker.Reset();
            client.DefaultRequestHeaders.Add(HeaderNames.IfNoneMatch, miss.Headers.ETag.ToString());

            var hit = await client.GetAsync("/result/body-writer");

            Assert.Equal(StatusCodes.Status304NotModified, (int)hit.StatusCode);
            Assert.Equal(string.Empty, await hit.Content.ReadAsStringAsync());
            Assert.Equal(1, tracker.Executions);
        }
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldIsolateResponseStartAndEmitEntityTag_WhenResultCallsStartAsync()
    {
        var tracker = new ResultExecutionTracker();
        using (var filter = CreateHost(tracker))
        {
            var result = await filter.Host.GetTestClient().GetAsync("/result/start-async");

            Assert.Equal(StatusCodes.Status200OK, (int)result.StatusCode);
            Assert.Equal("Started", await result.Content.ReadAsStringAsync());
            Assert.NotNull(result.Headers.ETag);
            Assert.NotNull(result.Headers.CacheControl);
            Assert.Equal(1, tracker.Executions);
        }
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldRewindStreamAfterCustomEntityTagResponseParser()
    {
        var tracker = new ResultExecutionTracker();
        using (var filter = CreateHost(tracker, configureCacheable: o =>
        {
            o.Filters.AddEntityTagHeader(io =>
            {
                io.UseEntityTagResponseParser = true;
                io.EntityTagResponseParser = (body, request, response) =>
                {
                    var hash = SHA256.HashData(body);
                    var builder = new ChecksumBuilder(hash, () => HashFactory.CreateFnv128());
                    Decorator.Enclose(response).AddOrUpdateEntityTagHeader(request, builder);
                };
            });
        }))
        {
            var result = await filter.Host.GetTestClient().GetAsync("/result/content");

            Assert.Equal(StatusCodes.Status200OK, (int)result.StatusCode);
            Assert.Equal("Unit Test", await result.Content.ReadAsStringAsync());
            Assert.NotNull(result.Headers.ETag);
            Assert.Equal(1, tracker.Executions);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OnResultExecutionAsync_ShouldPassThroughAndExecuteOnce_WhenResponseHasAlreadyStarted(bool useEntityTagResponseParser)
    {
        var tracker = new ResultExecutionTracker();
        using (var filter = CreateHost(tracker, configureCacheable: o =>
        {
            o.Filters.AddLastModifiedHeader();
            o.Filters.AddEntityTagHeader(io => io.UseEntityTagResponseParser = useEntityTagResponseParser);
        }))
        {
            var result = await filter.Host.GetTestClient().GetAsync("/result/already-started");

            Assert.Equal(StatusCodes.Status200OK, (int)result.StatusCode);
            Assert.Equal("Prefix:Suffix", await result.Content.ReadAsStringAsync());
            Assert.Null(result.Headers.ETag);
            Assert.Null(result.Headers.CacheControl);
            Assert.Equal(1, tracker.Executions);
        }
    }

    [Theory]
    [InlineData("/result/content", "Unit Test")]
    [InlineData("/result/empty", "")]
    public async Task OnResultExecutionAsync_ShouldInvokeOuterAndInnerResultFiltersExactlyOnce(string endpoint, string expectedBody)
    {
        var tracker = new ResultExecutionTracker();
        var outerFilter = new RecordingResultFilter("X-Outer");
        var innerFilter = new RecordingResultFilter("X-Inner");

        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddSingleton(tracker);
            services.AddControllers(o =>
            {
                o.Filters.Add(outerFilter);
                o.Filters.AddHttpCacheable();
                o.Filters.Add(innerFilter);
            }).AddApplicationPart(typeof(ResultController).Assembly).AddHttpCacheableOptions(o =>
            {
                o.Filters.AddEntityTagHeader(io => io.UseEntityTagResponseParser = true);
            });
        }, app =>
        {
            app.UseRouting();
            app.UseEndpoints(routes => { routes.MapControllers(); });
        }))
        {
            var result = await filter.Host.GetTestClient().GetAsync(endpoint);

            Assert.Equal(StatusCodes.Status200OK, (int)result.StatusCode);
            Assert.Equal(expectedBody, await result.Content.ReadAsStringAsync());
            Assert.NotNull(result.Headers.ETag);
            Assert.NotNull(result.Headers.CacheControl);
            Assert.Single(result.Headers.GetValues("X-Outer"));
            Assert.Single(result.Headers.GetValues("X-Inner"));
            Assert.Equal(1, outerFilter.BeforeCount);
            Assert.Equal(1, outerFilter.AfterCount);
            Assert.Equal(1, innerFilter.BeforeCount);
            Assert.Equal(1, innerFilter.AfterCount);
            Assert.Equal(1, tracker.Executions);
        }
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldPreserveHandledExceptionResponse_WhenDownstreamFilterHandlesException()
    {
        var tracker = new ResultExecutionTracker();
        var handlingFilter = new ExceptionHandlingResultFilter();

        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddSingleton(tracker);
            services.AddControllers(o =>
            {
                o.Filters.AddHttpCacheable();
                o.Filters.Add(handlingFilter);
            }).AddApplicationPart(typeof(ResultController).Assembly).AddHttpCacheableOptions(o =>
            {
                o.Filters.AddEntityTagHeader(io => io.UseEntityTagResponseParser = true);
            });
        }, app =>
        {
            app.UseRouting();
            app.UseEndpoints(routes => { routes.MapControllers(); });
        }))
        {
            var result = await filter.Host.GetTestClient().GetAsync("/result/failing-before-write");

            Assert.Equal(StatusCodes.Status400BadRequest, (int)result.StatusCode);
            Assert.Equal("Filter Handled.", await result.Content.ReadAsStringAsync());
            Assert.Null(result.Headers.ETag);
            Assert.Equal(1, tracker.Executions);
        }
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldNotExecuteResultOrSubsequentFilters_WhenCacheableFilterCancelsExecution()
    {
        var tracker = new ResultExecutionTracker();
        var secondFilterCalls = 0;

        using (var filter = CreateHost(tracker, configureCacheable: o =>
        {
            o.Filters.Add(new DelegateCacheableFilter((ctx, _) =>
            {
                ctx.Cancel = true;
                ctx.HttpContext.Response.StatusCode = StatusCodes.Status204NoContent;
                return Task.CompletedTask;
            }));
            o.Filters.Add(new DelegateCacheableFilter((_, _) =>
            {
                secondFilterCalls++;
                return Task.CompletedTask;
            }));
        }))
        {
            var result = await filter.Host.GetTestClient().GetAsync("/result/content");

            Assert.Equal(StatusCodes.Status204NoContent, (int)result.StatusCode);
            Assert.Equal(string.Empty, await result.Content.ReadAsStringAsync());
            Assert.Equal(0, secondFilterCalls);
            Assert.Equal(0, tracker.Executions);
        }
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldNotExecuteResultOrSubsequentFilters_WhenCacheableFilterWritesResponseDirectly()
    {
        var tracker = new ResultExecutionTracker();
        var secondFilterCalls = 0;

        using (var filter = CreateHost(tracker, configureCacheable: o =>
        {
            o.Filters.Add(new DelegateCacheableFilter(async (ctx, _) =>
            {
                await ctx.HttpContext.Response.WriteAsync("Cached.");
            }));
            o.Filters.Add(new DelegateCacheableFilter((_, _) =>
            {
                secondFilterCalls++;
                return Task.CompletedTask;
            }));
        }))
        {
            var result = await filter.Host.GetTestClient().GetAsync("/result/content");

            Assert.Equal(StatusCodes.Status200OK, (int)result.StatusCode);
            Assert.Equal("Cached.", await result.Content.ReadAsStringAsync());
            Assert.Equal(0, secondFilterCalls);
            Assert.Equal(0, tracker.Executions);
        }
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldNotInvokeSubsequentCacheableFilters_WhenFirstFilterObservesUnhandledException()
    {
        var tracker = new ResultExecutionTracker();
        var secondFilterCalls = 0;

        using (var filter = CreateHost(tracker, configureCacheable: o =>
        {
            o.Filters.AddEntityTagHeader(io => io.UseEntityTagResponseParser = true);
            o.Filters.Add(new DelegateCacheableFilter((_, _) =>
            {
                secondFilterCalls++;
                return Task.CompletedTask;
            }));
        }))
        {
            var result = await filter.Host.GetTestClient().GetAsync("/result/failing");

            Assert.Equal(StatusCodes.Status500InternalServerError, (int)result.StatusCode);
            Assert.Equal("Handled.", await result.Content.ReadAsStringAsync());
            Assert.Equal(0, secondFilterCalls);
            Assert.Equal(1, tracker.Executions);
        }
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldExecuteResultZeroTimesAndSkipEntityTag_WhenDownstreamFilterCancels()
    {
        var tracker = new ResultExecutionTracker();
        var parserCalls = 0;

        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddSingleton(tracker);
            services.AddControllers(o =>
            {
                o.Filters.AddHttpCacheable();
                o.Filters.Add(new CancelingResultFilter());
            }).AddApplicationPart(typeof(ResultController).Assembly).AddHttpCacheableOptions(o =>
            {
                o.Filters.AddEntityTagHeader(io =>
                {
                    io.UseEntityTagResponseParser = true;
                    io.EntityTagResponseParser = (_, _, _) => parserCalls++;
                });
            });
        }, app =>
        {
            app.UseRouting();
            app.UseEndpoints(routes => { routes.MapControllers(); });
        }))
        {
            var result = await filter.Host.GetTestClient().GetAsync("/result/content");

            Assert.Equal(StatusCodes.Status200OK, (int)result.StatusCode);
            Assert.Equal(string.Empty, await result.Content.ReadAsStringAsync());
            Assert.Null(result.Headers.ETag);
            Assert.Equal(0, parserCalls);
            Assert.Equal(0, tracker.Executions);
        }
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldInvokeNextOnceEvenWhenNextReturnsNullAndMultipleFiltersInvokeNext()
    {
        var nextCalls = 0;
        var options = new HttpCacheableOptions();
        options.Filters.Add(new DelegateCacheableFilter((_, next) => next()));
        options.Filters.Add(new DelegateCacheableFilter((_, next) => next()));

        var sut = new HttpCacheableFilter(Options.Create(options));
        var actionContext = new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor());
        var context = new ResultExecutingContext(actionContext, new List<IFilterMetadata>(), new EmptyResult(), null);

        await sut.OnResultExecutionAsync(context, () =>
        {
            nextCalls++;
            return Task.FromResult<ResultExecutedContext>(null);
        });

        Assert.Equal(1, nextCalls);
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldSkipFiltersAndExecution_WhenContextIsAlreadyCanceled()
    {
        var nextCalls = 0;
        var filterCalls = 0;
        var options = new HttpCacheableOptions();
        options.Filters.Add(new DelegateCacheableFilter((_, _) =>
        {
            filterCalls++;
            return Task.CompletedTask;
        }));

        var sut = new HttpCacheableFilter(Options.Create(options));
        var actionContext = new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor());
        var context = new ResultExecutingContext(actionContext, new List<IFilterMetadata>(), new EmptyResult(), null)
        {
            Cancel = true
        };

        await sut.OnResultExecutionAsync(context, () =>
        {
            nextCalls++;
            return Task.FromResult(new ResultExecutedContext(actionContext, new List<IFilterMetadata>(), context.Result, null));
        });

        Assert.Equal(0, filterCalls);
        Assert.Equal(0, nextCalls);
        Assert.False(context.HttpContext.Response.Headers.ContainsKey(HeaderNames.CacheControl));
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldRestoreBodyFeatureAndCacheableValue_WhenRequestIsCanceledDuringCopy()
    {
        using (var cts = new CancellationTokenSource())
        {
            var httpContext = new DefaultHttpContext
            {
                RequestAborted = cts.Token
            };
            var responseBody = new MemoryStream();
            httpContext.Request.Method = HttpMethods.Get;
            httpContext.Response.StatusCode = StatusCodes.Status200OK;
            httpContext.Response.Body = responseBody;
            var originalFeature = httpContext.Features.Get<IHttpResponseBodyFeature>();

            var payload = CacheableFactory.CreateHttpLastModified("payload", o => o.TimestampProvider = _ => DateTime.UnixEpoch);
            var objectResult = new ObjectResult(payload);
            var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
            var context = new ResultExecutingContext(actionContext, new List<IFilterMetadata>(), objectResult, null);
            var nextCalls = 0;

            var sut = new HttpEntityTagHeaderFilter(o =>
            {
                o.EntityTagProvider = null;
                o.UseEntityTagResponseParser = true;
            });

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sut.OnResultExecutionAsync(context, async () =>
            {
                nextCalls++;
                await context.HttpContext.Response.WriteAsync("body");
                cts.Cancel();
                return new ResultExecutedContext(actionContext, new List<IFilterMetadata>(), objectResult, null);
            }));

            Assert.Equal(1, nextCalls);
            Assert.Same(originalFeature, httpContext.Features.Get<IHttpResponseBodyFeature>());
            Assert.Same(responseBody, httpContext.Response.Body);
            Assert.Same(payload, objectResult.Value);
            Assert.Equal(0, responseBody.Length);
        }
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldRestoreBodyFeatureAndCacheableValue_WhenEntityTagResponseParserThrows()
    {
        var httpContext = new DefaultHttpContext();
        var responseBody = new MemoryStream();
        httpContext.Request.Method = HttpMethods.Get;
        httpContext.Response.StatusCode = StatusCodes.Status200OK;
        httpContext.Response.Body = responseBody;
        var originalFeature = httpContext.Features.Get<IHttpResponseBodyFeature>();

        var payload = CacheableFactory.CreateHttpLastModified("payload", o => o.TimestampProvider = _ => DateTime.UnixEpoch);
        var objectResult = new ObjectResult(payload);
        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        var context = new ResultExecutingContext(actionContext, new List<IFilterMetadata>(), objectResult, null);

        var sut = new HttpEntityTagHeaderFilter(o =>
        {
            o.EntityTagProvider = null;
            o.UseEntityTagResponseParser = true;
            o.EntityTagResponseParser = (_, _, _) => throw new InvalidOperationException("Parser failure.");
        });

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => sut.OnResultExecutionAsync(context, async () =>
        {
            await context.HttpContext.Response.WriteAsync("body");
            return new ResultExecutedContext(actionContext, new List<IFilterMetadata>(), objectResult, null);
        }));

        Assert.Equal("Parser failure.", exception.Message);
        Assert.Same(originalFeature, httpContext.Features.Get<IHttpResponseBodyFeature>());
        Assert.Same(responseBody, httpContext.Response.Body);
        Assert.Same(payload, objectResult.Value);
        Assert.Equal(0, responseBody.Length);
    }

    [Fact]
    public async Task HttpEntityTagHeaderFilter_ShouldDoNothing_WhenResponseHasAlreadyStartedOrIsNotSuccess()
    {
        var nextCalls = 0;
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Method = HttpMethods.Get;
        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        var context = new ResultExecutingContext(actionContext, new List<IFilterMetadata>(), new ObjectResult("payload"), null);
        var sut = new HttpEntityTagHeaderFilter(o => o.UseEntityTagResponseParser = true);

        await sut.OnResultExecutionAsync(context, () =>
        {
            nextCalls++;
            return Task.FromResult(new ResultExecutedContext(actionContext, new List<IFilterMetadata>(), context.Result, null));
        });

        Assert.Equal(0, nextCalls);
        Assert.False(httpContext.Response.Headers.ContainsKey(HeaderNames.ETag));

        httpContext.Response.StatusCode = StatusCodes.Status200OK;
        httpContext.Features.Set<IHttpResponseFeature>(new StartedHttpResponseFeature());

        await sut.OnResultExecutionAsync(context, () =>
        {
            nextCalls++;
            return Task.FromResult(new ResultExecutedContext(actionContext, new List<IFilterMetadata>(), context.Result, null));
        });

        Assert.Equal(0, nextCalls);
    }

    [Theory]
    [InlineData(false, "no-store")]
    [InlineData(true, "no-store")]
    [InlineData(false, "no-cache")]
    [InlineData(true, "no-cache")]
    [InlineData(false, "public, max-age=60")]
    [InlineData(true, "public, max-age=60")]
    public async Task OnResultExecutionAsync_ShouldPreserveExistingCacheControl_WhenSetByActionOrUpstreamMiddleware(bool useEntityTagResponseParser, string directive)
    {
        var tracker = new ResultExecutionTracker();
        using (var filter = CreateHost(tracker, configureCacheable: o =>
        {
            o.Filters.AddEntityTagHeader(io => io.UseEntityTagResponseParser = useEntityTagResponseParser);
        }))
        {
            var result = await filter.Host.GetTestClient().GetAsync($"/result/cache-control/{Uri.EscapeDataString(directive)}");

            Assert.Equal(StatusCodes.Status200OK, (int)result.StatusCode);
            Assert.Equal("Unit Test", await result.Content.ReadAsStringAsync());
            Assert.Equal(directive, result.Headers.CacheControl.ToString());
            Assert.Equal(1, tracker.Executions);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OnResultExecutionAsync_ShouldPreserveNoStore_WhenResponseCacheAttributeIsApplied(bool useEntityTagResponseParser)
    {
        var tracker = new ResultExecutionTracker();
        using (var filter = CreateHost(tracker, configureCacheable: o =>
        {
            o.Filters.AddEntityTagHeader(io => io.UseEntityTagResponseParser = useEntityTagResponseParser);
        }))
        {
            var result = await filter.Host.GetTestClient().GetAsync("/result/no-store");

            Assert.Equal(StatusCodes.Status200OK, (int)result.StatusCode);
            Assert.Equal("Secret", await result.Content.ReadAsStringAsync());
            Assert.True(result.Headers.CacheControl.NoStore);
            Assert.Null(result.Headers.CacheControl.MaxAge);
            Assert.Equal(1, tracker.Executions);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OnResultExecutionAsync_ShouldAllowDownstreamResultFilterToOverrideCacheControl(bool useEntityTagResponseParser)
    {
        var tracker = new ResultExecutionTracker();
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddSingleton(tracker);
            services.AddControllers(o =>
            {
                o.Filters.AddHttpCacheable();
                o.Filters.Add(new CacheControlOverrideResultFilter("no-store"));
            }).AddApplicationPart(typeof(ResultController).Assembly).AddHttpCacheableOptions(o =>
            {
                o.Filters.AddEntityTagHeader(io => io.UseEntityTagResponseParser = useEntityTagResponseParser);
            });
        }, app =>
        {
            app.UseRouting();
            app.UseEndpoints(routes => { routes.MapControllers(); });
        }))
        {
            var result = await filter.Host.GetTestClient().GetAsync("/result/content");

            Assert.Equal(StatusCodes.Status200OK, (int)result.StatusCode);
            Assert.Equal("Unit Test", await result.Content.ReadAsStringAsync());
            Assert.True(result.Headers.CacheControl.NoStore);
            Assert.Null(result.Headers.CacheControl.MaxAge);
            Assert.Equal(1, tracker.Executions);
        }
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldPreserveBodyAndSkipBuffering_WhenStatusCodeResultIsBadRequest()
    {
        var tracker = new ResultExecutionTracker();
        var parserCalls = 0;
        using (var filter = CreateHost(tracker, configureCacheable: o =>
        {
            o.Filters.AddEntityTagHeader(io =>
            {
                io.UseEntityTagResponseParser = true;
                io.EntityTagResponseParser = (_, _, _) => parserCalls++;
            });
        }))
        {
            var result = await filter.Host.GetTestClient().GetAsync("/result/bad-request");

            Assert.Equal(StatusCodes.Status400BadRequest, (int)result.StatusCode);
            Assert.Equal("Invalid", await result.Content.ReadAsStringAsync());
            Assert.Null(result.Headers.ETag);
            Assert.NotNull(result.Headers.CacheControl);
            Assert.Equal(0, parserCalls);
            Assert.Equal(1, tracker.Executions);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OnResultExecutionAsync_ShouldInvokeDownstreamResultFilterAndRealEmptyResultOnce_WhenResponseHasAlreadyStarted(bool useEntityTagResponseParser)
    {
        var tracker = new ResultExecutionTracker();
        var innerFilter = new PassiveRecordingResultFilter();

        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddSingleton(tracker);
            services.AddControllers(o =>
            {
                o.Filters.AddHttpCacheable();
                o.Filters.Add(innerFilter);
            }).AddApplicationPart(typeof(ResultController).Assembly).AddHttpCacheableOptions(o =>
            {
                o.Filters.AddLastModifiedHeader();
                o.Filters.AddEntityTagHeader(io => io.UseEntityTagResponseParser = useEntityTagResponseParser);
            });
        }, app =>
        {
            app.UseRouting();
            app.UseEndpoints(routes => { routes.MapControllers(); });
        }))
        {
            var result = await filter.Host.GetTestClient().GetAsync("/result/already-started-empty");

            Assert.Equal(StatusCodes.Status200OK, (int)result.StatusCode);
            Assert.Equal("Prefix:", await result.Content.ReadAsStringAsync());
            Assert.Null(result.Headers.ETag);
            Assert.Null(result.Headers.CacheControl);
            Assert.Equal(1, innerFilter.BeforeCount);
            Assert.Equal(1, innerFilter.AfterCount);
            Assert.Equal(1, tracker.Executions);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OnResultExecutionAsync_ShouldNotSuppressFrameworkException_WhenRealMvcResultMutatesStatusOnAlreadyStartedResponse(bool useEntityTagResponseParser)
    {
        var tracker = new ResultExecutionTracker();
        using (var filter = CreateHost(tracker, configureCacheable: o =>
        {
            o.Filters.AddEntityTagHeader(io => io.UseEntityTagResponseParser = useEntityTagResponseParser);
        }))
        {
            await Assert.ThrowsAnyAsync<HttpRequestException>(() => filter.Host.GetTestClient().GetAsync("/result/already-started-status"));
            Assert.Equal(1, tracker.Executions);
        }
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldNotReExecuteOrConcealFailure_WhenDownstreamDelegateThrowsDirectly()
    {
        var nextCalls = 0;
        var secondFilterCalls = 0;
        var expected = new InvalidOperationException("Direct downstream failure.");
        var options = new HttpCacheableOptions();
        options.Filters.Add(new DelegateCacheableFilter(async (_, next) =>
        {
            try
            {
                await next().ConfigureAwait(false);
            }
            catch (InvalidOperationException)
            {
                // attempt to re-invoke nextOnce and then swallow
                await Assert.ThrowsAsync<InvalidOperationException>(() => next());
            }
        }));
        options.Filters.Add(new DelegateCacheableFilter((_, _) =>
        {
            secondFilterCalls++;
            return Task.CompletedTask;
        }));

        var sut = new HttpCacheableFilter(Options.Create(options));
        var actionContext = new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor());
        var context = new ResultExecutingContext(actionContext, new List<IFilterMetadata>(), new EmptyResult(), null);

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => sut.OnResultExecutionAsync(context, () =>
        {
            nextCalls++;
            return Task.FromException<ResultExecutedContext>(expected);
        }));

        Assert.Same(expected, actual);
        Assert.Equal(1, nextCalls);
        Assert.Equal(0, secondFilterCalls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OnResultExecutionAsync_ShouldNotMutateCacheableObjectResult_WhenExecutionIsCanceled(bool cancelAtEntry)
    {
        var nextCalls = 0;
        var payload = "Caller Payload";
        var cacheable = CacheableFactory.CreateHttpLastModified(payload, o => o.TimestampProvider = _ => DateTime.UnixEpoch);
        var objectResult = new ObjectResult(cacheable);
        var options = new HttpCacheableOptions();
        if (!cancelAtEntry)
        {
            options.Filters.Add(new DelegateCacheableFilter((ctx, _) =>
            {
                ctx.Cancel = true;
                return Task.CompletedTask;
            }));
        }

        var sut = new HttpCacheableFilter(Options.Create(options));
        var actionContext = new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor());
        var context = new ResultExecutingContext(actionContext, new List<IFilterMetadata>(), objectResult, null)
        {
            Cancel = cancelAtEntry
        };

        await sut.OnResultExecutionAsync(context, () =>
        {
            nextCalls++;
            return Task.FromResult(new ResultExecutedContext(actionContext, new List<IFilterMetadata>(), objectResult, null));
        });

        Assert.Equal(0, nextCalls);
        Assert.Same(cacheable, objectResult.Value);
        Assert.Same(payload, cacheable.Value);
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldUnwrapCacheableObjectResult_WhenCustomCacheableFilterInvokesNext()
    {
        var tracker = new ResultExecutionTracker();
        var customFilterCalls = 0;

        using (var filter = CreateHost(tracker, configureCacheable: o =>
        {
            o.Filters.Add(new DelegateCacheableFilter(async (_, next) =>
            {
                customFilterCalls++;
                await next().ConfigureAwait(false);
            }));
        }))
        {
            var result = await filter.Host.GetTestClient().GetAsync("/result/etag-provider");

            Assert.Equal(StatusCodes.Status200OK, (int)result.StatusCode);
            Assert.Equal("Unit Test", await result.Content.ReadAsStringAsync());
            Assert.Equal(1, customFilterCalls);
            Assert.Equal(1, tracker.Executions);
        }
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldPreserveCacheableWrapper_WhenDownstreamFilterCancelsAfterNextInvoked()
    {
        var payload = "Unit Test";
        var cacheable = CacheableFactory.CreateHttpLastModified(payload, o => o.TimestampProvider = _ => DateTime.UnixEpoch);
        var objectResult = new ObjectResult(cacheable);
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Method = HttpMethods.Get;
        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        var context = new ResultExecutingContext(actionContext, new List<IFilterMetadata>(), objectResult, null);
        var options = new HttpCacheableOptions();
        options.Filters.Add(new DelegateCacheableFilter((_, next) => next()));
        var sut = new HttpCacheableFilter(Options.Create(options));

        await sut.OnResultExecutionAsync(context, () => Task.FromResult(new ResultExecutedContext(actionContext, new List<IFilterMetadata>(), objectResult, null) { Canceled = true }));

        Assert.Same(cacheable, objectResult.Value);
        Assert.Same(payload, cacheable.Value);
    }

    [Theory]
    [InlineData("GET", StatusCodes.Status200OK, false)]
    [InlineData("GET", StatusCodes.Status200OK, true)]
    [InlineData("GET", StatusCodes.Status202Accepted, false)]
    [InlineData("GET", StatusCodes.Status202Accepted, true)]
    [InlineData("GET", StatusCodes.Status204NoContent, false)]
    [InlineData("GET", StatusCodes.Status204NoContent, true)]
    [InlineData("GET", StatusCodes.Status206PartialContent, false)]
    [InlineData("GET", StatusCodes.Status206PartialContent, true)]
    [InlineData("GET", StatusCodes.Status404NotFound, false)]
    [InlineData("GET", StatusCodes.Status404NotFound, true)]
    [InlineData("HEAD", StatusCodes.Status200OK, false)]
    [InlineData("HEAD", StatusCodes.Status200OK, true)]
    [InlineData("HEAD", StatusCodes.Status202Accepted, false)]
    [InlineData("HEAD", StatusCodes.Status202Accepted, true)]
    [InlineData("HEAD", StatusCodes.Status204NoContent, false)]
    [InlineData("HEAD", StatusCodes.Status204NoContent, true)]
    [InlineData("HEAD", StatusCodes.Status206PartialContent, false)]
    [InlineData("HEAD", StatusCodes.Status206PartialContent, true)]
    [InlineData("HEAD", StatusCodes.Status404NotFound, false)]
    [InlineData("HEAD", StatusCodes.Status404NotFound, true)]
    public async Task OnResultExecutionAsync_ShouldRespectPendingObjectResultStatus_WhenUsingEntityTagProvider(string method, int pendingStatusCode, bool useWildcard)
    {
        var tracker = new ResultExecutionTracker();
        using (var filter = CreateHost(tracker, configureCacheable: o => o.Filters.AddEntityTagHeader()))
        {
            var client = filter.Host.GetTestClient();
            var baseline = await client.GetAsync("/result/etag-provider/200");
            var concreteEtag = baseline.Headers.ETag.ToString();
            Assert.False(string.IsNullOrEmpty(concreteEtag));

            tracker.Reset();
            using (var missRequest = new HttpRequestMessage(new HttpMethod(method), $"/result/etag-provider/{pendingStatusCode}"))
            {
                var miss = await client.SendAsync(missRequest);
                var missBody = await miss.Content.ReadAsStringAsync();

                Assert.Equal(pendingStatusCode, (int)miss.StatusCode);
                Assert.Equal(1, tracker.Executions);
                if (pendingStatusCode == StatusCodes.Status404NotFound)
                {
                    Assert.Null(miss.Headers.ETag);
                }
                else
                {
                    Assert.Equal(concreteEtag, miss.Headers.ETag.ToString());
                }

                if (pendingStatusCode == StatusCodes.Status204NoContent)
                {
                    Assert.Equal(string.Empty, missBody);
                }
                else if (method == HttpMethods.Get)
                {
                    Assert.Equal("Unit Test", missBody);
                }
            }

            tracker.Reset();
            using (var conditionalRequest = new HttpRequestMessage(new HttpMethod(method), $"/result/etag-provider/{pendingStatusCode}"))
            {
                conditionalRequest.Headers.TryAddWithoutValidation(HeaderNames.IfNoneMatch, useWildcard ? "*" : concreteEtag);
                var conditional = await client.SendAsync(conditionalRequest);
                var conditionalBody = await conditional.Content.ReadAsStringAsync();

                if (pendingStatusCode == StatusCodes.Status200OK)
                {
                    Assert.Equal(StatusCodes.Status304NotModified, (int)conditional.StatusCode);
                    Assert.Equal(string.Empty, conditionalBody);
                    Assert.Equal(concreteEtag, conditional.Headers.ETag.ToString());
                    Assert.Equal(0, tracker.Executions);
                }
                else if (pendingStatusCode == StatusCodes.Status404NotFound)
                {
                    Assert.Equal(StatusCodes.Status404NotFound, (int)conditional.StatusCode);
                    Assert.Null(conditional.Headers.ETag);
                    Assert.Equal(1, tracker.Executions);
                    if (method == HttpMethods.Get) { Assert.Equal("Unit Test", conditionalBody); }
                }
                else
                {
                    Assert.Equal(pendingStatusCode, (int)conditional.StatusCode);
                    Assert.Equal(concreteEtag, conditional.Headers.ETag.ToString());
                    Assert.Equal(1, tracker.Executions);
                    if (pendingStatusCode == StatusCodes.Status204NoContent)
                    {
                        Assert.Equal(string.Empty, conditionalBody);
                    }
                    else if (method == HttpMethods.Get)
                    {
                        Assert.Equal("Unit Test", conditionalBody);
                    }
                }
            }
        }
    }

    [Theory]
    [InlineData("GET", StatusCodes.Status200OK)]
    [InlineData("GET", StatusCodes.Status202Accepted)]
    [InlineData("GET", StatusCodes.Status204NoContent)]
    [InlineData("GET", StatusCodes.Status206PartialContent)]
    [InlineData("GET", StatusCodes.Status404NotFound)]
    [InlineData("HEAD", StatusCodes.Status200OK)]
    [InlineData("HEAD", StatusCodes.Status202Accepted)]
    [InlineData("HEAD", StatusCodes.Status204NoContent)]
    [InlineData("HEAD", StatusCodes.Status206PartialContent)]
    [InlineData("HEAD", StatusCodes.Status404NotFound)]
    public async Task OnResultExecutionAsync_ShouldRespectPendingObjectResultStatus_WhenUsingLastModifiedProvider(string method, int pendingStatusCode)
    {
        var tracker = new ResultExecutionTracker();
        using (var filter = CreateHost(tracker, configureCacheable: o => o.Filters.AddLastModifiedHeader()))
        {
            var client = filter.Host.GetTestClient();
            var baseline = await client.GetAsync("/result/last-modified/200");
            var lastModified = baseline.Content.Headers.LastModified.Value;

            tracker.Reset();
            using (var missRequest = new HttpRequestMessage(new HttpMethod(method), $"/result/last-modified/{pendingStatusCode}"))
            {
                var miss = await client.SendAsync(missRequest);
                var missBody = await miss.Content.ReadAsStringAsync();

                Assert.Equal(pendingStatusCode, (int)miss.StatusCode);
                Assert.Equal(1, tracker.Executions);
                if (pendingStatusCode == StatusCodes.Status404NotFound)
                {
                    Assert.Null(miss.Content.Headers.LastModified);
                }
                else
                {
                    Assert.Equal(lastModified, miss.Content.Headers.LastModified);
                }

                if (pendingStatusCode == StatusCodes.Status204NoContent)
                {
                    Assert.Equal(string.Empty, missBody);
                }
                else if (method == HttpMethods.Get)
                {
                    Assert.Equal("Unit Test", missBody);
                }
            }

            tracker.Reset();
            using (var conditionalRequest = new HttpRequestMessage(new HttpMethod(method), $"/result/last-modified/{pendingStatusCode}"))
            {
                conditionalRequest.Headers.TryAddWithoutValidation(HeaderNames.IfModifiedSince, lastModified.ToString("R"));
                var conditional = await client.SendAsync(conditionalRequest);
                var conditionalBody = await conditional.Content.ReadAsStringAsync();

                if (pendingStatusCode == StatusCodes.Status200OK)
                {
                    Assert.Equal(StatusCodes.Status304NotModified, (int)conditional.StatusCode);
                    Assert.Equal(string.Empty, conditionalBody);
                    Assert.Equal(lastModified, conditional.Content.Headers.LastModified);
                    Assert.Equal(0, tracker.Executions);
                }
                else if (pendingStatusCode == StatusCodes.Status404NotFound)
                {
                    Assert.Equal(StatusCodes.Status404NotFound, (int)conditional.StatusCode);
                    Assert.Null(conditional.Content.Headers.LastModified);
                    Assert.Equal(1, tracker.Executions);
                    if (method == HttpMethods.Get) { Assert.Equal("Unit Test", conditionalBody); }
                }
                else
                {
                    Assert.Equal(pendingStatusCode, (int)conditional.StatusCode);
                    Assert.Equal(lastModified, conditional.Content.Headers.LastModified);
                    Assert.Equal(1, tracker.Executions);
                    if (pendingStatusCode == StatusCodes.Status204NoContent)
                    {
                        Assert.Equal(string.Empty, conditionalBody);
                    }
                    else if (method == HttpMethods.Get)
                    {
                        Assert.Equal("Unit Test", conditionalBody);
                    }
                }
            }
        }
    }

    [Theory]
    [InlineData("GET", StatusCodes.Status200OK, false)]
    [InlineData("GET", StatusCodes.Status200OK, true)]
    [InlineData("GET", StatusCodes.Status202Accepted, false)]
    [InlineData("GET", StatusCodes.Status202Accepted, true)]
    [InlineData("GET", StatusCodes.Status204NoContent, false)]
    [InlineData("GET", StatusCodes.Status204NoContent, true)]
    [InlineData("GET", StatusCodes.Status206PartialContent, false)]
    [InlineData("GET", StatusCodes.Status206PartialContent, true)]
    [InlineData("GET", StatusCodes.Status404NotFound, false)]
    [InlineData("GET", StatusCodes.Status404NotFound, true)]
    [InlineData("HEAD", StatusCodes.Status200OK, false)]
    [InlineData("HEAD", StatusCodes.Status200OK, true)]
    [InlineData("HEAD", StatusCodes.Status202Accepted, false)]
    [InlineData("HEAD", StatusCodes.Status202Accepted, true)]
    [InlineData("HEAD", StatusCodes.Status204NoContent, false)]
    [InlineData("HEAD", StatusCodes.Status204NoContent, true)]
    [InlineData("HEAD", StatusCodes.Status206PartialContent, false)]
    [InlineData("HEAD", StatusCodes.Status206PartialContent, true)]
    [InlineData("HEAD", StatusCodes.Status404NotFound, false)]
    [InlineData("HEAD", StatusCodes.Status404NotFound, true)]
    public async Task OnResultExecutionAsync_ShouldRespectPendingObjectResultStatus_WhenUsingEntityTagResponseParser(string method, int pendingStatusCode, bool useWildcard)
    {
        var tracker = new ResultExecutionTracker();
        using (var filter = CreateHost(tracker, configureCacheable: o => o.Filters.AddEntityTagHeader(io => io.UseEntityTagResponseParser = true)))
        {
            var client = filter.Host.GetTestClient();
            var miss = await client.GetAsync($"/result/status/{pendingStatusCode}");
            var expectedEtag = miss.Headers.ETag?.ToString();

            Assert.Equal(pendingStatusCode, (int)miss.StatusCode);
            Assert.Equal(1, tracker.Executions);
            if (pendingStatusCode == StatusCodes.Status404NotFound)
            {
                Assert.Null(expectedEtag);
            }
            else
            {
                Assert.False(string.IsNullOrEmpty(expectedEtag));
            }

            tracker.Reset();
            using (var conditionalRequest = new HttpRequestMessage(new HttpMethod(method), $"/result/status/{pendingStatusCode}"))
            {
                conditionalRequest.Headers.TryAddWithoutValidation(HeaderNames.IfNoneMatch, useWildcard ? "*" : expectedEtag ?? "\"missing\"");
                var conditional = await client.SendAsync(conditionalRequest);
                var conditionalBody = await conditional.Content.ReadAsStringAsync();

                Assert.Equal(1, tracker.Executions);
                if (pendingStatusCode == StatusCodes.Status200OK)
                {
                    Assert.Equal(StatusCodes.Status304NotModified, (int)conditional.StatusCode);
                    Assert.Equal(string.Empty, conditionalBody);
                    Assert.Equal(expectedEtag, conditional.Headers.ETag.ToString());
                }
                else if (pendingStatusCode == StatusCodes.Status404NotFound)
                {
                    Assert.Equal(StatusCodes.Status404NotFound, (int)conditional.StatusCode);
                    Assert.Null(conditional.Headers.ETag);
                    if (method == HttpMethods.Get) { Assert.Equal("Unit Test", conditionalBody); }
                }
                else
                {
                    Assert.Equal(pendingStatusCode, (int)conditional.StatusCode);
                    Assert.Equal(expectedEtag, conditional.Headers.ETag.ToString());
                    if (pendingStatusCode == StatusCodes.Status204NoContent || method == HttpMethods.Head)
                    {
                        Assert.Equal(string.Empty, conditionalBody);
                    }
                    else
                    {
                        Assert.Equal("Unit Test", conditionalBody);
                    }
                }
            }
        }
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldPreserve304AndEmitEntityTag_WhenLastModifiedHitsBeforeEntityTagProvider()
    {
        var tracker = new ResultExecutionTracker();
        using (var filter = CreateHost(tracker, configureCacheable: o =>
        {
            o.Filters.AddLastModifiedHeader();
            o.Filters.AddEntityTagHeader();
        }))
        {
            var client = filter.Host.GetTestClient();
            var miss = await client.GetAsync("/result/cacheable/200");
            var etag = miss.Headers.ETag.ToString();
            var lastModified = miss.Content.Headers.LastModified.Value;

            Assert.Equal(StatusCodes.Status200OK, (int)miss.StatusCode);
            Assert.Equal(1, tracker.Executions);

            tracker.Reset();
            using (var request = new HttpRequestMessage(HttpMethod.Get, "/result/cacheable/200"))
            {
                request.Headers.TryAddWithoutValidation(HeaderNames.IfModifiedSince, lastModified.ToString("R"));
                var hit = await client.SendAsync(request);

                Assert.Equal(StatusCodes.Status304NotModified, (int)hit.StatusCode);
                Assert.Equal(string.Empty, await hit.Content.ReadAsStringAsync());
                Assert.Equal(etag, hit.Headers.ETag.ToString());
                Assert.Equal(lastModified, hit.Content.Headers.LastModified);
                Assert.Equal(0, tracker.Executions);
            }
        }
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldRestoreProjectedStatusCode_WhenEntityTagOrLastModifiedProviderThrows()
    {
        var etagObservedStatus = 0;
        var etagHttpContext = new DefaultHttpContext();
        etagHttpContext.Request.Method = HttpMethods.Get;
        etagHttpContext.Response.StatusCode = StatusCodes.Status200OK;
        var etagResult = new ObjectResult(CacheableFactory.CreateHttpEntityTag("payload", o => o.ChecksumProvider = s => Convertible.GetBytes(Generate.HashCode32(s))))
        {
            StatusCode = StatusCodes.Status202Accepted
        };
        var etagActionContext = new ActionContext(etagHttpContext, new RouteData(), new ActionDescriptor());
        var etagContext = new ResultExecutingContext(etagActionContext, new List<IFilterMetadata>(), etagResult, null);
        var etagFilter = new HttpEntityTagHeaderFilter(o => o.EntityTagProvider = (_, ctx) =>
        {
            etagObservedStatus = ctx.Response.StatusCode;
            throw new InvalidOperationException("ETag provider failure.");
        });

        var etagException = await Assert.ThrowsAsync<InvalidOperationException>(() => etagFilter.OnResultExecutionAsync(etagContext, () => Task.FromResult<ResultExecutedContext>(null)));
        Assert.Equal("ETag provider failure.", etagException.Message);
        Assert.Equal(StatusCodes.Status202Accepted, etagObservedStatus);
        Assert.Equal(StatusCodes.Status200OK, etagHttpContext.Response.StatusCode);

        var lmObservedStatus = 0;
        var lmHttpContext = new DefaultHttpContext();
        lmHttpContext.Request.Method = HttpMethods.Get;
        lmHttpContext.Response.StatusCode = StatusCodes.Status200OK;
        var lmResult = new ObjectResult(CacheableFactory.CreateHttpLastModified("payload", o => o.TimestampProvider = _ => DateTime.UnixEpoch))
        {
            StatusCode = StatusCodes.Status202Accepted
        };
        var lmActionContext = new ActionContext(lmHttpContext, new RouteData(), new ActionDescriptor());
        var lmContext = new ResultExecutingContext(lmActionContext, new List<IFilterMetadata>(), lmResult, null);
        var lmFilter = new HttpLastModifiedHeaderFilter(o => o.LastModifiedProvider = (_, ctx) =>
        {
            lmObservedStatus = ctx.Response.StatusCode;
            throw new InvalidOperationException("Last-Modified provider failure.");
        });

        var lmException = await Assert.ThrowsAsync<InvalidOperationException>(() => lmFilter.OnResultExecutionAsync(lmContext, () => Task.FromResult<ResultExecutedContext>(null)));
        Assert.Equal("Last-Modified provider failure.", lmException.Message);
        Assert.Equal(StatusCodes.Status202Accepted, lmObservedStatus);
        Assert.Equal(StatusCodes.Status200OK, lmHttpContext.Response.StatusCode);
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldNotMaskProviderException_WhenStatusRestorationThrows()
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Method = HttpMethods.Get;
        var feature = new ThrowOnSecondStatusSetHttpResponseFeature();
        httpContext.Features.Set<IHttpResponseFeature>(feature);

        var result = new ObjectResult(CacheableFactory.CreateHttpEntityTag("payload", o => o.ChecksumProvider = s => Convertible.GetBytes(Generate.HashCode32(s))))
        {
            StatusCode = StatusCodes.Status202Accepted
        };
        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        var context = new ResultExecutingContext(actionContext, new List<IFilterMetadata>(), result, null);
        var sut = new HttpEntityTagHeaderFilter(o => o.EntityTagProvider = (_, _) => throw new InvalidOperationException("Original provider failure."));

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => sut.OnResultExecutionAsync(context, () => Task.FromResult<ResultExecutedContext>(null)));

        Assert.Equal("Original provider failure.", actual.Message);
        Assert.Equal(2, feature.SetAttempts);
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldNotMutateStatusCode_WhenProviderStartsResponse()
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Method = HttpMethods.Get;
        var feature = new StartableHttpResponseFeature();
        httpContext.Features.Set<IHttpResponseFeature>(feature);

        var result = new ObjectResult(CacheableFactory.CreateHttpEntityTag("payload", o => o.ChecksumProvider = s => Convertible.GetBytes(Generate.HashCode32(s))))
        {
            StatusCode = StatusCodes.Status202Accepted
        };
        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        var context = new ResultExecutingContext(actionContext, new List<IFilterMetadata>(), result, null);
        var sut = new HttpEntityTagHeaderFilter(o => o.EntityTagProvider = (_, _) => feature.Start());

        await sut.OnResultExecutionAsync(context, () => Task.FromResult<ResultExecutedContext>(null));

        Assert.Equal(StatusCodes.Status202Accepted, feature.StatusCode);
        Assert.Equal(1, feature.SetAttempts);
    }

    [Fact]
    public async Task OnResultExecutionAsync_ShouldPreserveDeliberateProviderStatusChange_WhenPendingStatusIsProjected()
    {
        var etagObservedStatus = 0;
        var etagHttpContext = new DefaultHttpContext();
        etagHttpContext.Request.Method = HttpMethods.Get;
        etagHttpContext.Response.StatusCode = StatusCodes.Status200OK;
        var etagResult = new ObjectResult(CacheableFactory.CreateHttpEntityTag("payload", o => o.ChecksumProvider = s => Convertible.GetBytes(Generate.HashCode32(s))))
        {
            StatusCode = StatusCodes.Status202Accepted
        };
        var etagActionContext = new ActionContext(etagHttpContext, new RouteData(), new ActionDescriptor());
        var etagContext = new ResultExecutingContext(etagActionContext, new List<IFilterMetadata>(), etagResult, null);
        var etagFilter = new HttpEntityTagHeaderFilter(o => o.EntityTagProvider = (_, ctx) =>
        {
            etagObservedStatus = ctx.Response.StatusCode;
            ctx.Response.StatusCode = StatusCodes.Status412PreconditionFailed;
        });

        await etagFilter.OnResultExecutionAsync(etagContext, () => Task.FromResult<ResultExecutedContext>(null));
        Assert.Equal(StatusCodes.Status202Accepted, etagObservedStatus);
        Assert.Equal(StatusCodes.Status412PreconditionFailed, etagHttpContext.Response.StatusCode);

        var lmObservedStatus = 0;
        var lmHttpContext = new DefaultHttpContext();
        lmHttpContext.Request.Method = HttpMethods.Get;
        lmHttpContext.Response.StatusCode = StatusCodes.Status200OK;
        var lmResult = new ObjectResult(CacheableFactory.CreateHttpLastModified("payload", o => o.TimestampProvider = _ => DateTime.UnixEpoch))
        {
            StatusCode = StatusCodes.Status202Accepted
        };
        var lmActionContext = new ActionContext(lmHttpContext, new RouteData(), new ActionDescriptor());
        var lmContext = new ResultExecutingContext(lmActionContext, new List<IFilterMetadata>(), lmResult, null);
        var lmFilter = new HttpLastModifiedHeaderFilter(o => o.LastModifiedProvider = (_, ctx) =>
        {
            lmObservedStatus = ctx.Response.StatusCode;
            ctx.Response.StatusCode = StatusCodes.Status412PreconditionFailed;
        });

        await lmFilter.OnResultExecutionAsync(lmContext, () => Task.FromResult<ResultExecutedContext>(null));
        Assert.Equal(StatusCodes.Status202Accepted, lmObservedStatus);
        Assert.Equal(StatusCodes.Status412PreconditionFailed, lmHttpContext.Response.StatusCode);
    }

    [Fact]
    public async Task HttpLastModifiedHeaderFilter_ShouldDoNothing_WhenResponseHasStartedOrContextIsCanceledOrStatusIsIneligible()
    {
        var providerCalls = 0;
        var sut = new HttpLastModifiedHeaderFilter(o => o.LastModifiedProvider = (_, _) => providerCalls++);
        var payload = CacheableFactory.CreateHttpLastModified("payload", o => o.TimestampProvider = _ => DateTime.UnixEpoch);

        var startedHttpContext = new DefaultHttpContext();
        startedHttpContext.Request.Method = HttpMethods.Get;
        startedHttpContext.Features.Set<IHttpResponseFeature>(new StartedHttpResponseFeature());
        var startedActionContext = new ActionContext(startedHttpContext, new RouteData(), new ActionDescriptor());
        var startedContext = new ResultExecutingContext(startedActionContext, new List<IFilterMetadata>(), new ObjectResult(payload) { StatusCode = StatusCodes.Status200OK }, null);
        await sut.OnResultExecutionAsync(startedContext, () => Task.FromResult<ResultExecutedContext>(null));

        var canceledHttpContext = new DefaultHttpContext();
        canceledHttpContext.Request.Method = HttpMethods.Get;
        var canceledActionContext = new ActionContext(canceledHttpContext, new RouteData(), new ActionDescriptor());
        var canceledContext = new ResultExecutingContext(canceledActionContext, new List<IFilterMetadata>(), new ObjectResult(payload) { StatusCode = StatusCodes.Status200OK }, null)
        {
            Cancel = true
        };
        await sut.OnResultExecutionAsync(canceledContext, () => Task.FromResult<ResultExecutedContext>(null));

        var notFoundHttpContext = new DefaultHttpContext();
        notFoundHttpContext.Request.Method = HttpMethods.Get;
        var notFoundActionContext = new ActionContext(notFoundHttpContext, new RouteData(), new ActionDescriptor());
        var notFoundContext = new ResultExecutingContext(notFoundActionContext, new List<IFilterMetadata>(), new ObjectResult(payload) { StatusCode = StatusCodes.Status404NotFound }, null);
        await sut.OnResultExecutionAsync(notFoundContext, () => Task.FromResult<ResultExecutedContext>(null));

        Assert.Equal(0, providerCalls);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("HEAD")]
    public async Task OnResultExecutionAsync_ShouldEmitLastModifiedAndPreserve304WithoutBody_WhenPendingObjectResultStatusIs304(string method)
    {
        var tracker = new ResultExecutionTracker();
        using (var filter = CreateHost(tracker, configureCacheable: o => o.Filters.AddLastModifiedHeader()))
        {
            var client = filter.Host.GetTestClient();
            var baseline = await client.GetAsync("/result/last-modified/200");
            var expectedLastModified = baseline.Content.Headers.LastModified.Value;

            tracker.Reset();
            using (var request = new HttpRequestMessage(new HttpMethod(method), "/result/last-modified/304"))
            {
                var response = await client.SendAsync(request);
                var body = await response.Content.ReadAsStringAsync();

                Assert.Equal(StatusCodes.Status304NotModified, (int)response.StatusCode);
                Assert.Equal(string.Empty, body);
                Assert.Equal(expectedLastModified, response.Content.Headers.LastModified);
                Assert.Equal(1, tracker.Executions);
            }

            tracker.Reset();
            using (var conditionalRequest = new HttpRequestMessage(new HttpMethod(method), "/result/last-modified/304"))
            {
                conditionalRequest.Headers.TryAddWithoutValidation(HeaderNames.IfModifiedSince, expectedLastModified.ToString("R"));
                var response = await client.SendAsync(conditionalRequest);
                var body = await response.Content.ReadAsStringAsync();

                Assert.Equal(StatusCodes.Status304NotModified, (int)response.StatusCode);
                Assert.Equal(string.Empty, body);
                Assert.Equal(expectedLastModified, response.Content.Headers.LastModified);
                Assert.Equal(1, tracker.Executions);
            }
        }
    }

    [Fact]
    public async Task HttpLastModifiedHeaderFilter_ShouldPreserveHistoricalBehavior_WhenLiveResponseStatusIs304()
    {
        var providerCalls = 0;
        var sut = new HttpLastModifiedHeaderFilter(o => o.LastModifiedProvider = (_, _) => providerCalls++);
        var payload = CacheableFactory.CreateHttpLastModified("payload", o => o.TimestampProvider = _ => DateTime.UnixEpoch);

        var live304WithPending200 = new DefaultHttpContext();
        live304WithPending200.Request.Method = HttpMethods.Get;
        live304WithPending200.Response.StatusCode = StatusCodes.Status304NotModified;
        var ctx1 = new ResultExecutingContext(new ActionContext(live304WithPending200, new RouteData(), new ActionDescriptor()), new List<IFilterMetadata>(), new ObjectResult(payload) { StatusCode = StatusCodes.Status200OK }, null);
        await sut.OnResultExecutionAsync(ctx1, () => Task.FromResult<ResultExecutedContext>(null));

        var live304WithPending304 = new DefaultHttpContext();
        live304WithPending304.Request.Method = HttpMethods.Get;
        live304WithPending304.Response.StatusCode = StatusCodes.Status304NotModified;
        var ctx2 = new ResultExecutingContext(new ActionContext(live304WithPending304, new RouteData(), new ActionDescriptor()), new List<IFilterMetadata>(), new ObjectResult(payload) { StatusCode = StatusCodes.Status304NotModified }, null);
        await sut.OnResultExecutionAsync(ctx2, () => Task.FromResult<ResultExecutedContext>(null));

        Assert.Equal(0, providerCalls);
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("HEAD")]
    public async Task OnResultExecutionAsync_ShouldEmitBothEntityTagAndLastModified_WhenPendingObjectResultStatusIs304(string method)
    {
        var tracker = new ResultExecutionTracker();
        using (var filter = CreateHost(tracker, configureCacheable: o =>
        {
            o.Filters.AddLastModifiedHeader();
            o.Filters.AddEntityTagHeader();
        }))
        {
            var client = filter.Host.GetTestClient();
            var baseline = await client.GetAsync("/result/cacheable/200");
            var expectedEtag = baseline.Headers.ETag.ToString();
            var expectedLastModified = baseline.Content.Headers.LastModified.Value;

            tracker.Reset();
            using (var request = new HttpRequestMessage(new HttpMethod(method), "/result/cacheable/304"))
            {
                var response = await client.SendAsync(request);
                var body = await response.Content.ReadAsStringAsync();

                Assert.Equal(StatusCodes.Status304NotModified, (int)response.StatusCode);
                Assert.Equal(string.Empty, body);
                Assert.Equal(expectedEtag, response.Headers.ETag.ToString());
                Assert.Equal(expectedLastModified, response.Content.Headers.LastModified);
                Assert.Equal(1, tracker.Executions);
            }
        }
    }

    private static IWebHostTest CreateHost(ResultExecutionTracker tracker = null, Action<HttpCacheableOptions> configureCacheable = null)
    {
        return WebHostTestFactory.Create(services =>
        {
            if (tracker != null) { services.AddSingleton(tracker); }
            services.AddControllers(o => { o.Filters.AddHttpCacheable(); }).AddApplicationPart(typeof(FakeController).Assembly).AddHttpCacheableOptions(configureCacheable ?? (o =>
            {
                o.Filters.AddEntityTagHeader(io => io.UseEntityTagResponseParser = true);
            }));
        }, app =>
        {
            app.UseExceptionHandler(builder => builder.Run(context => context.Response.WriteAsync("Handled.")));
            app.UseRouting();
            app.UseEndpoints(routes => { routes.MapControllers(); });
        });
    }

    private sealed class DelegateCacheableFilter : ICacheableAsyncResultFilter
    {
        private readonly Func<ResultExecutingContext, ResultExecutionDelegate, Task> _handler;

        public DelegateCacheableFilter(Func<ResultExecutingContext, ResultExecutionDelegate, Task> handler)
        {
            _handler = handler;
        }

        public Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
        {
            return _handler(context, next);
        }
    }

    private sealed class RecordingResultFilter : IAsyncResultFilter
    {
        private readonly string _headerName;

        public RecordingResultFilter(string headerName)
        {
            _headerName = headerName;
        }

        public int BeforeCount { get; private set; }

        public int AfterCount { get; private set; }

        public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
        {
            BeforeCount++;
            context.HttpContext.Response.Headers.Append(_headerName, "true");
            await next().ConfigureAwait(false);
            AfterCount++;
        }
    }

    private sealed class ExceptionHandlingResultFilter : IAsyncResultFilter
    {
        public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
        {
            var executed = await next().ConfigureAwait(false);
            if (executed.Exception != null)
            {
                executed.ExceptionHandled = true;
                context.HttpContext.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.HttpContext.Response.WriteAsync("Filter Handled.").ConfigureAwait(false);
            }
        }
    }

    private sealed class CancelingResultFilter : IAsyncResultFilter
    {
        public Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
        {
            context.Cancel = true;
            return Task.CompletedTask;
        }
    }

    private sealed class CacheControlOverrideResultFilter : IAsyncResultFilter
    {
        private readonly string _directive;

        public CacheControlOverrideResultFilter(string directive)
        {
            _directive = directive;
        }

        public Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
        {
            context.HttpContext.Response.Headers.CacheControl = _directive;
            return next();
        }
    }

    private sealed class PassiveRecordingResultFilter : IAsyncResultFilter
    {
        public int BeforeCount { get; private set; }

        public int AfterCount { get; private set; }

        public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
        {
            BeforeCount++;
            await next().ConfigureAwait(false);
            AfterCount++;
        }
    }

    private sealed class StartedHttpResponseFeature : IHttpResponseFeature
    {
        public int StatusCode { get; set; } = StatusCodes.Status200OK;

        public string ReasonPhrase { get; set; }

        public IHeaderDictionary Headers { get; set; } = new HeaderDictionary();

        public Stream Body { get; set; } = Stream.Null;

        public bool HasStarted => true;

        public void OnStarting(Func<object, Task> callback, object state)
        {
        }

        public void OnCompleted(Func<object, Task> callback, object state)
        {
        }
    }

    private sealed class ThrowOnSecondStatusSetHttpResponseFeature : IHttpResponseFeature
    {
        private int _statusCode = StatusCodes.Status200OK;

        public int SetAttempts { get; private set; }

        public int StatusCode
        {
            get => _statusCode;
            set
            {
                SetAttempts++;
                if (SetAttempts >= 2)
                {
                    throw new InvalidOperationException("Status restoration failure.");
                }
                _statusCode = value;
            }
        }

        public string ReasonPhrase { get; set; }

        public IHeaderDictionary Headers { get; set; } = new HeaderDictionary();

        public Stream Body { get; set; } = Stream.Null;

        public bool HasStarted => false;

        public void OnStarting(Func<object, Task> callback, object state)
        {
        }

        public void OnCompleted(Func<object, Task> callback, object state)
        {
        }
    }

    private sealed class StartableHttpResponseFeature : IHttpResponseFeature
    {
        private int _statusCode = StatusCodes.Status200OK;
        private bool _hasStarted;

        public int SetAttempts { get; private set; }

        public int StatusCode
        {
            get => _statusCode;
            set
            {
                SetAttempts++;
                if (_hasStarted)
                {
                    throw new InvalidOperationException("Cannot mutate started response.");
                }
                _statusCode = value;
            }
        }

        public string ReasonPhrase { get; set; }

        public IHeaderDictionary Headers { get; set; } = new HeaderDictionary();

        public Stream Body { get; set; } = Stream.Null;

        public bool HasStarted => _hasStarted;

        public void Start()
        {
            _hasStarted = true;
        }

        public void OnStarting(Func<object, Task> callback, object state)
        {
        }

        public void OnCompleted(Func<object, Task> callback, object state)
        {
        }
    }
}
