using System;

namespace Cuemon.Threading;
/// <summary>
/// Provides a factory based way to encapsulate and re-use existing code while adding support for typically long-running parallel loops and regions.
/// </summary>
/// <remarks>
/// The source is read once, and no further ahead than what is about to be processed. The work in progress is limited by either <see cref="AsyncWorkloadOptions.PartitionSize"/> or <see cref="AsyncWorkloadOptions.MaximumConcurrency"/>; an <see cref="ArgumentException"/> is thrown if these are not in a valid state.<br/>
/// A synchronous loop processes all elements, also when some of them fail, and then throws an <see cref="AggregateException"/>. When canceled, it stops reading the source, waits for the work in progress, and includes an <see cref="OperationCanceledException"/> in the <see cref="AggregateException"/>.<br/>
/// An asynchronous loop stops reading the source when an element fails or when canceled, waits for the work in progress, and then surfaces the exception.<br/>
/// A loop that provides a result does so in the order of the source.
/// </remarks>
public static partial class ParallelFactory
{
}
