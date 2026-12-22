using System;
using Cuemon.Configuration;

namespace Cuemon.Threading;
/// <summary>
/// Configuration options for <see cref="ParallelFactory"/>.
/// </summary>
public class AsyncWorkloadOptions : AsyncOptions, IValidatableParameterObject
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AsyncWorkloadOptions"/> class.
    /// </summary>
    /// <remarks>
    /// The following table shows the initial property values for an instance of <see cref="AsyncWorkloadOptions"/>.
    /// <list type="table">
    ///     <listheader>
    ///         <term>Property</term>
    ///         <description>Initial Value</description>
    ///     </listheader>
    ///     <item>
    ///         <term><see cref="PartitionSize"/></term>
    ///         <description>2 x <see cref="Environment.ProcessorCount"/></description>
    ///     </item>
    ///     <item>
    ///         <term><see cref="MaximumConcurrency"/></term>
    ///         <description>0 (work is executed one partition at a time)</description>
    ///     </item>
    /// </list>
    /// </remarks>
    public AsyncWorkloadOptions()
    {
        PartitionSize = 2 * Environment.ProcessorCount;
    }

    /// <summary>
    /// Gets or sets the size of the partition to allocate work to a set of tasks.
    /// </summary>
    /// <value>The size of the partition to allocate work to a set of tasks.</value>
    /// <remarks>All tasks of a partition run concurrently, and all of them must complete before the next partition is started. Not applicable when <see cref="MaximumConcurrency"/> is greater than 0.</remarks>
    public int PartitionSize { get; set; }

    /// <summary>
    /// Gets or sets the maximum number of elements that are processed at the same time, regardless of partitions.
    /// </summary>
    /// <value>The maximum number of elements that are processed at the same time, or 0 to execute work one partition at a time.</value>
    /// <remarks>
    /// When 0, one slow element holds back the entire next partition as specified by <see cref="PartitionSize"/>. This is the preferred choice when elements must be processed in distinct batches.<br/>
    /// When greater than 0, the next element is processed as soon as another has completed. This is the preferred choice when the duration of the work varies between elements.
    /// </remarks>
    public int MaximumConcurrency { get; set; }

    /// <summary>
    /// Determines whether the public read-write properties of this instance are in a valid state.
    /// </summary>
    /// <remarks>This method is expected to throw exceptions when one or more conditions fails to be in a valid state.</remarks>
    /// <exception cref="InvalidOperationException">
    /// <see cref="PartitionSize"/> is lower than or equal to 0 -or-
    /// <see cref="MaximumConcurrency"/> is lower than 0.
    /// </exception>
    public void ValidateOptions()
    {
        Validator.ThrowIfInvalidState(PartitionSize <= 0, $"{nameof(PartitionSize)} must be greater than 0.");
        Validator.ThrowIfInvalidState(MaximumConcurrency < 0, $"{nameof(MaximumConcurrency)} cannot be negative.");
    }
}
