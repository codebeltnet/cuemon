---
uid: Cuemon.Extensions.Xml.StringExtensions
example:
- *content
---

`StringExtensions` in the `Xml` namespace provides XML escaping, unescaping, element name sanitization, and control-character removal for text content. This example starts with `"Use & < > \" ' in XML"` and calls `EscapeXml` to produce `"Use &amp; &lt; &gt; &quot; &apos; in XML"`, then round-trips back with `UnescapeXml`. It also demonstrates `SanitizeXmlElementName` on `"1st Element Name!"` to strip leading digits, spaces, and invalid punctuation (`"stElementName"`), and `SanitizeXmlElementText` to strip disallowed control characters (such as `\x01` and `\x02`), with optional CDATA section protection that removes `"]]>"` sequences. Console output displays each transformation result.

```csharp
// Program.cs
using System;
using Cuemon.Extensions.Xml;

// Escape XML special characters
var unsafeText = "Use & < > \" ' in XML";
var escaped = unsafeText.EscapeXml();
Console.WriteLine(escaped); // "Use &amp; &lt; &gt; &quot; &apos; in XML"

// Unescape XML back to original text
var unescaped = escaped.UnescapeXml();
Console.WriteLine(unescaped); // "Use & < > \" ' in XML"

// Sanitize a string for use as an XML element name
var invalidName = "1st Element Name!";
var sanitizedName = invalidName.SanitizeXmlElementName();
Console.WriteLine(sanitizedName); // "stElementName"

// Sanitize XML element text (removes disallowed control characters in U+0001..U+0019 except tab/LF/CR)
var invalidText = "Valid text \x01 with \x02 control chars";
var sanitizedText = invalidText.SanitizeXmlElementText();
Console.WriteLine(sanitizedText); // "Valid text  with  control chars"

// Sanitize XML element text with CDATA section rules (removes "]]>" sequence)
var cdataText = "text with ]]> inside";
var sanitizedCdata = cdataText.SanitizeXmlElementText(cdataSection: true);
Console.WriteLine(sanitizedCdata); // "text with  inside"
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="0be0e23d9f1868b9bf9ecd6b"><a href="~/run-actions/0be0e23d9f1868b9bf9ecd6b/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/0be0e23d9f1868b9bf9ecd6b/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
