---
uid: Cuemon.Xml.XmlEncodingOptions
example:
- *content
---

The following example demonstrates how to configure XmlEncodingOptions to control character encoding and XML declaration behavior when writing XML documents.

```csharp
// Program.cs
using System;
using System.IO;
using System.Text;
using System.Xml;
using Cuemon.Text;
using Cuemon.Xml;

// Configure XML encoding options.
var options = new XmlEncodingOptions
{
    Encoding = Encoding.UTF8,
    Preamble = EncodingOptions.DefaultPreambleSequence,
    OmitXmlDeclaration = false
};

Console.WriteLine($"Encoding:           {options.Encoding.WebName}");          // utf-8
Console.WriteLine($"Omit XML declaration: {options.OmitXmlDeclaration}");       // False

// Write XML with explicit encoding settings honoring options.Preamble.
var settings = new XmlWriterSettings
{
    Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: options.Preamble == PreambleSequence.Keep),
    OmitXmlDeclaration = options.OmitXmlDeclaration,
    Indent = true
};

using var stream = new MemoryStream();
using (var writer = XmlWriter.Create(stream, settings))
{
    writer.WriteStartDocument();
    writer.WriteStartElement("root");
    writer.WriteElementString("value", "Hello, World!");
    writer.WriteEndElement();
    writer.WriteEndDocument();
}

Console.WriteLine(options.Encoding.GetString(stream.ToArray()));

// Write again with OmitXmlDeclaration = true
options.OmitXmlDeclaration = true;
settings.OmitXmlDeclaration = options.OmitXmlDeclaration;

using var withoutDeclStream = new MemoryStream();
using (var writer = XmlWriter.Create(withoutDeclStream, settings))
{
    writer.WriteStartElement("root");
    writer.WriteElementString("value", "Hello, World!");
    writer.WriteEndElement();
}

Console.WriteLine($"Omit XML declaration now: {options.OmitXmlDeclaration}");
Console.WriteLine(options.Encoding.GetString(withoutDeclStream.ToArray()));
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="998af82bee828b450fedbee3"><a href="~/run-actions/998af82bee828b450fedbee3/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/998af82bee828b450fedbee3/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
