using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Cuemon.Collections.Generic;

namespace Cuemon.Extensions.Runtime;
/// <summary>
/// Represents a way to expose a node of a hierarchical structure, including the node object of type <typeparamref name="T"/>.
/// </summary>
/// <typeparam name="T">The type of the object represented in the hierarchical structure.</typeparam>
public sealed class Hierarchy<T> : Wrapper<T>, IHierarchy<T>
{
    private SortedList<int, IHierarchy<T>> _children;

    /// <summary>
    /// Initializes a new instance of the <see cref="Hierarchy{T}" /> class.
    /// </summary>
    public Hierarchy()
    {
        IsNew = true;
    }

    private bool IsNew { get; set; }

    /// <summary>
    /// Gets the current depth of the node in the hierarchical structure.
    /// </summary>
    /// <value>The current depth of the in the hierarchical structure.</value>
    public int Depth { get; private set; }

    /// <summary>
    /// Gets the zero-based index of the current node that this hierarchical structure represents.
    /// </summary>
    /// <value>The zero-based index of the current node that this hierarchical structure represents.</value>
    public int Index { get; private set; }

    /// <summary>
    /// Gets a value indicating whether this instance has a parent.
    /// </summary>
    /// <value><c>true</c> if this instance has a parent; otherwise, <c>false</c>.</value>
    public bool HasParent => Parent != null;

    /// <summary>
    /// Gets a value indicating whether this instance has any children.
    /// </summary>
    /// <value><c>true</c> if this instance has any children; otherwise, <c>false</c>.</value>
    public bool HasChildren => Children.Count > 0;

    private SortedList<int, IHierarchy<T>> Children => _children ??= new SortedList<int, IHierarchy<T>>();

    private IHierarchy<T> Parent { get; set; }

    private Hierarchy<T> Origin { get; set; }

    private int NodeCount { get; set; }

    /// <summary>
    /// Gets the node at the specified index.
    /// </summary>
    /// <value>The node at the specified index.</value>
    public IHierarchy<T> this[int index] => Decorator.Enclose(this).NodeAt(index);

    /// <summary>
    /// Allows for the instance on the current node to be replaced with a new <paramref name="instance" />.
    /// </summary>
    /// <param name="instance">The new instance to replace the original with.</param>
    public void Replace(T instance)
    {
        Replace(instance, instance.GetType());
    }

    /// <summary>
    /// Allows for the instance on the current node to be replaced with a new <paramref name="instance" />.
    /// </summary>
    /// <param name="instance">The new instance to replace the original with.</param>
    /// <param name="instanceType">The type of the new instance.</param>
    public void Replace(T instance, Type instanceType)
    {
        Validator.ThrowIfNull(instanceType);
        Instance = instance;
        InstanceType = instanceType;
    }

    /// <summary>
    /// Adds the specified instance to a node in the hierarchical structure representation.
    /// </summary>
    /// <param name="instance">The instance to a node in the hierarchical structure represents.</param>
    /// <returns>A reference to the newly added hierarchical node.</returns>
    public IHierarchy<T> Add(T instance)
    {
        var instanceType = instance.GetType();
        return Add(instance, instanceType);
    }

    /// <summary>
    /// Adds the specified instance to a node in the hierarchical structure representation.
    /// </summary>
    /// <param name="instance">The instance to a node in the hierarchical structure represents.</param>
    /// <param name="instanceType">The type of <paramref name="instance"/>.</param>
    /// <returns>A reference to the newly added hierarchical node.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="instanceType"/> is null.
    /// </exception>
    public IHierarchy<T> Add(T instance, Type instanceType)
    {
        return Add(instance, instanceType, null);
    }

    /// <summary>
    /// Adds the specified instance to a node in the hierarchical structure representation.
    /// </summary>
    /// <param name="instance">The instance to a node in the hierarchical structure represents.</param>
    /// <param name="member">The member from where <paramref name="instance"/> was referenced.</param>
    /// <returns>A reference to the newly added hierarchical node.</returns>
    public IHierarchy<T> Add(T instance, MemberInfo member)
    {
        return Add(instance, instance.GetType(), member);
    }

