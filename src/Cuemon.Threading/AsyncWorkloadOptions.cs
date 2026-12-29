using System;
using System.Collections.Generic;
using System.ComponentModel;
using Cuemon.Collections.Generic;

namespace Cuemon.Threading;
/// <summary>
/// Configuration options for <see cref="ParallelFactory"/>.
/// </summary>
public class AsyncWorkloadOptions : AsyncOptions
{
    private PartitionerLifetime _partitionLifetime;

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
    ///         <term><see cref="PartitionLifetime"/></term>
    ///         <description><see cref="PartitionerLifetime.Transient"/></description>
    ///     </item>
    /// </list>
    /// </remarks>
    public AsyncWorkloadOptions()
    {
        PartitionSize = 2 * Environment.ProcessorCount;
        PartitionLifetime = PartitionerLifetime.Transient;
    }

    /// <summary>
    /// Gets or sets the size of the partition to allocate work to a set of tasks.
    /// </summary>
    /// <value>The size of the partition to allocate work to a set of tasks.</value>
    public int PartitionSize { get; set; }

    /// <summary>
    /// Gets or sets for how long the enumeration of the source of a foreach loop, and thereby its resources, is kept alive. Default is <see cref="PartitionerLifetime.Transient"/>; use <see cref="PartitionerLifetime.Scoped"/> for a source that can only be read once.
    /// </summary>
    /// <value>The lifetime of the enumeration of the source of a foreach loop.</value>
    /// <exception cref="InvalidEnumArgumentException">
    /// <paramref name="value"/> is not a valid <see cref="PartitionerLifetime"/>.
    /// </exception>
    /// <remarks>Only the methods of <see cref="ParallelFactory"/> that iterate over a sequence use this value; see the remarks of <see cref="ParallelFactory"/> for the requirements and limitations of each lifetime. The initial value is not affected by <see cref="PartitionerOptions.DefaultPartitionLifetime"/>.</remarks>
    public PartitionerLifetime PartitionLifetime
    {
        get => _partitionLifetime;
        set
        {
            if (value < PartitionerLifetime.Transient || value > PartitionerLifetime.Scoped) { throw new InvalidEnumArgumentException(nameof(value), (int)value, typeof(PartitionerLifetime)); }
            _partitionLifetime = value;
        }
    }

    internal PartitionerEnumerable<TSource> CreatePartitioner<TSource>(IEnumerable<TSource> source)
    {
        var partitionSize = PartitionSize;
        Validator.ThrowIfLowerThanOrEqual(partitionSize, 0, nameof(partitionSize)); // the exception callers have always received for an invalid size
        return new PartitionerEnumerable<TSource>(source, o =>
        {
            o.PartitionSize = partitionSize;
            o.PartitionLifetime = PartitionLifetime;
        });
    }
}
