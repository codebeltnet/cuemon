---
uid: Cuemon.Resilience.AsyncTransientOperationOptions
example:
- *content
---

The following example demonstrates how to configure retry options for an asynchronous transient operation with exponential backoff.

```csharp
// Program.cs
using System;
using System.Threading.Tasks;
using Cuemon.Resilience;
using Examples;

await new AsyncTransientOperationExample().ExecuteWithRetryAsync();

namespace Examples
{
    public class AsyncTransientOperationExample
    {
        public async Task ExecuteWithRetryAsync()
        {
            var attempts = 0;

            var result = await TransientOperation.WithFuncAsync(async ct =>
            {
                attempts++;
                if (attempts < 3)
                {
                    throw new TimeoutException($"Transient timeout on attempt {attempts}.");
                }
                return await Task.FromResult(42);
            }, (AsyncTransientOperationOptions o) =>
            {
                o.RetryAttempts = 3;
                o.RetryStrategy = currentAttempt => TimeSpan.FromMilliseconds(10 * Math.Pow(2, currentAttempt));
                o.MaximumAllowedLatency = TimeSpan.FromSeconds(30);
                o.DetectionStrategy = exception => exception is TimeoutException;
            });

            Console.WriteLine($"Succeeded on attempt {attempts} with result: {result}");
        }
    }
}
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="3ce83886966d69a4b108b731"><a href="~/run-actions/3ce83886966d69a4b108b731/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/3ce83886966d69a4b108b731/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
