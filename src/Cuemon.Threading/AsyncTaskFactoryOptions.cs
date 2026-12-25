using System;
using System.Threading.Tasks;

namespace Cuemon.Threading;
/// <summary>
/// Configuration options for <see cref="ParallelFactory"/>.
/// </summary>
public class AsyncTaskFactoryOptions : AsyncWorkloadOptions
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AsyncTaskFactoryOptions"/> class.
    /// </summary>
    /// <remarks>
    /// The following table shows the initial property values for an instance of <see cref="AsyncTaskFactoryOptions"/>.
    /// <list type="table">
    ///     <listheader>
    ///         <term>Property</term>
    ///         <description>Initial Value</description>
    ///     </listheader>
    ///     <item>
    ///         <term><see cref="AsyncWorkloadOptions.PartitionSize"/></term>
    ///         <description>2 x <see cref="Environment.ProcessorCount"/></description>
    ///     </item>
    ///     <item>
    ///         <term><see cref="AsyncWorkloadOptions.MaximumConcurrency"/></term>
    ///         <description>0 (work is executed one partition at a time)</description>
    ///     </item>
    ///     <item>
    ///         <term><see cref="Scheduler"/></term>
    ///         <description><see cref="TaskScheduler.Current"/></description>
    ///     </item>
    ///     <item>
    ///         <term><see cref="CreationOptions"/></term>
    ///         <description><see cref="TaskCreationOptions.LongRunning"/></description>
    ///     </item>
    /// </list>
    /// </remarks>
    public AsyncTaskFactoryOptions()
    {
        CreationOptions = TaskCreationOptions.LongRunning;
        Scheduler = TaskScheduler.Current;
    }

    /// <summary>
    /// Gets or sets the <see cref="TaskCreationOptions"/> used to create the task.
    /// </summary>
    /// <value>The <see cref="TaskCreationOptions"/> used to create the task.</value>
    /// <remarks>
    /// The initial value, <see cref="TaskCreationOptions.LongRunning"/>, provides a dedicated thread per task, so that work that blocks does not occupy the thread pool. When elements are processed in partitions, this is a new thread per element.<br/>
    /// Use <see cref="TaskCreationOptions.None"/> to run on the thread pool instead. This is the preferred choice when the work of an element is short and does not block, as it could otherwise take less time than the creation of its thread.
    /// </remarks>
    public TaskCreationOptions CreationOptions { get; set; }

    /// <summary>
    /// Gets or sets the <see cref="TaskScheduler"/> that is used to schedule the task.
    /// </summary>
    /// <value>The <see cref="TaskScheduler"/> that is used to schedule the task.</value>
    public TaskScheduler Scheduler { get; set; }
}
