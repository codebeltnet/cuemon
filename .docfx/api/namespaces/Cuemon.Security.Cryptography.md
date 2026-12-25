---
uid: Cuemon.Security.Cryptography
summary: *content
---
Compute cryptographic hashes (keyed and non-keyed) and perform AES symmetric encryption through a service-oriented API. Use this namespace when you need HMAC, cryptographic hashing, or symmetric encryption. Start with `KeyedHashFactory` for HMAC, `UnkeyedHashFactory` for cryptographic hashing, or `AesCryptor` for AES encryption. A stream is hashed one buffer at a time, so it can be of any length; use `ComputeHashAsync` when the stream represents a file or a network connection. Verify a message authentication code with `HashResult.FixedTimeEquals`.

[!INCLUDE [availability-default](../../includes/availability-default.md)]

Complements: [System.Security.Cryptography namespace](https://docs.microsoft.com/en-us/dotnet/api/system.security.cryptography) 🔗