    /// <summary>
    /// Adds the specified instance to a node in the hierarchical structure representation.
    /// </summary>
    /// <param name="instance">The instance to a node in the hierarchical structure represents.</param>
    /// <param name="instanceType">The type of <paramref name="instance"/>.</param>
    /// <param name="member">The member from where <paramref name="instance"/> was referenced.</param>
    /// <returns>A reference to the newly added hierarchical node.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="instanceType"/> is null.
    /// </exception>
    public IHierarchy<T> Add(T instance, Type instanceType, MemberInfo member)
    {
        Validator.ThrowIfNull(instanceType);
        if (IsNew)
        {
            Depth = 0;
            Instance = instance;
            InstanceType = instanceType;
            IsNew = false;
            Index = 0;
            MemberReference = member;
            Origin = this;
            NodeCount = 1;
            return this;
        }

        var child = new Hierarchy<T>
        {
            Instance = instance,
            InstanceType = instanceType,
            Parent = this,
            Depth = Depth + 1,
            Index = Origin.NodeCount++,
            Origin = Origin,
            IsNew = false,
            MemberReference = member
        };
        Children.Add(Children.Count, child);
        return child;
    }

    /// <summary>
    /// Gets the hierarchical path of the node in the hierarchical structure.
    /// </summary>
    /// <returns>A <see cref="string" /> that identifies the hierarchical path relative to the current node.</returns>
    public string GetPath()
    {
        return GetPath(i => i.InstanceType.Name);
    }

    /// <summary>
    /// Gets the hierarchical path of the node in the hierarchical structure.
    /// </summary>
    /// <param name="pathResolver">The function delegate path resolver.</param>
    /// <returns>A <see cref="string" /> that identifies the hierarchical path relative to the current node.</returns>
    public string GetPath(Func<IHierarchy<T>, string> pathResolver)
    {
        var path = new StringBuilder();
        IHierarchy<T> current = this;
        while (current != null && current.Depth >= 0)
        {
            path.Insert(0, ".");
            path.Insert(0, pathResolver(current));
            current = current.GetParent();
        }
        return path.ToString(0, path.Length - 1);
    }

    /// <summary>
    /// Gets an <see cref="IEnumerable{T}"/> sequence that represents all the child nodes of the current hierarchical node.
    /// </summary>
    /// <returns>An <see cref="IEnumerable{T}"/> sequence that represents all the child nodes of the current hierarchical node.</returns>
    public IEnumerable<IHierarchy<T>> GetChildren()
    {
        return Children.Values;
    }

    /// <summary>
    /// Gets the parent node of the current node in the hierarchical structure.
    /// </summary>
    /// <returns>The parent node of the current node in the hierarchical structure.</returns>
    public IHierarchy<T> GetParent()
    {
        return Parent;
    }
}

/// <summary>
/// Provides a set of static methods for hierarchy related operations.
/// </summary>
public static class Hierarchy
{
    private static readonly IEqualityComparer<object> InstanceComparer = DynamicEqualityComparer.Create<object>(o => o is ValueType ? o.GetHashCode() : RuntimeHelpers.GetHashCode(o), (x, y) => ReferenceEquals(x, y) || (x is ValueType && x.Equals(y))); // every read of a value type is boxed anew

    /// <summary>
    /// Retrieves all nodes that match the conditions defined by the function delegate <paramref name="match"/>.
    /// </summary>
    /// <typeparam name="T">The type of the instance that this node represents.</typeparam>
    /// <param name="hierarchy">The <see cref="IHierarchy{T}"/> implementation to perform the operation upon.</param>
    /// <param name="match">The function delegate that defines the conditions of the nodes to search for.</param>
    /// <returns>An <see cref="IEnumerable{T}"/> sequence containing all nodes that match the conditions defined by the specified predicate, if found.</returns>
    /// <remarks>The search includes <paramref name="hierarchy"/> and all of its descendants. Child nodes are returned before their parent; siblings are returned in the order they were added.</remarks>
    public static IEnumerable<IHierarchy<T>> Find<T>(IHierarchy<T> hierarchy, Func<IHierarchy<T>, bool> match)
    {
        Validator.ThrowIfNull(match);
        return Decorator.Enclose(hierarchy).Find(match);
    }

