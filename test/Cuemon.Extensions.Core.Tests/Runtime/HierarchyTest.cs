using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Extensions.Runtime;
public class HierarchyTest : Test
{
    public HierarchyTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void Add_ShouldAssignRelationshipsAndMetadata_WhenHierarchyGrows()
    {
        var root = new Hierarchy<string>();
        var rootNode = root.Add("root");
        var child = root.Add("child");
        var grandchild = child.Add("grandchild");
        var sibling = root.Add("sibling");

        Assert.Same(root, rootNode);
        Assert.Equal(0, root.Depth);
        Assert.Equal(0, root.Index);
        Assert.False(root.HasParent);
        Assert.True(root.HasChildren);
        Assert.Equal(1, child.Depth);
        Assert.Equal(1, child.Index);
        Assert.True(child.HasParent);
        Assert.True(child.HasChildren);
        Assert.Equal(2, grandchild.Depth);
        Assert.Equal(2, grandchild.Index);
        Assert.Equal(1, sibling.Depth);
        Assert.Equal(3, sibling.Index);
        Assert.Same(root, child.GetParent());
        Assert.Same(child, grandchild.GetParent());
        Assert.Equal(new[] { child, sibling }, root.GetChildren().ToArray());
        Assert.Same(grandchild, root[2]);
    }

    [Fact]
    public void Replace_ShouldUpdateWrappedInstance_WhenUsingOverloads()
    {
        var root = new Hierarchy<object>();
        root.Add("42", typeof(string));

        root.Replace(84);
        Assert.Equal(84, root.Instance);
        Assert.Equal(typeof(int), root.InstanceType);

        root.Replace("84", typeof(string));
        Assert.Equal("84", root.Instance);
        Assert.Equal(typeof(string), root.InstanceType);
        Assert.Throws<ArgumentNullException>(() => root.Replace("ignored", null));
    }

    [Fact]
    public void GetPath_ShouldReturnExpectedPaths_WhenUsingDefaultAndCustomResolvers()
    {
        var root = new Hierarchy<object>();
        root.Add(new RootNode(), typeof(RootNode));
        var child = root.Add(new ChildNode(), typeof(ChildNode));
        var leaf = child.Add(new LeafNode(), typeof(LeafNode));

        Assert.Equal("RootNode.ChildNode.LeafNode", leaf.GetPath());
        Assert.Equal("0.1.2", leaf.GetPath(h => h.Index.ToString(CultureInfo.InvariantCulture)));
    }

    [Fact]
    public void GetObjectHierarchy_ShouldBuildObjectTree_WhenObjectContainsNestedProperties()
    {
        var source = new ObjectGraph { Name = "alpha", Child = new ChildGraph { Count = 7 } };
        var hierarchy = Hierarchy.GetObjectHierarchy(source);
        var flattened = Decorator.Enclose(hierarchy).FlattenAll().ToList();

        Assert.Equal(typeof(ObjectGraph), hierarchy.InstanceType);
        Assert.Contains(flattened, h => Equals(h.Instance, "alpha"));
        var childNode = flattened.Single(h => Equals(h.MemberReference?.Name, nameof(ObjectGraph.Child)));
        Assert.Equal(typeof(ChildGraph), childNode.InstanceType);
        Assert.Equal(3, flattened.Count);
    }

    [Fact]
    public void GetObjectHierarchy_ShouldReturnRootOnly_WhenSourceIsSimpleType()
    {
        var hierarchy = Hierarchy.GetObjectHierarchy("alpha");

        Assert.Equal("alpha", hierarchy.Instance);
        Assert.Equal(typeof(string), hierarchy.InstanceType);
        Assert.False(hierarchy.HasChildren);
    }

    [Fact]
    public void StaticOperations_ShouldTraverseAndFindNodes_WhenHierarchyIsQueried()
    {
        var root = new Hierarchy<string>();
        root.Add("root");
        var child = root.Add("child");
        var grandchild = child.Add("grandchild");
        var found = Hierarchy.Find(root, h => h.Instance.Contains("child", StringComparison.Ordinal)).ToList();
        var ancestors = Hierarchy.TraverseWhileNotNull(grandchild, h => h.GetParent()).Select(h => h.Instance).ToList();
        var traversed = Hierarchy.TraverseWhileNotEmpty<IHierarchy<string>>(root, h => h.GetChildren()).Select(h => h.Instance).ToList();

        Assert.Equal(new[] { "grandchild", "child" }, found.Select(h => h.Instance));
        Assert.Same(root, Hierarchy.Find(root, h => h.Depth == 0).Single());
        Assert.Equal(new[] { "child", "root" }, ancestors);
        Assert.Equal(new[] { "root", "child", "grandchild" }, traversed);
        Assert.Throws<ArgumentNullException>(() => Hierarchy.Find(root, null));
        Assert.Throws<ArgumentNullException>(() => Hierarchy.TraverseWhileNotNull<string>(null, h => h));
    }

