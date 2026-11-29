---
uid: Cuemon.Security.Cryptography.AesKeyOptions
example:
- *content
---

The following example demonstrates how to configure `AesKeyOptions` to specify the key size and a cryptographically secure custom random string provider (`RandomNumberGenerator.GetString`) when generating AES keys.

```csharp
// Program.cs
using System;
using System.Security.Cryptography;
using Cuemon;
using Cuemon.Security.Cryptography;
using MyApp.Security.Cryptography;

AesKeyOptionsExamples.ConfigureKeySize();
AesKeyOptionsExamples.CustomRandomStringProvider();
AesKeyOptionsExamples.InspectDefaultProperties();

namespace MyApp.Security.Cryptography
{
    public class AesKeyOptionsExamples
    {
        public static void ConfigureKeySize()
        {
            // Default is AesSize.Aes256 (32 bytes).
            var defaultOptions = new AesKeyOptions();
            Console.WriteLine("Default key size: {0}", defaultOptions.Size); // Aes256

            // Generate a 128-bit key with AesKeyOptions.
            byte[] key128 = AesCryptor.GenerateKey(o =>
            {
                o.Size = AesSize.Aes128;
            });
            Console.WriteLine("128-bit key length: {0} bytes", key128.Length); // 16

            // Generate a 192-bit key.
            byte[] key192 = AesCryptor.GenerateKey(o =>
            {
                o.Size = AesSize.Aes192;
            });
            Console.WriteLine("192-bit key length: {0} bytes", key192.Length); // 24

            // Generate a 256-bit key explicitly.
            byte[] key256 = AesCryptor.GenerateKey(o =>
            {
                o.Size = AesSize.Aes256;
            });
            Console.WriteLine("256-bit key length: {0} bytes", key256.Length); // 32
        }

        public static void CustomRandomStringProvider()
        {
            // Replace the default random string provider with a cryptographically secure provider.
            // The provider is used internally when generating passphrase-based keys.
            byte[] key = AesCryptor.GenerateKey(o =>
            {
                o.Size = AesSize.Aes128;
                o.RandomStringProvider = size =>
                {
                    int length = size == AesSize.Aes128 ? 16 : size == AesSize.Aes192 ? 24 : 32;
                    return RandomNumberGenerator.GetString(Alphanumeric.LettersAndNumbers, length);
                };
            });

            Console.WriteLine("Custom provider key length: {0} bytes", key.Length); // 16
        }

        public static void InspectDefaultProperties()
        {
            var options = new AesKeyOptions();
            Console.WriteLine("Default size:                {0}", options.Size); // Aes256
            Console.WriteLine("RandomStringProvider != null: {0}", options.RandomStringProvider != null); // true
        }
    }
}
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="bb30276b34ea063a7aaf6993"><a href="~/run-actions/bb30276b34ea063a7aaf6993/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/bb30276b34ea063a7aaf6993/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
