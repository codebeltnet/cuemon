---
uid: Cuemon.AspNetCore.Authentication.Basic.BasicFields
example:
- *content
---

The following example demonstrates how to build a Basic authorization header and inspect the field constants defined by `BasicFields`.

```csharp
// Program.cs
using System;
using Cuemon.AspNetCore.Authentication.Basic;

var builder = new BasicAuthorizationHeaderBuilder()
    .AddUserName("alice")
    .AddPassword("s3cret");
var header = builder.Build();

string realmField = BasicFields.Realm;
string credentialsField = BasicFields.Credentials;
Console.WriteLine($"Header: {header}");
Console.WriteLine($"Fields: {realmField}, {credentialsField}");
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="375888480ec2ba139b122e21"><a href="~/run-actions/375888480ec2ba139b122e21/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/375888480ec2ba139b122e21/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
