---
uid: Cuemon.Reflection.TypeNameOptions
example:
- *content
---

The following example demonstrates how to use `TypeNameOptions` to control the friendly name output of a `Type`.

```csharp
// Program.cs
using System;
using Cuemon;
using Cuemon.Reflection;

Type type = typeof(Console);

string friendlyName = Decorator.Enclose(type).ToFriendlyName((TypeNameOptions options) =>
{
    options.FullName = true;
    options.ExcludeGenericArguments = false;
});
// friendlyName == "System.Console"
Console.WriteLine(friendlyName);

friendlyName = Decorator.Enclose(type).ToFriendlyName(o =>
{
    o.FullName = false;
});
// friendlyName == "Console"
Console.WriteLine(friendlyName);
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="26f021acedbc66b1f9a3cabc"><a href="~/run-actions/26f021acedbc66b1f9a3cabc/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/26f021acedbc66b1f9a3cabc/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
