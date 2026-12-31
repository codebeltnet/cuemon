---
uid: Cuemon.Threading.AsyncRunAttempt
example:
- *content
---

The following example demonstrates how to log every retry scheduled by `Awaiter`. The delegate fails twice before it succeeds, and each `AsyncRunAttempt` tells which attempt was unsuccessful, why it was unsuccessful, and how long `Awaiter` waits before the next one. The successful attempt is not reported, as no retry is scheduled.

```csharp
// Program.cs
using System;
using System.IO;
using System.Threading.Tasks;
using Cuemon;
using Cuemon.Threading;

var attempts = 0;

await Awaiter.RunUntilSuccessfulOrTimeoutAsync(() =>
{
    attempts++;
    return attempts < 3
        ? Task.FromException<ConditionalValue>(new IOException($"Response {attempts} was incomplete."))
        : Task.FromResult<ConditionalValue>(new SuccessfulValue());
}, options =>
{
    options.Delay = TimeSpan.FromMilliseconds(25);
    options.MaximumAttempts = 5;
    options.RetryCallback = LogRetry;
});

Console.WriteLine($"Completed in {attempts} attempts.");

static void LogRetry(AsyncRunAttempt attempt)
{
    Console.WriteLine($"Attempt {attempt.Number} failed: {attempt.Failure.Message} Next attempt in {attempt.Delay.TotalMilliseconds} ms.");
}

// Output:
// Attempt 1 failed: Response 1 was incomplete. Next attempt in 25 ms.
// Attempt 2 failed: Response 2 was incomplete. Next attempt in 25 ms.
// Completed in 3 attempts.
```
