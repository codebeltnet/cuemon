---
uid: Cuemon.Threading
summary: *content
---
Execute parallel loops, manage concurrent regions, and apply advanced threading patterns with synchronous or asynchronous delegates. Use this namespace when you need fine-grained control over concurrent iterations, or when you need to wait for an asynchronous operation to succeed. Start with `ParallelFactory` to process a sequence or a range, with or without a result per element, or use `AdvancedParallelFactory` when the loop has custom rules or reads from a data source until it is exhausted. Use `Awaiter` to poll or retry an operation until it succeeds or a timeout is reached; `RunUntilSuccessfulOrTimeoutAsync` tells whether it succeeded, and `RunUntilSuccessfulOrTimeoutWithResultAsync` also provides its strongly typed result.

`AsyncWorkloadOptions` offers two ways to limit concurrency. By default, elements are processed in partitions of `PartitionSize`, and all elements of a partition complete before the next partition is started; choose this when elements belong together in distinct batches. Set `MaximumConcurrency` to process the next element as soon as another has completed; choose this when the duration of the work varies between elements.

The synchronous methods provide a dedicated thread for every element of a partition by default, so that work that blocks does not occupy the thread pool. For short work that does not block, set `AsyncTaskFactoryOptions.CreationOptions` to `TaskCreationOptions.None`, preferably together with `MaximumConcurrency`; otherwise, creating the threads can take longer than the work itself.

`Parallel.ForEach` of .NET is the better choice for a large number of very small synchronous work items, as it hands out many elements at a time. `ParallelFactory` complements it, and `Parallel.ForEachAsync`, with results in the order of the source, processing in distinct batches, additional arguments for the delegate, and the same API for .NET Standard 2.0.

[!INCLUDE [availability-default](../../includes/availability-default.md)]

Complements: [System.Threading namespace](https://docs.microsoft.com/en-us/dotnet/api/system.threading) 🔗

Related: [Cuemon.Extensions.Threading.Tasks namespace](/api/extensions/dotnet/Cuemon.Extensions.Threading.Tasks.html) 📘
