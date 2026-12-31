---
uid: Cuemon.Threading
summary: *content
---
Execute parallel loops, manage concurrent regions, and apply advanced threading patterns with synchronous or asynchronous delegates. Use this namespace when you need fine-grained control over concurrent iterations. Start with `ParallelLoop` for synchronous parallelism or `AsyncParallelLoop` for asynchronous patterns with cancellation, throttling, and aggregation.

Use `Awaiter` to repeat an asynchronous operation until it succeeds or its retry window closes. Choose `RunUntilSuccessfulOrTimeoutWithResultAsync` when you need the typed result afterwards, and `RunUntilSuccessfulOrTimeoutAsync` when it only matters whether the operation succeeded. `AsyncRunOptions` configures the timeout, the delay and the number of attempts, which exceptions are worth a retry (`ExceptionFilter`), and a callback for every scheduled retry (`RetryCallback`).

[!INCLUDE [availability-default](../../includes/availability-default.md)]

Complements: [System.Threading namespace](https://docs.microsoft.com/en-us/dotnet/api/system.threading) 🔗

Related: [Cuemon.Extensions.Threading.Tasks namespace](/api/extensions/dotnet/Cuemon.Extensions.Threading.Tasks.html) 📘
