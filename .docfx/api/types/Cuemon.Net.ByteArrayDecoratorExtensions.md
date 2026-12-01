---
uid: Cuemon.Net.ByteArrayDecoratorExtensions
example:
- *content
---

`ByteArrayDecoratorExtensions` in the `Net` namespace provides URL-encoding extension methods on `Decorator.Enclose` for byte arrays with partial encoding and custom encoding support. This example creates UTF-8 bytes from `"hello world & more <stuff>"` and calls `UrlEncode(0, data.Length)` producing `"hello+world+%26+more+%3cstuff%3e"`, then demonstrates partial encoding on the first 5 bytes of `"a & b & c"` producing `"a+%26+b"`. It also shows custom UTF-32 encoding and empty array handling where `Array.Empty<byte>()` returns an encoded array of length `0`. Console output displays each encoded result.

```csharp
// Program.cs
using System;
using System.Text;
using Cuemon;
using Cuemon.Net;
using Cuemon.Text;

// Create bytes containing characters that need URL encoding
byte[] data = Encoding.UTF8.GetBytes("hello world & more <stuff>");

// URL-encode the entire byte array
byte[] encoded = Decorator.Enclose(data).UrlEncode(0, data.Length);
string encodedString = Encoding.ASCII.GetString(encoded);
Console.WriteLine(encodedString); // "hello+world+%26+more+%3cstuff%3e"

// Encode only a portion of the byte array
byte[] partial = Encoding.UTF8.GetBytes("a & b & c");
byte[] encodedPartial = Decorator.Enclose(partial).UrlEncode(position: 0, bytesToRead: 5);
string partialString = Encoding.ASCII.GetString(encodedPartial);
Console.WriteLine(partialString); // "a+%26+b" (only first 5 bytes encoded)

// Encode with custom encoding options
byte[] utf32Data = Encoding.UTF32.GetBytes("hello");
byte[] utf32Encoded = Decorator.Enclose(utf32Data).UrlEncode(0, utf32Data.Length, o =>
{
    o.Encoding = Encoding.UTF32;
});
Console.WriteLine(Convert.ToHexString(utf32Encoded));

// Handle empty byte arrays
byte[] empty = Array.Empty<byte>();
byte[] emptyEncoded = Decorator.Enclose(empty).UrlEncode(0, 0);
Console.WriteLine(emptyEncoded.Length); // 0
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="afef8338883451ce8185529e"><a href="~/run-actions/afef8338883451ce8185529e/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/afef8338883451ce8185529e/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
