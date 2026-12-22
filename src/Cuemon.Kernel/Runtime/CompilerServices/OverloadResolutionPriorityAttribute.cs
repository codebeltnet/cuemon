#if !NET9_0_OR_GREATER
namespace System.Runtime.CompilerServices;
/// <summary>
/// Specifies the priority of a member in overload resolution. When unspecified, the default priority is 0.
/// </summary>
/// <remarks>Compilers identify this attribute by its name, so it is also effective when it is not provided by the platform.</remarks>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
internal sealed class OverloadResolutionPriorityAttribute : Attribute
{
    internal OverloadResolutionPriorityAttribute(int priority)
    {
        Priority = priority;
    }

    public int Priority { get; }
}
#endif
