using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Cuemon.AspNetCore.Diagnostics;
using Cuemon.AspNetCore.Mvc.Assets;
using Cuemon.Diagnostics;
using Cuemon.Extensions;
using Cuemon.Extensions.AspNetCore.Diagnostics;
using Cuemon.Extensions.AspNetCore.Mvc.Filters;
using Codebelt.Extensions.Xunit;
using Codebelt.Extensions.Xunit.Hosting;
using Codebelt.Extensions.Xunit.Hosting.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace Cuemon.AspNetCore.Mvc.Filters.Diagnostics;
public class ServerTimingFilterTest : Test
{
    public ServerTimingFilterTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public async Task OnActionExecutionAsync_ShouldTimeMeasureFakeControllerAndFictiveMeasurements()
    {
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddServerTiming();
            services.AddControllers(o => { o.Filters.AddServerTiming(); }).AddApplicationPart(typeof(FakeController).Assembly);
        }, app =>
               {
                   app.UseRouting();
                   app.Use(async (context, next) =>
                   {
                       var serverTiming = context.RequestServices.GetRequiredService<IServerTiming>();

                       await Task.Delay(22);
                       serverTiming.AddServerTiming("redis", TimeSpan.FromMilliseconds(22), "Redis Cache");

                       await Task.Delay(1700);
                       serverTiming.AddServerTiming("restApi", TimeSpan.FromSeconds(1.7), "Some REST API integration");

                       await next();
                   });
                   app.UseEndpoints(routes => { routes.MapControllers(); });
               }))
        {
            var client = filter.Host.GetTestClient();
            var profiler = await TimeMeasure.WithFuncAsync(client.GetAsync, "/fake/oneSecond");
            var serverTimings = profiler.Result.Headers.GetValues(ServerTiming.HeaderName).ToArray();

            Assert.InRange(profiler.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(5));
            Assert.True(profiler.Result.Headers.Contains("Server-Timing"));
            Assert.Equal("redis", serverTimings[0].Split(';').First());
            Assert.Equal("restApi", serverTimings[1].Split(';').First());
            Assert.Equal("sapIntegration", serverTimings[2].Split(';').First());

            TestOutput.WriteLine(serverTimings.ToDelimitedString());
        }
    }

    [Fact]
    public async Task OnActionExecutionAsync_ShouldTimeMeasureFakeController()
    {
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddServerTiming();
            services.AddControllers(o => { o.Filters.AddServerTiming(); }).AddApplicationPart(typeof(FakeController).Assembly);
        }, app =>
               {
                   app.UseRouting();
                   app.UseEndpoints(routes => { routes.MapControllers(); });
               }))
        {
            var client = filter.Host.GetTestClient();
            var profiler = await TimeMeasure.WithFuncAsync(client.GetAsync, "/fake/oneSecond");

            Assert.InRange(profiler.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(5));
            Assert.True(profiler.Result.Headers.Contains("Server-Timing"));
            Assert.StartsWith("sapIntegration", profiler.Result.Headers.GetValues(ServerTiming.HeaderName).Single());

            TestOutput.WriteLine(profiler.Elapsed.ToString());
        }
    }

    [Fact]
    public async Task OnActionExecutionAsync_ShouldTimeMeasureFakeController_Automatically()
    {
        using (var filter = WebHostTestFactory.Create(services =>
               {
                   services.AddServerTiming(o => o.UseTimeMeasureProfiler = true);
                   services.AddControllers(o => { o.Filters.AddServerTiming(); }).AddApplicationPart(typeof(FakeController).Assembly);
               }, app =>
               {
                   app.UseRouting();
                   app.UseEndpoints(routes => { routes.MapControllers(); });
               }))
        {
            var client = filter.Host.GetTestClient();
            var profiler = await TimeMeasure.WithFuncAsync(client.GetAsync, "/fake/oneSecondNoServerTimingFilter");
            var serverTimingHeader = profiler.Result.Headers.GetValues(ServerTiming.HeaderName).Single();

            Assert.InRange(profiler.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(5));
            Assert.True(profiler.Result.Headers.Contains("Server-Timing"));
            Assert.StartsWith("GetAfter1SecondNoServerTimingFilter", serverTimingHeader);

            TestOutput.WriteLine(serverTimingHeader);
        }
    }

    [Fact]
    public async Task OnActionExecutionAsync_ShouldNotTimeMeasureFakeController_Automatically()
    {
        using (var filter = WebHostTestFactory.Create(services =>
               {
                   services.AddServerTiming();
                   services.AddControllers(o => { o.Filters.AddServerTiming(); }).AddApplicationPart(typeof(FakeController).Assembly);
               }, app =>
               {
                   app.UseRouting();
                   app.UseEndpoints(routes => { routes.MapControllers(); });
               }))
        {
            var client = filter.Host.GetTestClient();
            var profiler = await TimeMeasure.WithFuncAsync(client.GetAsync, "/fake/oneSecondNoServerTimingFilter");

            Assert.InRange(profiler.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(5));
            Assert.False(profiler.Result.Headers.Contains("Server-Timing"));
        }
    }

    [Fact]
    public async Task ServerTimingAttribute_ShouldTimeMeasureFakeController_GetAfter1SecondDecorated()
    {
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddServerTiming();
            services.AddControllers().AddApplicationPart(typeof(FakeController).Assembly);
        }, app =>
               {
                   app.UseRouting();
                   app.UseEndpoints(routes => { routes.MapControllers(); });
               }))
        {
            var client = filter.Host.GetTestClient();
            var profiler = await TimeMeasure.WithFuncAsync(client.GetAsync, "/fake/oneSecondAttribute");

            Assert.InRange(profiler.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(5));
            Assert.True(profiler.Result.Headers.Contains("Server-Timing"));
            Assert.StartsWith("action-result", profiler.Result.Headers.GetValues(ServerTiming.HeaderName).Single());

            TestOutput.WriteLine(profiler.Elapsed.ToString());
        }
    }

    [Fact]
    public async Task ServerTimingAttribute_ShouldTimeMeasureFakeController_GetAfter1SecondDecoratedWithDefaults()
    {
        using (var filter = WebHostTestFactory.Create(services =>
               {
                   services.AddXunitTestLogging(TestOutput, LogLevel.Debug);
                   services.AddServerTiming();
                   services.AddControllers().AddApplicationPart(typeof(FakeController).Assembly);
               }, app =>
               {
                   app.UseRouting();
                   app.UseEndpoints(routes => { routes.MapControllers(); });
               }))
        {
            var client = filter.Host.GetTestClient();
            var profiler = await TimeMeasure.WithFuncAsync(client.GetAsync, "/fake/oneSecondAttributeWithDefaults");
            var serverTimingHeader = profiler.Result.Headers.GetValues(ServerTiming.HeaderName).Single();
            var loggerStore = filter.Host.Services.GetRequiredService<ILogger<ServerTimingFilter>>().GetTestStore();

            Assert.InRange(profiler.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(5));
            Assert.True(profiler.Result.Headers.Contains("Server-Timing"));
            Assert.StartsWith("GetAfter1SecondDecorated", serverTimingHeader);
            Assert.True(loggerStore.Query(entry => entry.Message.StartsWith("Debug: ServerTimingMetric { Name: GetAfter1SecondDecoratedWithDefaults, Duration:") &&
                                                   entry.Message.EndsWith("ms, Description: \"http://localhost/fake/onesecondattributewithdefaults\" }")).Any());
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ServerTimingAttribute_ShouldTimeMeasureFakeController_GetAfter1SecondDecoratedWithDefaults_ShouldOnlyRenderOnce(bool registerAsGlobalFilter)
    {
        using (var filter = WebHostTestFactory.Create(services =>
               {
                   services.AddXunitTestLogging(TestOutput, LogLevel.Debug);
                   services.AddServerTiming(o => o.UseTimeMeasureProfiler = registerAsGlobalFilter);
                   services
                       .AddControllers(o =>
                       {
                           o.Filters.AddServerTiming();
                       })
                       .AddApplicationPart(typeof(FakeController).Assembly);
               }, app =>
               {
                   app.UseRouting();
                   app.UseEndpoints(routes => { routes.MapControllers(); });
               }))
        {
            var client = filter.Host.GetTestClient();
            var profiler = await TimeMeasure.WithFuncAsync(client.GetAsync, "/fake/oneSecondAttributeWithDefaults");
            var serverTimingHeader = profiler.Result.Headers.GetValues(ServerTiming.HeaderName).Single();
            var loggerStore = filter.Host.Services.GetRequiredService<ILogger<ServerTimingFilter>>().GetTestStore();

            Assert.InRange(profiler.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(5));
            Assert.True(profiler.Result.Headers.Contains("Server-Timing"));
            Assert.StartsWith("GetAfter1SecondDecorated", serverTimingHeader);
            Assert.True(loggerStore.Query(entry => entry.Message.StartsWith("Debug: ServerTimingMetric { Name: GetAfter1SecondDecoratedWithDefaults, Duration:") &&
                                                   entry.Message.EndsWith("ms, Description: \"http://localhost/fake/onesecondattributewithdefaults\" }")).Any());
        }
    }

    [Fact]
    public async Task ServerTimingAttribute_ShouldSuppressTimeMeasureFakeControllerAndIncludeLogInformation_GetAfter1SecondDecorated()
    {
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddServerTiming();
            services.AddXunitTestLogging(TestOutput, LogLevel.Information);
            services.AddControllers().AddApplicationPart(typeof(FakeController).Assembly);
        }, app =>
               {
                   app.UseRouting();
                   app.UseEndpoints(routes => { routes.MapControllers(); });
               }, host =>
               {
                   host.ConfigureWebHost(builder => builder.UseEnvironment("Production"));
               }))
        {
            var options = filter.Host.Services.GetRequiredService<IOptions<ServerTimingOptions>>();
            var client = filter.Host.GetTestClient();
            var loggerStore = filter.Host.Services.GetRequiredService<ILogger<ServerTimingFilter>>().GetTestStore();

            var profiler = await TimeMeasure.WithFuncAsync(client.GetAsync, "/fake/oneSecondAttribute");

            Assert.InRange(profiler.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(5));
            Assert.True(options.Value.SuppressHeaderPredicate(filter.Environment));
            Assert.False(profiler.Result.Headers.Contains("Server-Timing"));
            Assert.True(loggerStore.Query(entry => entry.Message.StartsWith("Information: ServerTimingMetric { Name: action-result") && entry.Message.EndsWith("Description: \"action-description\" }")).Any(), "loggerStore.Query(entry => entry.Message.StartsWith('Information: ServerTimingMetric { Name: action-result')).Any()");

            TestOutput.WriteLine(profiler.Elapsed.ToString());
        }
    }

    [Fact]
    public async Task ServerTimingAttribute_ShouldSuppressTimeMeasureFakeController_GetAfter1Second()
    {
        using (var filter = WebHostTestFactory.Create(services =>
               {
                   services.AddServerTiming(o => o.SuppressHeaderPredicate = _ => true);
                   services.AddControllers().AddApplicationPart(typeof(FakeController).Assembly);
               }, app =>
               {
                   app.UseRouting();
                   app.UseEndpoints(routes => { routes.MapControllers(); });
               }))
        {
            var options = filter.Host.Services.GetRequiredService<IOptions<ServerTimingOptions>>();
            var client = filter.Host.GetTestClient();

            var profiler = await TimeMeasure.WithFuncAsync(client.GetAsync, "/fake/oneSecond");

            Assert.InRange(profiler.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(5));
            Assert.True(options.Value.SuppressHeaderPredicate(filter.Environment));
            Assert.False(profiler.Result.Headers.Contains("Server-Timing"));

            TestOutput.WriteLine(profiler.Elapsed.ToString());
        }
    }

    [Theory]
    [InlineData("/server-timing-validation/query?id=5", "5")]
    [InlineData("/server-timing-validation/query?id=abc", "Invalid.")]
    [InlineData("/server-timing-validation/query?id=1&id=2", "1")]
    [InlineData("/server-timing-validation/query?id=%22a%5Cb%22", "Invalid.")]
    [InlineData("/server-timing-validation/route/5", "5")]
    [InlineData("/server-timing-validation/route/abc", "Invalid.")]
    [InlineData("/server-timing-validation/nullable?id=5", "5")]
    [InlineData("/server-timing-validation/nullable?id=", "null")]
    [InlineData("/server-timing-validation/nullable", "null")]
    [InlineData("/server-timing-validation/nullable?id=abc", "Invalid.")]
    public async Task OnActionExecuting_ShouldLeaveInvalidValuesToModelValidation(string requestUri, string expected)
    {
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddServerTiming(o => o.UseTimeMeasureProfiler = true);
            services.AddControllers(o => { o.Filters.AddServerTiming(); }).AddApplicationPart(typeof(ServerTimingValidationController).Assembly);
        }, app =>
               {
                   app.UseRouting();
                   app.UseEndpoints(routes => { routes.MapControllers(); });
               }))
        {
            var response = await filter.Host.GetTestClient().GetAsync(requestUri);

            Assert.Equal(expected, await response.Content.ReadAsStringAsync());
            Assert.True(response.Headers.Contains(ServerTiming.HeaderName));
        }
    }

    [Theory]
    [InlineData("5", "5")]
    [InlineData("abc", "Invalid.")]
    public async Task OnActionExecuting_ShouldLeaveInvalidFormValuesToModelValidation(string idValue, string expected)
    {
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddServerTiming(o => o.UseTimeMeasureProfiler = true);
            services.AddControllers(o => { o.Filters.AddServerTiming(); }).AddApplicationPart(typeof(ServerTimingValidationController).Assembly);
        }, app =>
               {
                   app.UseRouting();
                   app.UseEndpoints(routes => { routes.MapControllers(); });
               }))
        {
            var content = new FormUrlEncodedContent(new[] { new KeyValuePair<string, string>("id", idValue) });
            var response = await filter.Host.GetTestClient().PostAsync("/server-timing-validation/form", content);

            Assert.Equal(expected, await response.Content.ReadAsStringAsync());
            Assert.True(response.Headers.Contains(ServerTiming.HeaderName));
        }
    }

    [Fact]
    public async Task OnActionExecuting_ShouldLeaveMalformedMultipartFormToModelValidation()
    {
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddServerTiming(o => o.UseTimeMeasureProfiler = true);
            services.AddControllers(o => { o.Filters.AddServerTiming(); }).AddApplicationPart(typeof(ServerTimingValidationController).Assembly);
        }, app =>
               {
                   app.UseRouting();
                   app.UseEndpoints(routes => { routes.MapControllers(); });
               }))
        {
            var request = new HttpRequestMessage(HttpMethod.Post, "/server-timing-validation/form")
            {
                Content = new StringContent("broken", Encoding.UTF8, "multipart/form-data")
            };
            var response = await filter.Host.GetTestClient().SendAsync(request);

            Assert.Equal("Invalid.", await response.Content.ReadAsStringAsync());
            Assert.True(response.Headers.Contains(ServerTiming.HeaderName));
        }
    }

    [Fact]
    public async Task OnActionExecuting_ShouldNotReadFormSynchronously_WhenFormModelBindingIsDisabledForStreaming()
    {
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddServerTiming(o => o.UseTimeMeasureProfiler = true);
            services.AddControllers(o => { o.Filters.AddServerTiming(); }).AddApplicationPart(typeof(ServerTimingValidationController).Assembly);
        }, app =>
               {
                   app.UseRouting();
                   app.UseEndpoints(routes => { routes.MapControllers(); });
               }))
        {
            var payload = "id=123&payload=stream-body";
            var request = new HttpRequestMessage(HttpMethod.Post, "/server-timing-validation/stream-form")
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/x-www-form-urlencoded")
            };
            var response = await filter.Host.GetTestClient().SendAsync(request);

            Assert.Equal(payload, await response.Content.ReadAsStringAsync());
            Assert.True(response.Headers.Contains(ServerTiming.HeaderName));
        }
    }

    [Fact]
    public async Task OnActionExecuting_ShouldNotLeakBodyDtoIntoProfilerData_WhenQueryParameterIsInvalid()
    {
        TimeMeasureProfiler captured = null;
        var previous = TimeMeasure.CompletedCallback;
        try
        {
            TimeMeasure.CompletedCallback = profiler =>
            {
                if (profiler.Member?.MethodName == nameof(ServerTimingValidationController.PostBodyAndQuery))
                {
                    captured = profiler;
                }
            };

            using (var filter = WebHostTestFactory.Create(services =>
            {
                services.AddServerTiming(o => o.UseTimeMeasureProfiler = true);
                services.AddControllers(o => { o.Filters.AddServerTiming(); }).AddApplicationPart(typeof(ServerTimingValidationController).Assembly);
            }, app =>
                   {
                       app.UseRouting();
                       app.UseEndpoints(routes => { routes.MapControllers(); });
                   }))
            {
                var request = new HttpRequestMessage(HttpMethod.Post, "/server-timing-validation/body-and-query?id=abc")
                {
                    Content = new StringContent("{\"marker\":\"body-marker\"}", Encoding.UTF8, "application/json")
                };
                var response = await filter.Host.GetTestClient().SendAsync(request);

                Assert.Equal("Invalid:body-marker", await response.Content.ReadAsStringAsync());
                Assert.NotNull(captured);
                Assert.Equal(1, captured.Data.Count);
                Assert.Equal("abc", captured.Data["arg1"]);
                Assert.DoesNotContain(captured.Data.Values, v => v is SyntheticPayload);

                captured = null;
                var validRequest = new HttpRequestMessage(HttpMethod.Post, "/server-timing-validation/body-and-query?id=5")
                {
                    Content = new StringContent("{\"marker\":\"body-marker\"}", Encoding.UTF8, "application/json")
                };
                var validResponse = await filter.Host.GetTestClient().SendAsync(validRequest);

                Assert.Equal("5:body-marker", await validResponse.Content.ReadAsStringAsync());
                Assert.NotNull(captured);
                Assert.Equal(1, captured.Data.Count);
                Assert.Equal(5, captured.Data["arg1"]);
                Assert.DoesNotContain(captured.Data.Values, v => v is SyntheticPayload);
            }
        }
        finally
        {
            TimeMeasure.CompletedCallback = previous;
        }
    }

    [Fact]
    public async Task OnActionExecuting_ShouldNotLeakInjectedServiceIntoProfilerData_WhenQueryParameterIsInvalid()
    {
        TimeMeasureProfiler captured = null;
        var previous = TimeMeasure.CompletedCallback;
        try
        {
            TimeMeasure.CompletedCallback = profiler =>
            {
                if (profiler.Member?.MethodName == nameof(ServerTimingValidationController.GetServiceAndQuery))
                {
                    captured = profiler;
                }
            };

            using (var filter = WebHostTestFactory.Create(services =>
            {
                services.AddSingleton(new SyntheticService("service-marker"));
                services.AddServerTiming(o => o.UseTimeMeasureProfiler = true);
                services.AddControllers(o => { o.Filters.AddServerTiming(); }).AddApplicationPart(typeof(ServerTimingValidationController).Assembly);
            }, app =>
                   {
                       app.UseRouting();
                       app.UseEndpoints(routes => { routes.MapControllers(); });
                   }))
            {
                var response = await filter.Host.GetTestClient().GetAsync("/server-timing-validation/service-and-query?id=abc");

                Assert.Equal("Invalid:service-marker", await response.Content.ReadAsStringAsync());
                Assert.NotNull(captured);
                Assert.Equal(1, captured.Data.Count);
                Assert.Equal("abc", captured.Data["arg1"]);
                Assert.DoesNotContain(captured.Data.Values, v => v is SyntheticService);
            }
        }
        finally
        {
            TimeMeasure.CompletedCallback = previous;
        }
    }

    [Fact]
    public async Task OnActionExecuting_ShouldNotLeakAliasedHeaderIntoProfilerData_WhenQueryParameterIsInvalid()
    {
        TimeMeasureProfiler captured = null;
        var previous = TimeMeasure.CompletedCallback;
        try
        {
            TimeMeasure.CompletedCallback = profiler =>
            {
                if (profiler.Member?.MethodName == nameof(ServerTimingValidationController.GetAliasedHeaderAndQuery))
                {
                    captured = profiler;
                }
            };

            using (var filter = WebHostTestFactory.Create(services =>
            {
                services.AddServerTiming(o => o.UseTimeMeasureProfiler = true);
                services.AddControllers(o => { o.Filters.AddServerTiming(); }).AddApplicationPart(typeof(ServerTimingValidationController).Assembly);
            }, app =>
                   {
                       app.UseRouting();
                       app.UseEndpoints(routes => { routes.MapControllers(); });
                   }))
            {
                var request = new HttpRequestMessage(HttpMethod.Get, "/server-timing-validation/alias-and-query?id=abc");
                request.Headers.Add("X-Synthetic-Alias", "alias-marker");
                var response = await filter.Host.GetTestClient().SendAsync(request);

                Assert.Equal("Invalid:alias-marker", await response.Content.ReadAsStringAsync());
                Assert.NotNull(captured);
                Assert.Equal(1, captured.Data.Count);
                Assert.Equal("abc", captured.Data["arg1"]);
                Assert.DoesNotContain("alias-marker", captured.Data.Values);
            }
        }
        finally
        {
            TimeMeasure.CompletedCallback = previous;
        }
    }

    [Fact]
    public async Task OnActionExecuting_ShouldNotLeakBodyDtoIntoProfilerData_WhenQueryParameterMatchesBodyParameterName()
    {
        TimeMeasureProfiler captured = null;
        var previous = TimeMeasure.CompletedCallback;
        try
        {
            TimeMeasure.CompletedCallback = profiler =>
            {
                if (profiler.Member?.MethodName == nameof(ServerTimingValidationController.PostBodyOnly))
                {
                    captured = profiler;
                }
            };

            using (var filter = WebHostTestFactory.Create(services =>
            {
                services.AddServerTiming(o => o.UseTimeMeasureProfiler = true);
                services.AddControllers(o => { o.Filters.AddServerTiming(); }).AddApplicationPart(typeof(ServerTimingValidationController).Assembly);
            }, app =>
                   {
                       app.UseRouting();
                       app.UseEndpoints(routes => { routes.MapControllers(); });
                   }))
            {
                var request = new HttpRequestMessage(HttpMethod.Post, "/server-timing-validation/body-only?body=probe")
                {
                    Content = new StringContent("{\"marker\":\"body-marker\"}", Encoding.UTF8, "application/json")
                };
                var response = await filter.Host.GetTestClient().SendAsync(request);

                Assert.Equal("body-marker", await response.Content.ReadAsStringAsync());
                Assert.NotNull(captured);
                Assert.Empty(captured.Data);
            }
        }
        finally
        {
            TimeMeasure.CompletedCallback = previous;
        }
    }

    [Theory]
    [InlineData("5", "5")]
    [InlineData("abc", "Invalid.")]
    public async Task OnActionExecuting_ShouldLeaveInvalidHeaderValuesToModelValidation(string idValue, string expected)
    {
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddServerTiming(o => o.UseTimeMeasureProfiler = true);
            services.AddControllers(o => { o.Filters.AddServerTiming(); }).AddApplicationPart(typeof(ServerTimingValidationController).Assembly);
        }, app =>
               {
                   app.UseRouting();
                   app.UseEndpoints(routes => { routes.MapControllers(); });
               }))
        {
            var request = new HttpRequestMessage(HttpMethod.Get, "/server-timing-validation/header");
            request.Headers.Add("id", idValue);

            var response = await filter.Host.GetTestClient().SendAsync(request);

            Assert.Equal(expected, await response.Content.ReadAsStringAsync());
            Assert.True(response.Headers.Contains(ServerTiming.HeaderName));
        }
    }

    [Fact]
    public async Task OnActionExecuting_ShouldNotHideGenuineApplicationException()
    {
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddServerTiming(o => o.UseTimeMeasureProfiler = true);
            services.AddControllers(o => { o.Filters.AddServerTiming(); }).AddApplicationPart(typeof(ServerTimingValidationController).Assembly);
        }, app =>
               {
                   app.UseRouting();
                   app.UseEndpoints(routes => { routes.MapControllers(); });
               }))
        {
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                filter.Host.GetTestClient().GetAsync("/server-timing-validation/throw?id=5"));

            Assert.Equal("Genuine action failure.", ex.Message);
        }
    }

    [Fact]
    public async Task OnActionExecuted_ShouldNotAttemptHeaderWrite_WhenResponseHasAlreadyStarted()
    {
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddXunitTestLogging(TestOutput, LogLevel.Debug);
            services.AddServerTiming(o => o.UseTimeMeasureProfiler = true);
            services.AddControllers(o => { o.Filters.AddServerTiming(); }).AddApplicationPart(typeof(ServerTimingValidationController).Assembly);
        }, app =>
               {
                   app.UseRouting();
                   app.UseEndpoints(routes => { routes.MapControllers(); });
               }))
        {
            var response = await filter.Host.GetTestClient().GetAsync("/server-timing-validation/started");
            var loggerStore = filter.Host.Services.GetRequiredService<ILogger<ServerTimingFilter>>().GetTestStore();

            Assert.Equal("streamed", await response.Content.ReadAsStringAsync());
            Assert.False(response.Headers.Contains(ServerTiming.HeaderName));
            Assert.True(loggerStore.Query(entry => entry.Message.Contains("WriteStartedResponse", StringComparison.Ordinal)).Any());
        }
    }

    [Fact]
    public async Task OnActionExecuted_ShouldNotHideApplicationException_WhenResponseHasAlreadyStarted()
    {
        Exception captured = null;
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddServerTiming(o => o.UseTimeMeasureProfiler = true);
            services.AddControllers(o => { o.Filters.AddServerTiming(); }).AddApplicationPart(typeof(ServerTimingValidationController).Assembly);
        }, app =>
               {
                   app.Use(async (context, next) =>
                   {
                       try
                       {
                           await next();
                       }
                       catch (Exception ex)
                       {
                           captured = ex;
                           throw;
                       }
                   });
                   app.UseRouting();
                   app.UseEndpoints(routes => { routes.MapControllers(); });
               }))
        {
            await Assert.ThrowsAnyAsync<Exception>(() =>
                filter.Host.GetTestClient().GetAsync("/server-timing-validation/started-throw"));

            var appEx = Assert.IsType<ApplicationException>(captured);
            Assert.Equal("Genuine failure after response started.", appEx.Message);
        }
    }

    [Fact]
    public async Task ServerTimingAttribute_ShouldEmitEscapedDescriptionInResponseHeader()
    {
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddServerTiming();
            services.AddControllers().AddApplicationPart(typeof(ServerTimingValidationController).Assembly);
        }, app =>
               {
                   app.UseRouting();
                   app.UseEndpoints(routes => { routes.MapControllers(); });
               }))
        {
            var response = await filter.Host.GetTestClient().GetAsync("/server-timing-validation/escaped-description");
            var header = response.Headers.GetValues(ServerTiming.HeaderName).Single();

            Assert.StartsWith("escaped-metric;dur=", header);
            Assert.EndsWith(";desc=\"path \\\"C:\\\\temp\\\"\"", header);
        }
    }

    [Fact]
    public async Task OnActionExecuting_ShouldLogDebugDiagnostic_WhenParameterConversionFails()
    {
        using (var filter = WebHostTestFactory.Create(services =>
        {
            services.AddXunitTestLogging(TestOutput, LogLevel.Debug);
            services.AddServerTiming(o => o.UseTimeMeasureProfiler = true);
            services.AddControllers(o => { o.Filters.AddServerTiming(); }).AddApplicationPart(typeof(ServerTimingValidationController).Assembly);
        }, app =>
               {
                   app.UseRouting();
                   app.UseEndpoints(routes => { routes.MapControllers(); });
               }))
        {
            var logger = filter.Host.Services.GetRequiredService<ILogger<ServerTimingFilter>>();
            var response = await filter.Host.GetTestClient().GetAsync("/server-timing-validation/query?id=abc");

            Assert.Equal("Invalid.", await response.Content.ReadAsStringAsync());
            var entry = Assert.Single(logger.GetTestStore().Query(e => e.Severity == LogLevel.Debug && e.Message.Contains("Unable to convert runtime parameter 'id'", StringComparison.Ordinal)));
            Assert.DoesNotContain("abc", entry.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("abc", entry.ToString(), StringComparison.Ordinal);
        }
    }
}

