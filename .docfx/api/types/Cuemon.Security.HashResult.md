---
uid: Cuemon.Security.HashResult
example:
- *content
---

The following example demonstrates how to create a `HashResult` from a computed hash value and convert it to different string representations. The bytes stand in for the output of any hash algorithm, such as SHA-256, hence no further setup is required. The outcome is the same value in the formats that are most common for storing or transmitting a checksum: hexadecimal, Base64, and URL-safe Base64.

```csharp
using System;
using Cuemon.Security;

namespace MyApp.Examples;

public class HashResultExample
{
    public static void Main()
    {
        // Simulate a computed hash value (e.g., from any hash algorithm).
        byte[] hashBytes = { 0xdf, 0xfd, 0x60, 0x21, 0xbb, 0x2b, 0xd5, 0xb0, 0xaf, 0x67, 0x62, 0x90, 0x80, 0x9e, 0xc3, 0xa5, 0x31, 0x91, 0xdd, 0x81, 0xc7, 0xf7, 0x0a, 0x4b, 0x28, 0x68, 0x8a, 0x36, 0x21, 0x82, 0x98, 0x6f };

        var hashResult = new HashResult(hashBytes);

        // Check if the hash has a value
        Console.WriteLine("HasValue: {0}", hashResult.HasValue);

        // Convert to various string formats
        Console.WriteLine("Hex: {0}", hashResult.ToHexadecimalString());
        Console.WriteLine("Base64: {0}", hashResult.ToBase64String());
        Console.WriteLine("Url-safe Base64: {0}", hashResult.ToUrlEncodedBase64String());

        // Default ToString() returns hexadecimal
        Console.WriteLine("ToString: {0}", hashResult.ToString());

        // Output:
        // HasValue: True
        // Hex: dffd6021bb2bd5b0af676290809ec3a53191dd81c7f70a4b28688a362182986f
        // Base64: 3/1gIbsr1bCvZ2KQgJ7DpTGR3YHH9wpLKGiKNiGCmG8=
        // Url-safe Base64: 3_1gIbsr1bCvZ2KQgJ7DpTGR3YHH9wpLKGiKNiGCmG8
        // ToString: dffd6021bb2bd5b0af676290809ec3a53191dd81c7f70a4b28688a362182986f

}
}

```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="bafa13dc7f0bff3268cab954"><a href="~/run-actions/bafa13dc7f0bff3268cab954/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/bafa13dc7f0bff3268cab954/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->

`Equals` does not consider the content of a hash result, hence it is not suitable for comparing a computed value with one that is received. The following example uses `FixedTimeEquals` to verify a signature that is received as text. It compares the content, and as the time spent does not disclose where two signatures differ, it is safe to use for a value that is provided by an untrusted party. The last line shows the uppercase representation that some protocols require.

```csharp
// Program.cs
using System;
using System.Text;
using Cuemon;
using Cuemon.Security;
using Cuemon.Security.Cryptography;

var signer = KeyedHashFactory.CreateHmacCryptoSha256(Encoding.UTF8.GetBytes("a shared secret"));
var signature = new HashResult(Convert.FromHexString("c809eda7824916dbc9a0d1d329b900084a4d66bacf977245c971d7060c653137"));

Console.WriteLine($"amount=100 is authentic: {signer.ComputeHash("amount=100").FixedTimeEquals(signature)}");
Console.WriteLine($"amount=999 is authentic: {signer.ComputeHash("amount=999").FixedTimeEquals(signature)}");
Console.WriteLine(signature.ToHexadecimalString(CasingMethod.UpperCase));

// Output:
// amount=100 is authentic: True
// amount=999 is authentic: False
// C809EDA7824916DBC9A0D1D329B900084A4D66BACF977245C971D7060C653137
```
