---
uid: Cuemon.Data.TokenBuilder
example:
- *content
---

The following example demonstrates how to use <xref cref="Cuemon.Data.TokenBuilder"/> to accumulate delimited input across multiple calls until the expected number of tokens is reached, including delimiters inside quoted fields.

```csharp
// Program.cs
using System;
using Cuemon.Data;

// Accumulate a 4-token comma-delimited record where a double-quoted field spans two chunks
var builder = new TokenBuilder(',', '"', 4);

builder.Append("Alice,30,\"New York,");
Console.WriteLine($"Is valid: {builder.IsValid}");  // False
Console.WriteLine($"Current:  '{builder}'");

// Append the remaining chunk to close the quoted field and complete the token row
builder.Append(" NY\",Engineer");
Console.WriteLine($"Is valid: {builder.IsValid}");  // True
Console.WriteLine($"Complete: '{builder}'");

// TokenBuilder is used internally by DsvDataReader for multi-line quoted fields
// Delimiters inside a qualified token do not count toward the target token count
var csvBuilder = new TokenBuilder(';', '"', 3);
csvBuilder.Append("Product A;\"Description with ;");
csvBuilder.Append(" semicolon\";$49.99");

Console.WriteLine($"CSV line: '{csvBuilder}'");
Console.WriteLine($"Valid:    {csvBuilder.IsValid}");
Console.WriteLine($"Tokens:   {csvBuilder.Tokens}");
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="7eb779a5d9adf7e858678029"><a href="~/run-actions/7eb779a5d9adf7e858678029/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/7eb779a5d9adf7e858678029/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
