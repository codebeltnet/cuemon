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

// Write XML using the configured options.Encoding and apply options.Preamble.
var settings = new XmlWriterSettings
{
    Encoding = options.Encoding,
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

byte[] xmlBytes = options.Preamble == PreambleSequence.Remove
    ? ByteOrderMark.Remove(stream.ToArray(), options.Encoding)
    : stream.ToArray();
Console.WriteLine(options.Encoding.GetString(xmlBytes));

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

byte[] withoutDeclBytes = options.Preamble == PreambleSequence.Remove
    ? ByteOrderMark.Remove(withoutDeclStream.ToArray(), options.Encoding)
    : withoutDeclStream.ToArray();
Console.WriteLine($"Omit XML declaration now: {options.OmitXmlDeclaration}");
Console.WriteLine(options.Encoding.GetString(withoutDeclBytes));
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="1c54cd1d08fe0dba8c0a411c"><a href="~/run-actions/1c54cd1d08fe0dba8c0a411c/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/1c54cd1d08fe0dba8c0a411c/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
