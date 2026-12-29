using System;
using System.ComponentModel;
using Cuemon.Configuration;

namespace Cuemon.Collections.Generic;
/// <summary>
/// Configuration options for <see cref="PartitionerEnumerable{T}"/> and <see cref="PartitionerCollection{T}"/>.
/// </summary>
/// <seealso cref="IValidatableParameterObject"/>
public class PartitionerOptions : IValidatableParameterObject
{
    private static int DefaultSizeValue = 128;
    private static PartitionerLifetime DefaultLifetimeValue = PartitionerLifetime.Transient;

    /// <summary>
    /// Gets or sets the default number of elements per partition of <see cref="PartitionerOptions"/>. Default is 128.
    /// </summary>
    /// <value>The default number of elements per partition.</value>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="value"/> is lower than or equal to 0.
    /// </exception>
    /// <remarks>
    /// Intended to be configured once, when the application starts; access is not synchronized. The value is captured by new instances of <see cref="PartitionerOptions"/> and does not affect existing instances, nor members that specify a size of their own.<br/>
    /// Warning: changing this value should be thought through carefully as it can change the behavior you have come to expect. Consider using local adjustment instead.
    /// </remarks>
    public static int DefaultPartitionSize
    {
        get => DefaultSizeValue;
        set
        {
            Validator.ThrowIfLowerThanOrEqual(value, 0, nameof(value));
            DefaultSizeValue = value;
        }
    }

    /// <summary>
    /// Gets or sets the default lifetime of <see cref="PartitionerOptions"/>. Default is <see cref="PartitionerLifetime.Transient"/>.
    /// </summary>
    /// <value>The default lifetime of the enumeration of a source.</value>
    /// <exception cref="InvalidEnumArgumentException">
    /// <paramref name="value"/> is not a valid <see cref="PartitionerLifetime"/>.
    /// </exception>
    /// <remarks>
    /// Intended to be configured once, when the application starts; access is not synchronized. The value is captured by new instances of <see cref="PartitionerOptions"/> and does not affect existing instances, nor members that specify a lifetime of their own.<br/>
    /// Warning: changing this value should be thought through carefully as it can change the behavior you have come to expect. With <see cref="PartitionerLifetime.Scoped"/>, every partitioner that relies on the default has to be disposed when its remaining partitions are abandoned. Consider using local adjustment instead.
    /// </remarks>
    public static PartitionerLifetime DefaultPartitionLifetime
    {
        get => DefaultLifetimeValue;
        set
        {
            if (!IsValid(value)) { throw new InvalidEnumArgumentException(nameof(value), (int)value, typeof(PartitionerLifetime)); }
            DefaultLifetimeValue = value;
        }
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PartitionerOptions"/> class.
    /// </summary>
    /// <remarks>
    /// The following table shows the initial property values for an instance of <see cref="PartitionerOptions"/>.
    /// <list type="table">
    ///     <listheader>
    ///         <term>Property</term>
    ///         <description>Initial Value</description>
    ///     </listheader>
    ///     <item>
    ///         <term><see cref="PartitionSize"/></term>
    ///         <description><see cref="DefaultPartitionSize"/></description>
    ///     </item>
    ///     <item>
    ///         <term><see cref="PartitionLifetime"/></term>
    ///         <description><see cref="DefaultPartitionLifetime"/></description>
    ///     </item>
    /// </list>
    /// </remarks>
    public PartitionerOptions()
    {
        PartitionSize = DefaultPartitionSize;
        PartitionLifetime = DefaultPartitionLifetime;
    }

    /// <summary>
    /// Gets or sets the number of elements per partition.
    /// </summary>
    /// <value>The number of elements per partition.</value>
    public int PartitionSize { get; set; }

    /// <summary>
    /// Gets or sets for how long the enumeration of the source, and thereby its resources, is kept alive. Use <see cref="PartitionerLifetime.Scoped"/> for a source that can only be read once.
    /// </summary>
    /// <value>The lifetime of the enumeration of the source.</value>
    public PartitionerLifetime PartitionLifetime { get; set; }

    /// <summary>
    /// Determines whether the public read-write properties of this instance are in a valid state.
    /// </summary>
    /// <remarks>This method is expected to throw exceptions when one or more conditions fails to be in a valid state.</remarks>
    /// <exception cref="InvalidOperationException">
    /// <see cref="PartitionSize"/> is lower than or equal to 0 - or -
    /// <see cref="PartitionLifetime"/> is not a valid <see cref="PartitionerLifetime"/>.
    /// </exception>
    public virtual void ValidateOptions()
    {
        Validator.ThrowIfInvalidState(PartitionSize <= 0);
        Validator.ThrowIfInvalidState(!IsValid(PartitionLifetime));
    }

    internal static Action<PartitionerOptions> FromPartitionSize(int partitionSize) // the contract of the constructors that accept a size: unaffected by the application-wide defaults
    {
        Validator.ThrowIfLowerThanOrEqual(partitionSize, 0, nameof(partitionSize));
        return o =>
        {
            o.PartitionSize = partitionSize;
            o.PartitionLifetime = PartitionerLifetime.Transient;
        };
    }

    private static bool IsValid(PartitionerLifetime lifetime)
    {
        return lifetime == PartitionerLifetime.Transient || lifetime == PartitionerLifetime.Scoped;
    }
}
