---
uid: Cuemon.Extensions.Runtime.HierarchyOptions
example:
- *content
---

The following example demonstrates how to configure <see cref="Cuemon.Extensions.Runtime.HierarchyOptions"/> to control the depth of object hierarchy traversal and skip specific properties.

`MaxDepth` (default 10) limits how deep every branch is traversed. `MaxCircularCalls` (default 0) limits how many times the content of an object is repeated when one of its own descendants refers back to it; this includes the source of the hierarchy, and it is counted for each branch. An object that several properties share, without referring back to itself, is included in full every time.

Before version 11.1.0 the default of `MaxCircularCalls` was 2. Setting it to 2 is still supported, but does not restore the earlier result, because calls were then counted across the entire hierarchy and the source was not counted. Objects that refer to each other can produce a considerably larger hierarchy with a higher value, and neither option limits the total number of nodes.

```csharp
// Program.cs
using System;
using System.Linq;
using Cuemon.Extensions.Runtime;

var source = new
{
    Name = "Root",
    Value = 42,
    Nested = new
    {
        Deep = new
        {
            Deeper = "found"
        }
    }
};

// Limit depth to 1 and skip the Value property
var options = new HierarchyOptions
{
    MaxDepth = 1,
    SkipProperty = p => p.Name == "Value"
};

var hierarchy = Hierarchy.GetObjectHierarchy(source, o =>
{
    o.MaxDepth = options.MaxDepth;
    o.SkipProperty = options.SkipProperty;
});

var root = hierarchy;
Console.WriteLine($"Root type: {root.InstanceType.Name}"); // Anonymous type

var children = root.GetChildren().ToList();
Console.WriteLine($"Children count: {children.Count}"); // 2 (Name and Nested; Value skipped)
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="41cbeb89779372c477fdc3b0"><a href="~/run-actions/41cbeb89779372c477fdc3b0/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/41cbeb89779372c477fdc3b0/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
