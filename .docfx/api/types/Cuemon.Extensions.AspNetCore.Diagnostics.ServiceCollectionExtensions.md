---
uid: Cuemon.Extensions.AspNetCore.Diagnostics.ServiceCollectionExtensions
example:
- *content
---

The following example demonstrates how to use the <xref:Cuemon.Extensions.AspNetCore.Diagnostics.ServiceCollectionExtensions> extension methods to configure diagnostics and fault handling in an ASP.NET Core application.

```csharp
// Program.cs
using System;
using Cuemon.AspNetCore.Diagnostics;
using Cuemon.Diagnostics;
using Cuemon.Extensions.AspNetCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

var services = new ServiceCollection();
services.AddServerTimingOptions(options =>
{
    options.TimeMeasureCompletedThreshold = TimeSpan.FromMilliseconds(50);
});
services.AddServerTiming();

services.AddExceptionDescriptorOptions(options =>
{
    options.SensitivityDetails = FaultSensitivityDetails.None;
});
services.AddFaultDescriptorOptions(options =>
{
    options.SensitivityDetails = FaultSensitivityDetails.All;
    options.RootHelpLink = new Uri("https://example.com/help");
});

services.PostConfigureAllExceptionDescriptorOptions(options =>
{
    options.SensitivityDetails = FaultSensitivityDetails.FailureWithStackTrace;
});

using var provider = services.BuildServiceProvider();
var serverTiming = provider.GetRequiredService<IOptions<ServerTimingOptions>>().Value;
var serverTimingService = provider.GetRequiredService<IServerTiming>();
var fault = provider.GetRequiredService<IOptions<FaultDescriptorOptions>>().Value;
var exception = provider.GetRequiredService<IOptions<ExceptionDescriptorOptions>>().Value;

Console.WriteLine($"ServerTiming resolved: {serverTimingService is not null}, Threshold: {serverTiming.TimeMeasureCompletedThreshold.TotalMilliseconds}ms");
Console.WriteLine($"Fault SensitivityDetails: {fault.SensitivityDetails}, RootHelpLink: {fault.RootHelpLink}");
Console.WriteLine($"Exception SensitivityDetails: {exception.SensitivityDetails}");
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="4932a6328ebb7e9a3319c254"><a href="~/run-actions/4932a6328ebb7e9a3319c254/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/4932a6328ebb7e9a3319c254/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
