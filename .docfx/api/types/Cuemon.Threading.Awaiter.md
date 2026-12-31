---
uid: Cuemon.Threading.Awaiter
example:
- *content
---

The following example retries an asynchronous operation until it succeeds or the retry window closes. The delegate returns `UnsuccessfulValue` twice before returning `SuccessfulValue`, and the configured cancellation token is observed between attempts.

```csharp
// Program.cs
using System;
using System.Threading;
using System.Threading.Tasks;
using Cuemon.Threading;

await new AwaiterExample().DemonstrateAsync();

namespace Cuemon.Threading
{
    public class AwaiterExample
    {
        public async Task DemonstrateAsync()
        {
            var attempt = 0;
            var cancellationSource = new CancellationTokenSource(TimeSpan.FromSeconds(10));

            var result = await Awaiter.RunUntilSuccessfulOrTimeoutAsync(async () =>
            {
                attempt++;
                if (attempt < 3)
                {
                    await Task.Delay(50);
                    return new UnsuccessfulValue();
                }
                return new SuccessfulValue();
            }, options =>
            {
                options.Timeout = TimeSpan.FromSeconds(5);
                options.Delay = TimeSpan.FromMilliseconds(100);
                options.CancellationToken = cancellationSource.Token;
            });

            Console.WriteLine($"Succeeded after {attempt} attempts: {result.Succeeded}");
        }
    }
}
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="6bb670bc4ca395540305a6b5"><a href="~/run-actions/6bb670bc4ca395540305a6b5/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/6bb670bc4ca395540305a6b5/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->

Use `RunUntilSuccessfulOrTimeoutWithResultAsync` when you need the result of the operation afterwards. The following example polls the status of an order until it is known; the status is available from the `Result` property with its type intact, so the code that retries is separate from the code that processes the result.

```csharp
// Program.cs
using System;
using System.Threading.Tasks;
using Cuemon;
using Cuemon.Threading;

var orders = new OrderClient();

var status = await Awaiter.RunUntilSuccessfulOrTimeoutWithResultAsync(() => orders.GetStatusAsync(42), options =>
{
    options.Timeout = TimeSpan.FromSeconds(5);
    options.Delay = TimeSpan.FromMilliseconds(25);
});

Console.WriteLine(status.Succeeded ? $"The order is {status.Result}." : "The status of the order is still unknown.");

// Output:
// The order is shipped.

public class OrderClient
{
    private int _polls;

    public Task<ConditionalValue<string>> GetStatusAsync(int orderId)
    {
        _polls++;
        return Task.FromResult<ConditionalValue<string>>(_polls < 3
            ? new UnsuccessfulValue<string>()
            : new SuccessfulValue<string>("shipped"));
    }
}
```

Use `RunUntilSuccessfulOrTimeoutAsync` when it only matters whether the operation succeeded, or when successful attempts can provide different types of values. The successful value is returned as is, which makes it suitable for pattern matching. The following example waits for a payment that ends with either a receipt or a redirect to the bank.

```csharp
// Program.cs
using System;
using System.Threading.Tasks;
using Cuemon;
using Cuemon.Threading;

var payments = new PaymentClient();

var outcome = await Awaiter.RunUntilSuccessfulOrTimeoutAsync(() => payments.GetOutcomeAsync(42), options =>
{
    options.Timeout = TimeSpan.FromSeconds(5);
    options.Delay = TimeSpan.FromMilliseconds(25);
});

if (outcome is SuccessfulValue<Receipt> paid)
{
    Console.WriteLine($"Paid with receipt {paid.Result.Number}.");
}
else if (outcome is SuccessfulValue<Uri> redirect)
{
    Console.WriteLine($"Continue at {redirect.Result}.");
}
else
{
    Console.WriteLine("The payment is still pending.");
}

// Output:
// Paid with receipt R-42.

public class Receipt
{
    public Receipt(string number)
    {
        Number = number;
    }

    public string Number { get; }
}

public class PaymentClient
{
    private int _polls;

    public Task<ConditionalValue> GetOutcomeAsync(int orderId)
    {
        _polls++;
        if (_polls < 3) { return Task.FromResult<ConditionalValue>(new UnsuccessfulValue()); }
        return Task.FromResult<ConditionalValue>(orderId > 0
            ? new SuccessfulValue<Receipt>(new Receipt($"R-{orderId}"))
            : new SuccessfulValue<Uri>(new Uri("https://bank.example/confirm")));
    }
}
```
