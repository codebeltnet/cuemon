---
uid: Cuemon.Collections.Generic.PartitionerLifetime
example:
- *content
---

Choose the lifetime by what the sequence can do. `Transient`, the default, enumerates the sequence again for each partition and releases it in between. `Scoped` enumerates it a single time and keeps it open until the end is found, the sequence fails, or the partitioner is disposed; wrap a `Scoped` partitioner in `using` so its enumerator is released if remaining partitions are abandoned.

The first part of the example iterates a sequence that reports when it is opened, read and closed. With `Transient`, the sequence is always closed when a batch is processed, so a file could be moved or a lock taken at that point; the price is repeated enumeration (every line in this three-line sequence is read twice). With `Scoped`, each element is read once, but the sequence is still open while the first batch is processed.

The second part empties a queue. A message that has left the queue cannot be read again, so `Transient` loses three of the five messages without an exception, while `Scoped` provides them all. For the loops of <xref:Cuemon.Threading.ParallelFactory>, the same choice is made with `AsyncWorkloadOptions.PartitionLifetime`.

```csharp
// Program.cs
using System;
using System.Collections.Generic;
using System.Linq;
using Cuemon.Collections.Generic;

Console.WriteLine("Transient, stable sequence");
Process(ReadLog(), PartitionerLifetime.Transient);

Console.WriteLine("Scoped, stable sequence");
Process(ReadLog(), PartitionerLifetime.Scoped);

Console.WriteLine("Transient, queue");
Process(Drain(new Queue<string>(new[] { "a", "b", "c", "d", "e" })), PartitionerLifetime.Transient);

Console.WriteLine("Scoped, queue");
Process(Drain(new Queue<string>(new[] { "a", "b", "c", "d", "e" })), PartitionerLifetime.Scoped);

static void Process(IEnumerable<string> source, PartitionerLifetime lifetime)
{
    using (var batches = new PartitionerEnumerable<string>(source, o =>
    {
        o.PartitionSize = 2;
        o.PartitionLifetime = lifetime;
    }))
    {
        while (batches.HasPartitions)
        {
            var batch = batches.ToList();
            Console.WriteLine($"  process [{string.Join(", ", batch)}]");
        }
    }
}

static IEnumerable<string> ReadLog()
{
    Console.WriteLine("  open");
    try
    {
        foreach (var line in new[] { "a", "b", "c" })
        {
            Console.WriteLine($"  read {line}");
            yield return line;
        }
    }
    finally
    {
        Console.WriteLine("  close");
    }
}

static IEnumerable<string> Drain(Queue<string> queue)
{
    while (queue.Count > 0) { yield return queue.Dequeue(); }
}

// Output:
// Transient, stable sequence
//   open
//   read a
//   read b
//   read c
//   close
//   process [a, b]
//   open
//   read a
//   read b
//   read c
//   close
//   process [c]
// Scoped, stable sequence
//   open
//   read a
//   read b
//   process [a, b]
//   read c
//   close
//   process [c]
// Transient, queue
//   process [a, b]
//   process []
// Scoped, queue
//   process [a, b]
//   process [c, d]
//   process [e]
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="0fe5fdeb3576d771e59efc6c"><a href="~/run-actions/0fe5fdeb3576d771e59efc6c/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/0fe5fdeb3576d771e59efc6c/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
