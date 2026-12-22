// This file is used by Code Analysis to maintain SuppressMessage
// attributes that are applied to this project.
// Project-level suppressions either have no target or are given
// a specific target and scoped to a namespace, type, member, etc.

using System.Diagnostics.CodeAnalysis;

[assembly: SuppressMessage("Minor Code Smell", "S101:Types should be named in PascalCase", Justification = "Preserves the public API name and follows the SHA naming convention used by System.Security.Cryptography.", Scope = "type", Target = "~T:Cuemon.Security.Cryptography.SHA512256")]
[assembly: SuppressMessage("Security", "CA5351:Do Not Use Broken Cryptographic Algorithms", Justification = "Provided for interoperability with existing systems; the type is named after the algorithm, hence the choice is explicit.", Scope = "member", Target = "~M:Cuemon.Security.Cryptography.HmacMessageDigest5.#ctor(System.Byte[],System.Action{Cuemon.ConvertibleOptions})")]
[assembly: SuppressMessage("Security Hotspot", "S4790:Using weak hashing algorithms is security-sensitive", Justification = "Provided for interoperability with existing systems; the type is named after the algorithm, hence the choice is explicit.", Scope = "member", Target = "~M:Cuemon.Security.Cryptography.HmacMessageDigest5.#ctor(System.Byte[],System.Action{Cuemon.ConvertibleOptions})")]
[assembly: SuppressMessage("Security", "CA5350:Do Not Use Weak Cryptographic Algorithms", Justification = "Provided for interoperability with existing systems; the type is named after the algorithm, hence the choice is explicit.", Scope = "member", Target = "~M:Cuemon.Security.Cryptography.HmacSecureHashAlgorithm1.#ctor(System.Byte[],System.Action{Cuemon.ConvertibleOptions})")]
[assembly: SuppressMessage("Security Hotspot", "S4790:Using weak hashing algorithms is security-sensitive", Justification = "Provided for interoperability with existing systems; the type is named after the algorithm, hence the choice is explicit.", Scope = "member", Target = "~M:Cuemon.Security.Cryptography.HmacSecureHashAlgorithm1.#ctor(System.Byte[],System.Action{Cuemon.ConvertibleOptions})")]
