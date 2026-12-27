using System;
using System.Buffers;
using System.Threading;
using System.Threading.Tasks;
using Cuemon.Extensions.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Cuemon.AspNetCore.Mvc.Assets;
[Route("[controller]")]
public class ResultController : Controller
{
    private readonly ResultExecutionTracker _tracker;

    public ResultController(ResultExecutionTracker tracker = null)
    {
        _tracker = tracker;
    }

    [HttpGet("failing")]
    public IActionResult GetFailing()
    {
        return new DelegateResult(async context =>
        {
            _tracker?.RecordExecution();
            await context.HttpContext.Response.WriteAsync("Partial.");
            throw new InvalidOperationException();
        });
    }

    [HttpGet("failing-before-write")]
    public IActionResult GetFailingBeforeWrite()
    {
        return new DelegateResult(_ =>
        {
            _tracker?.RecordExecution();
            throw new InvalidOperationException();
        });
    }

    [HttpGet("empty")]
    public IActionResult GetEmpty()
    {
        return new DelegateResult(context =>
        {
            _tracker?.RecordExecution();
            context.HttpContext.Response.Headers.Append("X-Executed", "true");
            return Task.CompletedTask;
        });
    }

    [HttpGet("content")]
    [HttpHead("content")]
    public IActionResult GetContent()
    {
        return new TrackedActionResult(Content("Unit Test"), _tracker);
    }

    [HttpGet("etag-provider")]
    public IActionResult GetEntityTagProvider()
    {
        return new TrackedObjectResult("Unit Test".WithEntityTagHeader(o => o.ChecksumProvider = s => Convertible.GetBytes(Generate.HashCode32(s))), _tracker, StatusCodes.Status200OK);
    }

    [HttpGet("etag-provider/{statusCode:int}")]
    [HttpHead("etag-provider/{statusCode:int}")]
    public IActionResult GetEntityTagProviderWithStatus(int statusCode)
    {
        var value = statusCode == StatusCodes.Status204NoContent
            ? CacheableFactory.CreateHttpEntityTag<string>(null, o => o.ChecksumProvider = _ => Convertible.GetBytes(Generate.HashCode32("Unit Test")))
            : "Unit Test".WithEntityTagHeader(o => o.ChecksumProvider = s => Convertible.GetBytes(Generate.HashCode32(s)));
        return new TrackedObjectResult(value, _tracker, statusCode);
    }

    [HttpGet("last-modified")]
    public IActionResult GetLastModified()
    {
        return new TrackedObjectResult("Unit Test".WithLastModifiedHeader(o => o.TimestampProvider = _ => DateTime.UnixEpoch), _tracker, StatusCodes.Status200OK);
    }

    [HttpGet("last-modified/{statusCode:int}")]
    [HttpHead("last-modified/{statusCode:int}")]
    public IActionResult GetLastModifiedWithStatus(int statusCode)
    {
        var value = statusCode is StatusCodes.Status204NoContent or StatusCodes.Status304NotModified
            ? CacheableFactory.CreateHttpLastModified<string>(null, o => o.TimestampProvider = _ => DateTime.UnixEpoch)
            : "Unit Test".WithLastModifiedHeader(o => o.TimestampProvider = _ => DateTime.UnixEpoch);
        return new TrackedObjectResult(value, _tracker, statusCode);
    }

    [HttpGet("status/{statusCode:int}")]
    [HttpHead("status/{statusCode:int}")]
    public IActionResult GetObjectResultWithStatus(int statusCode)
    {
        object value = statusCode == StatusCodes.Status204NoContent ? null : "Unit Test";
        return new TrackedObjectResult(value, _tracker, statusCode);
    }

    [HttpGet("cacheable/{statusCode:int}")]
    [HttpHead("cacheable/{statusCode:int}")]
    public IActionResult GetCacheableWithStatus(int statusCode)
    {
        var value = statusCode is StatusCodes.Status204NoContent or StatusCodes.Status304NotModified
            ? CacheableFactory.Create<string>(null, o =>
            {
                o.TimestampProvider = _ => DateTime.UnixEpoch;
                o.ChecksumProvider = _ => Convertible.GetBytes(Generate.HashCode32("Unit Test"));
            })
            : CacheableFactory.Create("Unit Test", o =>
            {
                o.TimestampProvider = _ => DateTime.UnixEpoch;
                o.ChecksumProvider = s => Convertible.GetBytes(Generate.HashCode32(s));
            });
        return new TrackedObjectResult(value, _tracker, statusCode);
    }