    /// <summary>
    /// Gets the tree structure of the specified <paramref name="source"/> wrapped in an <see cref="IHierarchy{T}"/> node representing a hierarchical structure.
    /// </summary>
    /// <param name="source">The source whose properties will be traversed while building the hierarchical structure.</param>
    /// <param name="setup">The <see cref="HierarchyOptions"/> which need to be configured.</param>
    /// <returns>An <see cref="IHierarchy{T}"/> node representing the entirety of a hierarchical structure from the specified <paramref name="source"/>.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="source"/> is null.
    /// </exception>
    /// <remarks>
    /// Objects are identified by reference; value types are identified by equality.<br/>
    /// An object that is shared by several properties is traversed every time it is referenced. Only an object that is referenced by one of its own descendants is subject to <see cref="HierarchyOptions.MaxCircularCalls"/>.
    /// </remarks>
    public static IHierarchy<object> GetObjectHierarchy(object source, Action<HierarchyOptions> setup = null)
    {
        Validator.ThrowIfNull(source);
        var options = Patterns.Configure(setup);
        var expansions = new Dictionary<object, int>(InstanceComparer);
        var stack = new Stack<IHierarchy<object>>();

        var result = new Hierarchy<object>();
        stack.Push(result.Add(source));

        while (stack.Count != 0)
        {
            var current = stack.Pop();
            var currentType = current.Instance.GetType();
            if (options.SkipPropertyType(currentType))
            {
                if (current.HasParent) { current.Add(current.Instance, (MemberInfo)null); }
                continue;
            }

            foreach (var property in currentType.GetProperties(options.ReflectionRules))
            {
                if (options.SkipProperty(property)) { continue; }
                if (!property.CanRead || property.GetIndexParameters().Length > 0) { continue; } // an indexer has no value of its own
                if (Decorator.Enclose(currentType).HasDictionaryImplementation() && (property.Name == "Keys" || property.Name == "Values")) { continue; }

                var propertyValue = options.ValueResolver(current.Instance, property);
                if (propertyValue == null) { continue; }
                var node = current.Add(propertyValue, property);
                if (Decorator.Enclose(property.PropertyType).IsComplex() && node.Depth < options.MaxDepth)
                {
                    expansions.TryGetValue(propertyValue, out var calls);
                    if (calls <= options.MaxCircularCalls || !IsCircular(node))
                    {
                        expansions[propertyValue] = calls + 1;
                        stack.Push(node);
                    }
                }
            }
        }
        return result;
    }

    private static bool IsCircular(IHierarchy<object> node)
    {
        return TraverseWhileNotNull(node, AncestorsAndSelf).Any(ancestor => InstanceComparer.Equals(ancestor.Instance, node.Instance));
    }

    /// <summary>
    /// Invokes the specified <paramref name="traversal"/> path of <paramref name="source"/> until obstructed by a null value.
    /// </summary>
    /// <typeparam name="TSource">The type of the <paramref name="source"/>.</typeparam>
    /// <param name="source">The source to travel until the <paramref name="traversal"/> path is obstructed by a null value.</param>
    /// <param name="traversal">The function delegate that is invoked until the traveled path is obstructed by a null value.</param>
    /// <returns>An <see cref="IEnumerable{T}"/> sequence equal to the traveled path of <paramref name="source"/>.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="source"/> -or- <paramref name="traversal"/> is null.
    /// </exception>
    public static IEnumerable<TSource> TraverseWhileNotNull<TSource>(TSource source, Func<TSource, TSource> traversal) where TSource : class
    {
        Validator.ThrowIfNull(source);
        Validator.ThrowIfNull(traversal);

        return TraverseWhileNotNullIterator(source, traversal);
    }

    private static IEnumerable<TSource> TraverseWhileNotNullIterator<TSource>(TSource source, Func<TSource, TSource> traversal) where TSource : class
    {
        var stack = new Stack<TSource>();
        stack.Push(traversal(source));
        while (stack.Count != 0)
        {
            var current = stack.Pop();
            if (current == null) { yield break; }
            stack.Push(traversal(current));
            yield return current;
        }
    }

    /// <summary>
    /// Invokes the specified <paramref name="traversal"/> path of <paramref name="source"/> until obstructed by an empty sequence.
    /// </summary>
    /// <typeparam name="TSource">The type of the <paramref name="source"/>.</typeparam>
    /// <param name="source">The source to travel until the <paramref name="traversal"/> path is obstructed by an empty sequence.</param>
    /// <param name="traversal">The function delegate that is invoked until the traveled path is obstructed by an empty sequence.</param>
    /// <returns>An <see cref="IEnumerable{T}"/> sequence equal to the traveled path of <paramref name="source"/>.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="source"/> -or- <paramref name="traversal"/> is null.
    /// </exception>
    public static IEnumerable<TSource> TraverseWhileNotEmpty<TSource>(TSource source, Func<TSource, IEnumerable<TSource>> traversal) where TSource : class
    {
        return Decorator.EncloseToExpose(source).TraverseWhileNotEmpty(traversal);
    }

    internal static IHierarchy<TSource> AncestorsAndSelf<TSource>(IHierarchy<TSource> source)
    {
        return source.GetParent();
    }

    internal static IEnumerable<IHierarchy<TSource>> DescendantsAndSelf<TSource>(IHierarchy<TSource> source)
    {
        return source.GetChildren();
    }
}
