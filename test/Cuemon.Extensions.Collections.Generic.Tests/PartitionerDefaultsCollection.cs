using Cuemon.Collections.Generic;
using Xunit;

namespace Cuemon.Extensions.Collections.Generic;
/// <summary>
/// Keeps tests that change the application-wide defaults of <see cref="PartitionerOptions"/> from running in parallel with other tests.
/// </summary>
[CollectionDefinition(nameof(PartitionerDefaultsCollection), DisableParallelization = true)]
public class PartitionerDefaultsCollection
{
}