    [Fact]
    public void GetObjectHierarchy_ShouldTraverseEveryObject_WhenHashCodesCollide()
    {
        var source = new Siblings { A = new Sibling("a"), B = new Sibling("b"), C = new Sibling("c"), D = new Sibling("d"), E = new Sibling("e") };
        var flattened = Decorator.Enclose(Hierarchy.GetObjectHierarchy(source)).FlattenAll().ToList();

        Assert.Equal(source.A.GetHashCode(), source.E.GetHashCode());
        Assert.NotEqual(source.A, source.E);
        Assert.Equal(new[] { "a", "b", "c", "d", "e" }, flattened.Where(h => h.MemberReference?.Name == nameof(Sibling.Name)).Select(h => (string)h.Instance).OrderBy(name => name));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void GetObjectHierarchy_ShouldLimitTraversal_WhenReferenceIsCircular(int maxCircularCalls)
    {
        var first = new Circular { Name = "first" };
        first.Next = new Circular { Name = "second", Next = first };
        var flattened = Decorator.Enclose(Hierarchy.GetObjectHierarchy(first, o =>
        {
            o.MaxCircularCalls = maxCircularCalls;
            o.MaxDepth = 100;
        })).FlattenAll().ToList();

        Assert.Equal((maxCircularCalls + 1) * 2, flattened.Count(h => h.MemberReference?.Name == nameof(Circular.Name)));
    }

    [Theory]
    [InlineData(0, "self(self)")]
    [InlineData(1, "self(self(self))")]
    [InlineData(2, "self(self(self(self)))")]
    public void GetObjectHierarchy_ShouldLimitCircularCallsEqually_WhenSelfReferenceIsRootOrProperty(int maxCircularCalls, string expected)
    {
        var self = CreateSelfReference("self");
        var root = Hierarchy.GetObjectHierarchy(self, o => o.MaxCircularCalls = maxCircularCalls);
        var property = Hierarchy.GetObjectHierarchy(new { Value = self }, o => o.MaxCircularCalls = maxCircularCalls).GetChildren().Single();

        Assert.Equal(expected, Describe(root));
        Assert.Equal(expected, Describe(property));
    }

    [Fact]
    public void GetObjectHierarchy_ShouldNotRepeatCircularObject_WhenUsingDefaultOptions()
    {
        var first = new Circular { Name = "first" };
        first.Next = new Circular { Name = "second", Next = first };

        Assert.Equal("first(second(first))", Describe(Hierarchy.GetObjectHierarchy(first)));
        Assert.Equal("second(first(second))", Describe(Hierarchy.GetObjectHierarchy(new { Value = first.Next }).GetChildren().Single()));
    }

    [Fact]
    public void GetObjectHierarchy_ShouldTraverseEveryObject_WhenDifferentObjectsAreEqual()
    {
        var source = new Siblings { A = new Sibling("a", "1"), B = new Sibling("a", "2"), C = new Sibling("a", "3"), D = new Sibling("a", "4"), E = new Sibling("a", "5") };
        var flattened = Decorator.Enclose(Hierarchy.GetObjectHierarchy(source)).FlattenAll().ToList();

        Assert.Equal(source.A, source.E);
        Assert.NotSame(source.A, source.E);
        Assert.Equal(new[] { "1", "2", "3", "4", "5" }, flattened.Where(h => h.MemberReference?.Name == nameof(Sibling.Remark)).Select(h => (string)h.Instance).OrderBy(remark => remark));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void GetObjectHierarchy_ShouldTraverseSharedObjectForEveryReference_WhenReferenceIsNotCircular(int maxCircularCalls)
    {
        var shared = new Sibling("shared", "remark");
        var source = new Siblings { A = shared, B = shared, C = shared, D = shared, E = shared };
        var hierarchy = Hierarchy.GetObjectHierarchy(source, o => o.MaxCircularCalls = maxCircularCalls);

        Assert.Equal(5, hierarchy.GetChildren().Count());
        Assert.All(hierarchy.GetChildren(), h =>
        {
            Assert.Same(shared, h.Instance);
            Assert.Equal(new[] { "shared", "remark" }, h.GetChildren().Select(child => (string)child.Instance));
        });
    }

    [Theory]
    [InlineData(0, "shared(shared)")]
    [InlineData(1, "shared(shared(shared))")]
    [InlineData(2, "shared(shared(shared(shared)))")]
    public void GetObjectHierarchy_ShouldTraverseSiblingsIndependently_WhenObjectIsBothSharedAndCircular(int maxCircularCalls, string expected)
    {
        var shared = CreateSelfReference("shared");
        var source = new { A = shared, B = shared, C = shared, D = shared, E = shared };
        var hierarchy = Hierarchy.GetObjectHierarchy(source, o => o.MaxCircularCalls = maxCircularCalls);

        Assert.Equal(Enumerable.Repeat(expected, 5), hierarchy.GetChildren().Select(Describe));
    }

    [Theory]
    [InlineData(0, "first(second(first))", "second(first(second))")]
    [InlineData(1, "first(second(first(second(first))))", "second(first(second(first(second))))")]
    [InlineData(2, "first(second(first(second(first(second(first))))))", "second(first(second(first(second(first(second))))))")]
    public void GetObjectHierarchy_ShouldNotDependOnOrderOfSiblings_WhenSiblingsShareCircularReference(int maxCircularCalls, string expectedFirst, string expectedSecond)
    {
        var first = new Circular { Name = "first" };
        var second = new Circular { Name = "second", Next = first };
        first.Next = second;
        var ascending = Hierarchy.GetObjectHierarchy(new { First = first, Second = second }, o => o.MaxCircularCalls = maxCircularCalls).GetChildren().ToList();
        var descending = Hierarchy.GetObjectHierarchy(new { Second = second, First = first }, o => o.MaxCircularCalls = maxCircularCalls).GetChildren().ToList();

        Assert.Equal(new[] { "First", "Second" }, ascending.Select(h => h.MemberReference.Name));
        Assert.Equal(new[] { "Second", "First" }, descending.Select(h => h.MemberReference.Name));
        Assert.Equal(new[] { expectedFirst, expectedSecond }, ascending.Select(Describe));
        Assert.Equal(new[] { expectedSecond, expectedFirst }, descending.Select(Describe));
    }

    [Fact]
    public void GetObjectHierarchy_ShouldTraverseEveryObject_WhenAncestorsAreEqualButNotSame()
    {
        var source = new EqualNode { Next = new EqualNode { Next = new EqualNode { Next = new EqualNode() } } };
        var flattened = Decorator.Enclose(Hierarchy.GetObjectHierarchy(source)).FlattenAll().ToList();

        Assert.Equal(source, source.Next);
        Assert.Equal(4, flattened.Count);
        Assert.Equal(4, flattened.Select(h => h.Instance).Distinct(new ReferenceComparer()).Count());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void GetObjectHierarchy_ShouldNotUseEqualityOfReferenceTypes_WhenReferenceIsCircular(int maxCircularCalls)
    {
        var source = new UnsupportedEquality();
        source.Self = source;
        var flattened = Decorator.Enclose(Hierarchy.GetObjectHierarchy(source, o => o.MaxCircularCalls = maxCircularCalls)).FlattenAll().ToList();

        Assert.Equal(maxCircularCalls + 2, flattened.Count); // every traversed occurrence, and the one that is not traversed
        Assert.All(flattened, h => Assert.Same(source, h.Instance));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void GetObjectHierarchy_ShouldLimitTraversal_WhenValueTypeRefersToItself(int maxCircularCalls)
    {
        var flattened = Decorator.Enclose(Hierarchy.GetObjectHierarchy(new SelfReferringValue(), o =>
        {
            o.MaxCircularCalls = maxCircularCalls;
            o.MaxDepth = 100;
        })).FlattenAll().ToList();

        Assert.Equal(maxCircularCalls + 2, flattened.Count); // every read of the property is boxed anew
    }

    [Fact]
    public void GetObjectHierarchy_ShouldTraverseEveryValue_WhenValueTypesOfSameTypeAreNotEqual()
    {
        var flattened = Decorator.Enclose(Hierarchy.GetObjectHierarchy(new Countdown(3))).FlattenAll().ToList();

        Assert.Equal(new[] { 0, 1, 2, 3 }, flattened.Where(h => h.Instance is Countdown).Select(h => ((Countdown)h.Instance).Number).OrderBy(number => number));
        Assert.Equal(new[] { 0, 1, 2, 3 }, flattened.Where(h => h.MemberReference?.Name == nameof(Countdown.Number)).Select(h => (int)h.Instance).OrderBy(number => number));
    }

    [Fact]
    public void GetObjectHierarchy_ShouldOnlyCompareValueTypeWithSameType_WhenValueTypeIsAncestor()
    {
        var hierarchy = Hierarchy.GetObjectHierarchy(new StrictValue(new Circular { Name = "alpha" }));

        Assert.Equal("alpha()", Describe(hierarchy.GetChildren().Single()));
    }

    [Fact]
    public void GetObjectHierarchy_ShouldTraverseEveryInnerException_WhenExceptionsAreOfSameType()
    {
        var messages = new[] { "1", "2", "3", "4", "5", "6" };
        var source = Enumerable.Reverse(messages).Aggregate((InvalidOperationException)null, (inner, message) => new InvalidOperationException(message, inner));
        var flattened = Decorator.Enclose(Hierarchy.GetObjectHierarchy(source)).FlattenAll().ToList();

        Assert.Equal(messages, flattened.Where(h => h.MemberReference?.Name == nameof(Exception.Message)).Select(h => (string)h.Instance).OrderBy(message => message));
    }

    [Fact]
    public void GetObjectHierarchy_ShouldTraverseExceptionOnce_WhenInnerExceptionRefersBackToOuterException()
    {
        var inner = new RelatedException("inner");
        var outer = new RelatedException("outer", inner);
        inner.Related = outer;
        var flattened = Decorator.Enclose(Hierarchy.GetObjectHierarchy(outer)).FlattenAll().ToList();

        Assert.Equal(new[] { "inner", "outer" }, flattened.Where(h => h.MemberReference?.Name == nameof(Exception.Message)).Select(h => (string)h.Instance).OrderBy(message => message));
        Assert.Same(outer, flattened.Single(h => h.MemberReference?.Name == nameof(RelatedException.Related)).Instance);
    }

    [Fact]
    public void GetObjectHierarchy_ShouldRespectMaxDepth_WhenObjectsAreShared()
    {
        var level1 = new Shared();
        var level2 = new Shared { Left = level1, Right = level1 };
        var level3 = new Shared { Left = level2, Right = level2 };
        var source = new Shared { Left = level3, Right = level3 };

        Assert.Equal(15, Decorator.Enclose(Hierarchy.GetObjectHierarchy(source)).FlattenAll().Count());
        Assert.Equal(7, Decorator.Enclose(Hierarchy.GetObjectHierarchy(source, o => o.MaxDepth = 2)).FlattenAll().Count());
    }

    [Fact]
    public void GetObjectHierarchy_ShouldSkipIndexer_WhenTypeIsNotEnumerable()
    {
        var hierarchy = Hierarchy.GetObjectHierarchy(new Indexed { Name = "alpha" });

        Assert.Equal("alpha", hierarchy.GetChildren().Single().Instance);
    }

    [Fact]
    public void GetObjectHierarchy_ShouldAddValueWithoutMemberReference_WhenPropertyOfObjectHasSimpleValue()
    {
        var property = Hierarchy.GetObjectHierarchy(new Untyped { Value = 42 }).GetChildren().Single();
        var value = property.GetChildren().Single();

        Assert.Equal(nameof(Untyped.Value), property.MemberReference.Name);
        Assert.Equal(42, value.Instance);
        Assert.Null(value.MemberReference);
    }

    [Fact]
    public void GetObjectHierarchy_ShouldTreatGuidAsSingleValue_WhenRootOrPropertyOfObject()
    {
        var id = Guid.Parse("11111111-2222-3333-4444-555555555555");
        var property = Hierarchy.GetObjectHierarchy(new Untyped { Value = id }).GetChildren().Single();

        Assert.False(Hierarchy.GetObjectHierarchy(id).HasChildren);
        Assert.Equal(nameof(Untyped.Value), property.MemberReference.Name);
        Assert.Equal(id, property.Instance);
        Assert.False(property.HasChildren);
    }

    [Fact]
    public void GetObjectHierarchy_ShouldAssignIndexInOrderOfTraversal_WhenObjectHasSeveralBranches()
    {
        var source = new Shared { Left = new Shared { Left = new Shared() }, Right = new Shared { Right = new Shared() } };
        var hierarchy = Hierarchy.GetObjectHierarchy(source);
        var paths = Enumerable.Range(0, 5).Select(i => hierarchy[i].GetPath(h => h.Index.ToString(CultureInfo.InvariantCulture)));

        Assert.Equal(new[] { "0", "0.1", "0.2", "0.2.3", "0.1.4" }, paths); // the last property is traversed first
    }

    [Fact]
    public void ToString_ShouldNotDependOnCurrentCulture_WhenInstanceIsFormattable()
    {
        var timestamp = new DateTimeOffset(2024, 1, 2, 3, 4, 5, TimeSpan.FromMinutes(-210)).AddTicks(1234567);
        var culture = CultureInfo.CurrentCulture;
        try
        {
            foreach (var name in new[] { "da-DK", "en-US", "ar-SA" })
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(name);

                Assert.Equal("2024-01-02T03:04:05.1234567-03:30", CreateNode(timestamp).ToString());
                Assert.Equal("1.02:03:04.5000000", CreateNode(new TimeSpan(1, 2, 3, 4, 500)).ToString());
#if NET
                Assert.Equal("2024-01-02", CreateNode(new DateOnly(2024, 1, 2)).ToString());
                Assert.Equal("03:04:05.1234567", CreateNode(new TimeOnly(3, 4, 5).Add(TimeSpan.FromTicks(1234567))).ToString());
#endif
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    private static IHierarchy<object> CreateNode(object instance)
    {
        return new Hierarchy<object>().Add(instance);
    }

    private static Circular CreateSelfReference(string name)
    {
        var self = new Circular { Name = name };
        self.Next = self;
        return self;
    }

    private static string Describe(IHierarchy<object> node)
    {
        var name = ((Circular)node.Instance).Name;
        return node.HasChildren ? $"{name}({string.Concat(node.GetChildren().Where(h => h.Instance is Circular).Select(Describe))})" : name;
    }

    private sealed class Shared
    {
        public Shared Left { get; set; }

        public Shared Right { get; set; }
    }

    private sealed class Indexed
    {
        public string Name { get; set; }

        public string this[int index] => Name.Substring(index);
    }

    private sealed class Untyped
    {
        public object Value { get; set; }
    }

    private struct SelfReferringValue
    {
        public SelfReferringValue Self => this;
    }

    private sealed class UnsupportedEquality
    {
        public UnsupportedEquality Self { get; set; }

        public override bool Equals(object obj)
        {
            throw new NotSupportedException();
        }

        public override int GetHashCode()
        {
            throw new NotSupportedException();
        }
    }

    private sealed class EqualNode
    {
        public EqualNode Next { get; set; }

        public override bool Equals(object obj)
        {
            return obj is EqualNode;
        }

        public override int GetHashCode()
        {
            return 42;
        }
    }

    private sealed class ReferenceComparer : IEqualityComparer<object>
    {
        bool IEqualityComparer<object>.Equals(object x, object y)
        {
            return ReferenceEquals(x, y);
        }

        int IEqualityComparer<object>.GetHashCode(object obj)
        {
            return RuntimeHelpers.GetHashCode(obj);
        }
    }

    private readonly struct Countdown
    {
        public Countdown(int number)
        {
            Number = number;
        }

        public int Number { get; }

        public object Next => Number == 0 ? null : new Countdown(Number - 1);
    }

    private readonly struct StrictValue
    {
        public StrictValue(Circular value)
        {
            Value = value;
        }

        public Circular Value { get; }

        public override bool Equals(object obj)
        {
            return ReferenceEquals(Value, ((StrictValue)obj).Value);
        }

        public override int GetHashCode()
        {
            return 42;
        }
    }

    private sealed class RelatedException : Exception
    {
        public RelatedException(string message, Exception innerException = null) : base(message, innerException)
        {
        }

        public RelatedException Related { get; set; }
    }

    private sealed class Siblings
    {
        public Sibling A { get; set; }

        public Sibling B { get; set; }

        public Sibling C { get; set; }

        public Sibling D { get; set; }

        public Sibling E { get; set; }
    }

    private sealed class Sibling
    {
        public Sibling(string name, string remark = null)
        {
            Name = name;
            Remark = remark;
        }

        public string Name { get; }

        public string Remark { get; }

        public override bool Equals(object obj)
        {
            return obj is Sibling other && Name == other.Name;
        }

        public override int GetHashCode()
        {
            return 42;
        }
    }

    private sealed class Circular
    {
        public string Name { get; set; }

        public Circular Next { get; set; }
    }

    private sealed class RootNode
    {
    }

    private sealed class ChildNode
    {
    }

    private sealed class LeafNode
    {
    }

    private sealed class ObjectGraph
    {
        public string Name { get; set; }

        public ChildGraph Child { get; set; }
    }

    private sealed class ChildGraph
    {
        public int Count { get; set; }
    }
}
