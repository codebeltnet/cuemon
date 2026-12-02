---
uid: Cuemon.Resilience.TransientOperation
example:
- *content
---

The following example shows how to execute an HTTP request with retry logic using `TransientOperation`. A simulated HTTP handler fails once, then returns a response; the example configures three retry attempts with exponential backoff and prints the attempt count and response length.

```csharp
// Program.cs
using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Cuemon.Resilience;

new TransientOperationExample().Demonstrate();

namespace Cuemon.Resilience
{
    public class TransientOperationExample
    {
        public void Demonstrate()
        {
            var handler = new SimulatedHandler();
            using var client = new HttpClient(handler);
            var result = TransientOperation.WithFunc(() =>
            {
                return client.GetStringAsync("https://example.com").GetAwaiter().GetResult();
            }, options =>
            {
                options.RetryAttempts = 3;
                options.DetectionStrategy = exception => exception is HttpRequestException;
                options.RetryStrategy = attempt => TimeSpan.FromMilliseconds(10 * Math.Pow(2, attempt));
            });

            Console.WriteLine($"Attempts: {handler.Attempts}; Response length: {result.Length}");
        }
    }

    public class SimulatedHandler : HttpMessageHandler
    {
        public int Attempts { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Attempts++;
            if (Attempts == 1) { throw new HttpRequestException("Simulated temporary failure."); }
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("Hello") });
        }
    }
}
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="e6149f0491617eeb61151eff"><a href="~/run-actions/e6149f0491617eeb61151eff/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/e6149f0491617eeb61151eff/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
