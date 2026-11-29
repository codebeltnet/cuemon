---
uid: Cuemon.Extensions.Xml.XmlCopyOptions
example:
- *content
---

The following example demonstrates how to use <xref:Cuemon.Extensions.Xml.XmlCopyOptions> with `XmlReaderExtensions.ToStream` to configure <see cref="T:System.Xml.XmlWriter"/> settings when copying XML content.

```csharp
// Program.cs
using System;
using System.IO;
using System.Xml;
using Cuemon.Extensions.Xml;
using MyApp.Examples;

new XmlCopyOptionsExample().CopyXmlWithCustomSettings();

namespace MyApp.Examples
{
    public class XmlCopyOptionsExample
    {
        public void CopyXmlWithCustomSettings()
        {
            string input = @"<root><item id=""1"">text</item></root>";

            using var reader = XmlReader.Create(new StringReader(input));
            using var copied = reader.ToStream((XmlCopyOptions options) =>
            {
                options.WriterSettings = settings =>
                {
                    settings.Indent = true;
                    settings.IndentChars = "  ";
                    settings.OmitXmlDeclaration = false;
                    settings.NewLineOnAttributes = false;
                };
            });
            using var streamReader = new StreamReader(copied);
            Console.WriteLine(streamReader.ReadToEnd());
        }
    }
}
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="cc33eb61526fb0083451c66b"><a href="~/run-actions/cc33eb61526fb0083451c66b/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/cc33eb61526fb0083451c66b/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
