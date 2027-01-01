---
uid: Cuemon.Collections.Generic.PartitionerOptions
example:
- *content
---

`PartitionerOptions` configures a single partitioner through the `setup` delegate, and new partitioners through its static defaults (`DefaultPartitionSize`, initially `128`, and `DefaultPartitionLifetime`, initially `PartitionerLifetime.Transient`). Assign the defaults once, when the application starts; an invalid `DefaultPartitionSize` (`<= 0`) throws `ArgumentOutOfRangeException` and an undefined `DefaultPartitionLifetime` throws `InvalidEnumArgumentException`. A partitioner captures the values that apply when it is created: a later change of the defaults does not affect it, and a value specified by `setup` always takes precedence.

A `setup` delegate can be shared by partitioners that need the same configuration, as `exports` in the following example. Be careful with `PartitionerLifetime.Scoped` as the default: every partitioner that relies on it must be disposed if its remaining partitions are abandoned.

```csharp
// Program.cs
using System;
using System.Linq;
using Cuemon.Collections.Generic;

PartitionerOptions.DefaultPartitionSize = 50; // when the application starts

var customers = Enumerable.Range(1, 120).ToList();
Action<PartitionerOptions> exports = o =>
{
    o.PartitionSize = 100;
    o.PartitionLifetime = PartitionerLifetime.Scoped;
};

Report("Default", new PartitionerCollection<int>(customers));
Report("Lifetime only", new PartitionerCollection<int>(customers, o => o.PartitionLifetime = PartitionerLifetime.Scoped));
Report("Export", new PartitionerCollection<int>(customers, exports));

static void Report(string name, PartitionerCollection<int> partitioner)
{
    using (partitioner)
    {
        Console.WriteLine($"{name}: {partitioner.PartitionsCount} partitions of up to {partitioner.PartitionSize}, {partitioner.PartitionLifetime}");
    }
}

// Output:
// Default: 3 partitions of up to 50, Transient
// Lifetime only: 3 partitions of up to 50, Scoped
// Export: 2 partitions of up to 100, Scoped
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="a584b0a3ad10122e98e128c7"><a href="~/run-actions/a584b0a3ad10122e98e128c7/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/a584b0a3ad10122e98e128c7/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->

The overloads that accept the size as an integer — including `EnumerableExtensions.Chunk` — are obsolete. They keep working, always use `PartitionerLifetime.Transient`, and are not affected by the static defaults. To migrate, move the size to `setup` (and migrate `EnumerableExtensions.Chunk` to `ToPartitioner`, noting that `EnumerableExtensions.ToPartitioner` treats a `null` sequence as empty whereas `Chunk` throws `ArgumentNullException`). State the lifetime as well if the application changes `DefaultPartitionLifetime` and the code depends on `Transient`. An invalid size is then reported as an `ArgumentException` for `setup`, instead of an `ArgumentOutOfRangeException` for the size.

```csharp
// Program.cs
using System;
using System.Collections.Generic;
using System.Linq;
using Cuemon.Collections.Generic;
using Cuemon.Extensions.Collections.Generic;

IEnumerable<int> numbers = Enumerable.Range(1, 5);
ICollection<int> collection = numbers.ToList();

// Before: new PartitionerEnumerable<int>(numbers, 2)
var enumerable = new PartitionerEnumerable<int>(numbers, o => o.PartitionSize = 2);

// Before: collection.ToPartitioner(2)
var partitioner = collection.ToPartitioner(o => o.PartitionSize = 2);

// Before: EnumerableExtensions.Chunk(numbers, 2)
var chunks = numbers.ToPartitioner(o =>
{
    o.PartitionSize = 2;
    o.PartitionLifetime = PartitionerLifetime.Transient; // regardless of the default
});

Console.WriteLine(string.Join(", ", enumerable));
Console.WriteLine(string.Join(", ", partitioner));
Console.WriteLine(string.Join(", ", chunks));

try
{
    numbers.ToPartitioner(o => o.PartitionSize = 0);
}
catch (ArgumentException e)
{
    Console.WriteLine($"Rejected: {e.ParamName}");
}

// Output:
// 1, 2
// 1, 2
// 1, 2
// Rejected: setup
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="edc3220ce2366384ef1a5de7"><a href="~/run-actions/edc3220ce2366384ef1a5de7/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/edc3220ce2366384ef1a5de7/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
