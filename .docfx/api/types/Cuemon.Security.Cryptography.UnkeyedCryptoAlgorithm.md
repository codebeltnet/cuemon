---
uid: Cuemon.Security.Cryptography.UnkeyedCryptoAlgorithm
example:
- *content
---

`UnkeyedCryptoAlgorithm` is an enumeration that selects a hash algorithm (SHA-256, SHA-384, SHA-512, SHA-1, MD5, or SHA-512/256) for unkeyed hashing. This example computes hashes for `"The quick brown fox jumps over the lazy dog"` using `UnkeyedHashFactory.CreateCrypto` across multiple algorithms, inspects `UnkeyedCryptoAlgorithm.Sha512` bit size dynamically, and confirms `Sha256 == 0`. Console output displays each hex hash and the selected algorithm details.

```csharp
// Program.cs
using System;
using System.Text;
using Cuemon.Security.Cryptography;

byte[] data = Encoding.UTF8.GetBytes("The quick brown fox jumps over the lazy dog");

foreach (var alg in new[]
{
    UnkeyedCryptoAlgorithm.Sha256,
    UnkeyedCryptoAlgorithm.Sha384,
    UnkeyedCryptoAlgorithm.Sha512,
    UnkeyedCryptoAlgorithm.Sha1
})
{
    var hash = UnkeyedHashFactory.CreateCrypto(alg).ComputeHash(data);
    Console.WriteLine($"{alg}: {hash.ToHexadecimalString()}");
}

UnkeyedCryptoAlgorithm selected = UnkeyedCryptoAlgorithm.Sha512;
var selectedHash = UnkeyedHashFactory.CreateCrypto(selected).ComputeHash(data);
Console.WriteLine($"Selected algorithm: {selected} ({selectedHash.GetBytes().Length * 8} bits)");
Console.WriteLine($"Sha256 == 0: {UnkeyedCryptoAlgorithm.Sha256 == (UnkeyedCryptoAlgorithm)0}");
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="ec9fda92d795089ccc0e22e3"><a href="~/run-actions/ec9fda92d795089ccc0e22e3/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/ec9fda92d795089ccc0e22e3/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