    [HttpPost("post")]
    public IActionResult PostContent()
    {
        return new TrackedActionResult(Content("Posted"), _tracker);
    }

    [HttpGet("not-found")]
    public IActionResult GetNotFound()
    {
        return new TrackedObjectResult("Missing", _tracker, StatusCodes.Status404NotFound);
    }

    [HttpGet("bad-request")]
    public IActionResult GetBadRequest()
    {
        return new TrackedObjectResult("Invalid", _tracker, StatusCodes.Status400BadRequest);
    }

    [HttpGet("cache-control/{directive}")]
    public IActionResult GetWithExplicitCacheControl(string directive)
    {
        Response.Headers.CacheControl = directive;
        return new TrackedActionResult(Content("Unit Test"), _tracker);
    }

    [HttpGet("no-store")]
    [ResponseCache(NoStore = true)]
    public IActionResult GetNoStoreAttribute()
    {
        return new TrackedActionResult(Content("Secret"), _tracker);
    }

    [HttpGet("dynamic-not-found")]
    public IActionResult GetDynamicNotFound()
    {
        return new DelegateResult(async context =>
        {
            _tracker?.RecordExecution();
            context.HttpContext.Response.StatusCode = StatusCodes.Status404NotFound;
            await context.HttpContext.Response.WriteAsync("Dynamic Missing");
        });
    }

    [HttpGet("no-content")]
    public IActionResult GetNoContent()
    {
        return new TrackedActionResult(NoContent(), _tracker);
    }

    [HttpGet("body-writer")]
    public IActionResult GetBodyWriter()
    {
        return new DelegateResult(context =>
        {
            _tracker?.RecordExecution();
            BuffersExtensions.Write(context.HttpContext.Response.BodyWriter, "From BodyWriter"u8);
            return Task.CompletedTask;
        });
    }

    [HttpGet("start-async")]
    public IActionResult GetStartAsync()
    {
        return new DelegateResult(async context =>
        {
            _tracker?.RecordExecution();
            await context.HttpContext.Response.StartAsync();
            await context.HttpContext.Response.WriteAsync("Started");
        });
    }

    [HttpGet("already-started")]
    public async Task<IActionResult> GetAlreadyStarted()
    {
        await Response.StartAsync();
        await Response.WriteAsync("Prefix:");
        return new DelegateResult(async context =>
        {
            _tracker?.RecordExecution();
            await context.HttpContext.Response.WriteAsync("Suffix");
        });
    }

    [HttpGet("already-started-empty")]
    public async Task<IActionResult> GetAlreadyStartedEmpty()
    {
        await Response.StartAsync();
        await Response.WriteAsync("Prefix:");
        return new TrackedActionResult(new EmptyResult(), _tracker);
    }

    [HttpGet("already-started-status")]
    public async Task<IActionResult> GetAlreadyStartedStatusMutation()
    {
        await Response.StartAsync();
        await Response.WriteAsync("Prefix:");
        return new TrackedActionResult(StatusCode(StatusCodes.Status201Created), _tracker);
    }

    private sealed class DelegateResult : ActionResult
    {
        private readonly Func<ActionContext, Task> _body;

        public DelegateResult(Func<ActionContext, Task> body)
        {
            _body = body;
        }

        public override Task ExecuteResultAsync(ActionContext context)
        {
            return _body(context);
        }
    }

    private sealed class TrackedActionResult : IActionResult
    {
        private readonly IActionResult _inner;
        private readonly ResultExecutionTracker _tracker;

        public TrackedActionResult(IActionResult inner, ResultExecutionTracker tracker)
        {
            _inner = inner;
            _tracker = tracker;
        }

        public Task ExecuteResultAsync(ActionContext context)
        {
            _tracker?.RecordExecution();
            return _inner.ExecuteResultAsync(context);
        }
    }

    private sealed class TrackedObjectResult : ObjectResult
    {
        private readonly ResultExecutionTracker _tracker;

        public TrackedObjectResult(object value, ResultExecutionTracker tracker, int? statusCode = null) : base(value)
        {
            _tracker = tracker;
            StatusCode = statusCode;
        }

        public override Task ExecuteResultAsync(ActionContext context)
        {
            _tracker?.RecordExecution();
            return base.ExecuteResultAsync(context);
        }
    }
}

public sealed class ResultExecutionTracker
{
    private int _executions;

    public int Executions => Volatile.Read(ref _executions);

    public void RecordExecution()
    {
        Interlocked.Increment(ref _executions);
    }

    public void Reset()
    {
        Interlocked.Exchange(ref _executions, 0);
    }
}