[Route("server-timing-validation")]
public class ServerTimingValidationController : ControllerBase
{
    [HttpGet("query")]
    public IActionResult GetByQuery(int id)
    {
        return Content(ModelState.IsValid ? id.ToString() : "Invalid.");
    }

    [HttpGet("route/{id}")]
    public IActionResult GetByRoute(int id)
    {
        return Content(ModelState.IsValid ? id.ToString() : "Invalid.");
    }

    [HttpPost("form")]
    public IActionResult PostByForm([FromForm] int id)
    {
        return Content(ModelState.IsValid ? id.ToString() : "Invalid.");
    }

    [HttpGet("header")]
    public IActionResult GetByHeader([FromHeader(Name = "id")] int id)
    {
        return Content(ModelState.IsValid ? id.ToString() : "Invalid.");
    }

    [HttpGet("nullable")]
    public IActionResult GetNullable(int? id)
    {
        return Content(ModelState.IsValid ? (id?.ToString() ?? "null") : "Invalid.");
    }

    [HttpGet("throw")]
    public IActionResult ThrowApplicationException(int id)
    {
        throw new InvalidOperationException("Genuine action failure.");
    }

    [HttpGet("started")]
    public async Task WriteStartedResponse()
    {
        await Response.WriteAsync("streamed");
    }

