---
uid: Cuemon.Security.Cryptography.KeyedCryptoAlgorithm
example:
- *content
---

`KeyedCryptoAlgorithm` is an enumeration that selects an HMAC algorithm (SHA-256, SHA-384, SHA-512, SHA-1, or MD5) for keyed hashing operations. This example computes HMAC hashes for each algorithm using `KeyedHashFactory.CreateHmacCrypto` with a shared key and `"The quick brown fox jumps over the lazy dog"`, selects `KeyedCryptoAlgorithm.HmacSha384` dynamically, and confirms `HmacSha256 == 0`. Console output displays each hex hash and the selected algorithm result.

```csharp
// Program.cs
using System;
using System.Text;
using Cuemon.Security.Cryptography;

byte[] key = Encoding.UTF8.GetBytes("my-secret-key");
byte[] data = Encoding.UTF8.GetBytes("The quick brown fox jumps over the lazy dog");

foreach (var alg in new[]
{
    KeyedCryptoAlgorithm.HmacSha256,
    KeyedCryptoAlgorithm.HmacSha384,
    KeyedCryptoAlgorithm.HmacSha512,
    KeyedCryptoAlgorithm.HmacSha1,
    KeyedCryptoAlgorithm.HmacMd5
})
{
    var hash = KeyedHashFactory.CreateHmacCrypto(key, alg).ComputeHash(data);
    Console.WriteLine($"{alg}: {hash.ToHexadecimalString()}");
}

KeyedCryptoAlgorithm selected = KeyedCryptoAlgorithm.HmacSha384;
var selectedHash = KeyedHashFactory.CreateHmacCrypto(key, selected).ComputeHash(data);
Console.WriteLine($"Selected HMAC algorithm: {selected} ({selectedHash.GetBytes().Length * 8} bits)");
Console.WriteLine($"HmacSha256 == 0: {KeyedCryptoAlgorithm.HmacSha256 == (KeyedCryptoAlgorithm)0}");
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="a0521fa4aa4b862b564a2545"><a href="~/run-actions/a0521fa4aa4b862b564a2545/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/a0521fa4aa4b862b564a2545/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
