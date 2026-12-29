using System;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Collections.Generic;
/// <summary>
/// Tests for the <see cref="PartitionerLifetime"/> enum. The behavior of each lifetime is covered by <see cref="PartitionerEnumerableTest"/>.
/// </summary>
public class PartitionerLifetimeTest : Test
{
    public PartitionerLifetimeTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void Values_ShouldBeStable() // the values are part of the binary contract
    {
        Assert.Equal(0, (int)PartitionerLifetime.Transient);
        Assert.Equal(1, (int)PartitionerLifetime.Scoped);
        Assert.Equal(2, Enum.GetValues(typeof(PartitionerLifetime)).Length);
    }

    [Fact]
    public void Default_ShouldBeTransient()
    {
        Assert.Equal(PartitionerLifetime.Transient, default(PartitionerLifetime));
    }
}