    [HttpGet("started-throw")]
    public async Task WriteStartedResponseThenThrow()
    {
        await Response.WriteAsync("partial");
        throw new ApplicationException("Genuine failure after response started.");
    }

    [ServerTiming(Name = "escaped-metric", Description = "path \"C:\\temp\"")]
    [HttpGet("escaped-description")]
    public IActionResult GetEscapedDescription()
    {
        return Content("ok");
    }

    [DisableFormBinding]
    [HttpPost("stream-form")]
    public async Task<IActionResult> PostStreamedForm(int id)
    {
        using (var reader = new StreamReader(Request.Body, Encoding.UTF8))
        {
            return Content(await reader.ReadToEndAsync());
        }
    }

    [HttpPost("body-and-query")]
    public IActionResult PostBodyAndQuery([FromQuery] int id, [FromBody] SyntheticPayload body)
    {
        return Content(ModelState.IsValid ? $"{id}:{body?.Marker}" : $"Invalid:{body?.Marker}");
    }

    [HttpGet("service-and-query")]
    public IActionResult GetServiceAndQuery([FromQuery] int id, [FromServices] SyntheticService service)
    {
        return Content(ModelState.IsValid ? $"{id}:{service?.Marker}" : $"Invalid:{service?.Marker}");
    }

    [HttpGet("alias-and-query")]
    public IActionResult GetAliasedHeaderAndQuery([FromQuery] int id, [FromHeader(Name = "X-Synthetic-Alias")] string aliasValue)
    {
        return Content(ModelState.IsValid ? $"{id}:{aliasValue}" : $"Invalid:{aliasValue}");
    }

    [HttpPost("body-only")]
    public IActionResult PostBodyOnly([FromBody] SyntheticPayload body)
    {
        return Content(body?.Marker ?? "null");
    }

    private sealed class DisableFormBindingAttribute : Attribute, IResourceFilter
    {
        public void OnResourceExecuting(ResourceExecutingContext context)
        {
            var factories = context.ValueProviderFactories;
            for (var i = factories.Count - 1; i >= 0; i--)
            {
                if (factories[i] is FormValueProviderFactory || factories[i] is FormFileValueProviderFactory || factories[i] is JQueryFormValueProviderFactory)
                {
                    factories.RemoveAt(i);
                }
            }
        }

        public void OnResourceExecuted(ResourceExecutedContext context)
        {
        }
    }
}

public class SyntheticPayload
{
    public string Marker { get; set; }
}

public class SyntheticService
{
    public SyntheticService(string marker)
    {
        Marker = marker;
    }

    public string Marker { get; }
}
