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
    /// <remarks>All tasks of a partition run concurrently, and all of them must complete before the next partition is started.</remarks>
    public int PartitionSize { get; set; }

    /// <summary>
    /// Determines whether the public read-write properties of this instance are in a valid state.
    /// </summary>
    /// <remarks>This method is expected to throw exceptions when one or more conditions fails to be in a valid state.</remarks>
    /// <exception cref="InvalidOperationException">
    /// <see cref="PartitionSize"/> is lower than or equal to 0.
    /// </exception>
    public void ValidateOptions()
    {
        Validator.ThrowIfInvalidState(PartitionSize <= 0, $"{nameof(PartitionSize)} must be greater than 0.");
    }
}
