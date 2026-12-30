using System;
using System.Reflection;
using Cuemon.Assets;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Reflection;
public class PropertyInfoDecoratorExtensionsTest : Test
{
    public PropertyInfoDecoratorExtensionsTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void IsOverridden_ShouldBeTrueWhenClassHasOverridenMethod()
    {
        var b = new ClassBase();
        var bmi = b.GetType().GetProperty("Id");
        var d = new ClassDerived();
        var dmi = d.GetType().GetProperty("Id");

        Assert.Equal(Guid.Empty, b.Id);
        Assert.False(Decorator.Enclose(bmi).IsOverridden());

        Assert.NotEqual(Guid.Empty, d.Id);
        Assert.True(Decorator.Enclose(dmi).IsOverridden());
    }

    [Fact]
    public void IsOverridden_ShouldSupportPropertiesWithoutPublicGetter()
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        Assert.False(Decorator.Enclose(typeof(Accessors).GetProperty(nameof(Accessors.WriteOnly), flags)).IsOverridden());
        Assert.False(Decorator.Enclose(typeof(Accessors).GetProperty(nameof(Accessors.Internal), flags)).IsOverridden());
        Assert.True(Decorator.Enclose(typeof(DerivedAccessors).GetProperty(nameof(Accessors.WriteOnly), flags)).IsOverridden());
        Assert.True(Decorator.Enclose(typeof(DerivedAccessors).GetProperty(nameof(Accessors.Internal), flags)).IsOverridden());
    }

    private class Accessors
    {
        public virtual int WriteOnly { set { _ = value; } }

        internal virtual int Internal => 1;
    }

    private sealed class DerivedAccessors : Accessors
    {
        public override int WriteOnly { set { _ = value; } }

        internal override int Internal => 2;
    }
}
