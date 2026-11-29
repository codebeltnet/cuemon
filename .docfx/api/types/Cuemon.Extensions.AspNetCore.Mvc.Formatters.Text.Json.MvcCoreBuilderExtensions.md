---
uid: Cuemon.Extensions.AspNetCore.Mvc.Formatters.Text.Json.MvcCoreBuilderExtensions
example:
- *content
---

The following example demonstrates how to register JSON serialization formatters on an <xref cref="Microsoft.AspNetCore.Mvc.IMvcCoreBuilder"/> using the <xref cref="Cuemon.Extensions.AspNetCore.Mvc.Formatters.Text.Json.MvcCoreBuilderExtensions"/> extension methods and resolves `IOptions<MvcOptions>`, `IOptions<JsonFormatterOptions>`, and the JSON exception response formatter to verify the configuration.

```csharp
// Program.cs
using System;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Cuemon.AspNetCore.Diagnostics;
using Cuemon.Extensions.AspNetCore.Diagnostics;
using Cuemon.Extensions.AspNetCore.Mvc.Formatters.Text.Json;
using Cuemon.Extensions.Text.Json.Formatters;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

var services = new ServiceCollection();
services.AddLogging();
services.AddFaultDescriptorOptions();
var builder = services.AddMvcCore();

builder.AddJsonFormattersOptions(options =>
{
    options.Settings.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    options.Settings.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
});

builder.AddJsonFormatters();

using var provider = services.BuildServiceProvider();
var mvcOptions = provider.GetRequiredService<IOptions<MvcOptions>>().Value;
var jsonOptions = provider.GetRequiredService<IOptions<JsonFormatterOptions>>().Value;
var exceptionFormatter = provider.GetRequiredService<HttpExceptionDescriptorResponseFormatter<JsonFormatterOptions>>();

Console.WriteLine($"Has JSON input formatter: {mvcOptions.InputFormatters.OfType<JsonSerializationInputFormatter>().Any()}");
Console.WriteLine($"Has JSON output formatter: {mvcOptions.OutputFormatters.OfType<JsonSerializationOutputFormatter>().Any()}");
Console.WriteLine($"CamelCase: {jsonOptions.Settings.PropertyNamingPolicy == JsonNamingPolicy.CamelCase}, DefaultIgnoreCondition: {jsonOptions.Settings.DefaultIgnoreCondition}");
Console.WriteLine($"Exception formatter resolved: {exceptionFormatter is not null}");
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="e13093812ef1eac449676475"><a href="~/run-actions/e13093812ef1eac449676475/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/e13093812ef1eac449676475/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
