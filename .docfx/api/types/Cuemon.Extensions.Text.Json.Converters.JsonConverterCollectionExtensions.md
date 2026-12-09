---
uid: Cuemon.Extensions.Text.Json.Converters.JsonConverterCollectionExtensions
example:
- *content
---

`JsonConverterCollectionExtensions` provides fluent extension methods for building a `List<JsonConverter>` with specialized converters and applying them to a `JsonFormatter`. This example calls `AddDateTimeConverter`, `AddStringEnumConverter`, `AddStringFlagsEnumConverter`, `AddExceptionConverter`, `AddFailureConverter`, `AddTransientFaultExceptionConverter`, `AddExceptionDescriptorConverterOf<ExceptionDescriptor>`, and `AddDataPairConverter` to register each converter, then demonstrates `RemoveAllOf<DataPair>()` and `RemoveAllOf(typeof(Exception))` to remove registered converters by type. The converter list is applied to a `JsonFormatter` with `CamelCase` naming policy to serialize an anonymous person object. Console output displays the converter count before/after removal and the resulting JSON.

```csharp
// Program.cs
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Cuemon;
using Cuemon.Diagnostics;
using Cuemon.Extensions.Text.Json.Converters;
using Cuemon.Extensions.Text.Json.Formatters;

var converters = new List<JsonConverter>();
converters.AddDateTimeConverter("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
converters.AddStringEnumConverter();
converters.AddStringFlagsEnumConverter();
converters.AddExceptionConverter(true, false);
converters.AddFailureConverter();
converters.AddTransientFaultExceptionConverter();
converters.AddExceptionDescriptorConverterOf<ExceptionDescriptor>(
    o => o.SensitivityDetails = FaultSensitivityDetails.All);
converters.AddDataPairConverter();

Console.WriteLine($"Registered converters: {converters.Count}");
converters.RemoveAllOf<DataPair>();
converters.RemoveAllOf(typeof(Exception));
Console.WriteLine($"After removals: {converters.Count}");

var formatter = new JsonFormatter(o =>
{
    o.Settings.TypeInfoResolver = new DefaultJsonTypeInfoResolver();
    o.Settings.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    foreach (var converter in converters)
    {
        o.Settings.Converters.Add(converter);
    }
});

var person = new { FullName = "Alice Johnson", BirthDate = new DateTime(1990, 6, 15) };
using var jsonStream = formatter.Serialize(person);
jsonStream.Position = 0;
using var reader = new StreamReader(jsonStream);
string json = reader.ReadToEnd();
Console.WriteLine(json);
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="5cec05ac280b75f14738baeb"><a href="~/run-actions/5cec05ac280b75f14738baeb/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/5cec05ac280b75f14738baeb/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
