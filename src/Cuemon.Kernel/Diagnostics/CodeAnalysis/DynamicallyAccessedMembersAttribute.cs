#if !NET5_0_OR_GREATER
namespace System.Diagnostics.CodeAnalysis;
/// <summary>
/// Indicates that certain members of a <see cref="Type"/> are accessed dynamically, hence they must be preserved when an application is trimmed.
/// </summary>
/// <remarks>Trimming tools identify this attribute by its name, so it is also effective when it is not provided by the platform.</remarks>
[AttributeUsage(AttributeTargets.GenericParameter, Inherited = false)]
internal sealed class DynamicallyAccessedMembersAttribute : Attribute
{
    internal DynamicallyAccessedMembersAttribute(DynamicallyAccessedMemberTypes memberTypes)
    {
        MemberTypes = memberTypes;
    }

    public DynamicallyAccessedMemberTypes MemberTypes { get; }
}
#endif
