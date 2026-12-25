#if !NET5_0_OR_GREATER
namespace System.Diagnostics.CodeAnalysis;
/// <summary>
/// Specifies the members that are accessed dynamically; limited to what is used by this assembly.
/// </summary>
[Flags]
internal enum DynamicallyAccessedMemberTypes
{
    None = 0,
    PublicProperties = 0x0200
}
#endif
