---
uid: Cuemon.Threading.AsyncRunOptions
example:
- *content
---

The following example demonstrates how to use <see cref="AsyncRunOptions"/> to configure timeout, retry delay, maximum attempts, and inherited cancellation for an asynchronous operation.

```csharp
// Program.cs
using System;
using System.Threading;
using Cuemon.Threading;

var options = new AsyncRunOptions
{
    Timeout = TimeSpan.FromSeconds(30),
    Delay = TimeSpan.FromMilliseconds(500),
    MaximumAttempts = 3
};
Console.WriteLine(options.Timeout); // 00:00:30
Console.WriteLine(options.Delay);   // 00:00:00.5000000
Console.WriteLine(options.MaximumAttempts); // 3

// Use with cancellation support
var withCancellation = new AsyncRunOptions
{
    Timeout = TimeSpan.FromSeconds(10),
    CancellationToken = new CancellationTokenSource(5000).Token
};

// Zero-delay retries require an explicit attempt limit
var zeroDelay = new AsyncRunOptions
{
    Timeout = TimeSpan.FromSeconds(1),
    Delay = TimeSpan.Zero,
    MaximumAttempts = 3
};
Console.WriteLine(zeroDelay.MaximumAttempts); // 3

// Defaults: timeout 5s, delay 100ms
var defaults = new AsyncRunOptions();
Console.WriteLine(defaults.Timeout); // 00:00:05
Console.WriteLine(defaults.Delay);   // 00:00:00.1000000
Console.WriteLine(defaults.MaximumAttempts); // 0
Console.WriteLine(withCancellation.CancellationToken.CanBeCanceled); // True
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="483a8ab83e467fcdef3648ad"><a href="~/run-actions/483a8ab83e467fcdef3648ad/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/483a8ab83e467fcdef3648ad/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->

By default, any recoverable exception leads to another attempt. The following example uses `ExceptionFilter` to only retry an `IOException`, as the file could be available a moment later. An `ArgumentException` is a programming error that another attempt cannot solve; it surfaces immediately.

```csharp
// Program.cs
using System;
using System.IO;
using System.Threading.Tasks;
using Cuemon;
using Cuemon.Threading;

var attempts = 0;

var result = await Awaiter.RunUntilSuccessfulOrTimeoutAsync(() =>
{
    attempts++;
    return attempts < 3
        ? Task.FromException<ConditionalValue>(new IOException("The file is in use."))
        : Task.FromResult<ConditionalValue>(new SuccessfulValue());
}, RetryWhenFileIsInUse);

Console.WriteLine($"Succeeded: {result.Succeeded}, attempts: {attempts}");

attempts = 0;
try
{
    await Awaiter.RunUntilSuccessfulOrTimeoutAsync(() =>
    {
        attempts++;
        return Task.FromException<ConditionalValue>(new ArgumentException("The path is invalid."));
    }, RetryWhenFileIsInUse);
}
catch (ArgumentException ex)
{
    Console.WriteLine($"{ex.Message} Attempts: {attempts}");
}

static void RetryWhenFileIsInUse(AsyncRunOptions options)
{
    options.Delay = TimeSpan.FromMilliseconds(25);
    options.MaximumAttempts = 5;
    options.ExceptionFilter = ex => ex is IOException;
}

// Output:
// Succeeded: True, attempts: 3
// The path is invalid. Attempts: 1
```
