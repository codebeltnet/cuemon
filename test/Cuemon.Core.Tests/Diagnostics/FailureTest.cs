using System;
using System.Collections.Generic;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Diagnostics;
public class FailureTest : Test
{
    public FailureTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void Ctor_ShouldSupportDataThatOnlyDiffersByCasing()
    {
        var exception = new InvalidOperationException();
        exception.Data.Add("key", 1);
        exception.Data.Add("KEY", 2);

        var sut = new Failure(exception, FaultSensitivityDetails.All);

        Assert.Equal(1, Assert.Single(sut.Data).Value);
        Assert.Equal(1, sut.Data["KEY"]);
    }

    [Fact]
    public void Ctor_ShouldIgnoreNullStringDataKeysAndRespectSensitivityDetails()
    {
        var exception = new InvalidOperationException("boom");
        exception.Data.Add(new NullToStringKey(), "ignored");
        exception.Data.Add("visible", "kept");

        var sensitive = new Failure(exception, FaultSensitivityDetails.Data);
        var redacted = new Failure(exception, FaultSensitivityDetails.None);

        Assert.Equal("kept", Assert.Single(sensitive.Data).Value);
        Assert.Empty(redacted.Data);
        Assert.Empty(redacted.Stack);
    }

    [Fact]
    public void Ctor_ShouldKeepDataKeysSeparateFromCapturedProperties()
    {
        var exception = new ArgumentNullException("myParam", "missing");
        exception.Data.Add(nameof(ArgumentNullException.ParamName), "fromData");

        var sut = new Failure(exception, FaultSensitivityDetails.All);
        IReadOnlyDictionary<string, object> properties = sut;

        Assert.Equal("fromData", sut.Data[nameof(ArgumentNullException.ParamName)]);
        Assert.Equal("myParam", properties[nameof(ArgumentNullException.ParamName)]);
    }

    [Fact]
    public void Ctor_ShouldIgnoreIndexersAndPreferMostDerivedProperty()
    {
        IReadOnlyDictionary<string, object> sut = new Failure(new DerivedException(), FaultSensitivityDetails.All);

        Assert.Equal("derived", sut["Reason"]);
        Assert.False(sut.ContainsKey("Item"));
    }

    [Fact]
    public void Ctor_ShouldNotExposeShadowedBaseProperty_WhenDerivedPropertyIsNull()
    {
        IReadOnlyDictionary<string, object> sut = new Failure(new NullShadowingException(), FaultSensitivityDetails.All);

        Assert.False(sut.ContainsKey("Reason"));
    }

    [Fact]
    public void Ctor_ShouldNotExposeShadowedBaseProperty_WhenDerivedPropertyThrows()
    {
        IReadOnlyDictionary<string, object> sut = new Failure(new ThrowingShadowingException(), FaultSensitivityDetails.All);

        Assert.False(sut.ContainsKey("Reason"));
    }

    [Fact]
    public void Ctor_ShouldPreservePublicBaseProperty_WhenDerivedPrivateOrStaticPropertySharesName()
    {
        IReadOnlyDictionary<string, object> sut = new Failure(new NonPublicAndStaticShadowingException(), FaultSensitivityDetails.All);

        Assert.Equal(42, sut["Reason"]);
        Assert.Equal("base", sut["detail"]);
        Assert.Equal("base-tag", sut["Tag"]);
    }

    [Fact]
    public void Ctor_ShouldNotThrow_WhenSameTypeDeclaresPropertiesDifferingOnlyByCasing()
    {
        IReadOnlyDictionary<string, object> sut = new Failure(new SameDepthCaseCollidingException(), FaultSensitivityDetails.All);

        Assert.Single(sut);
        Assert.True(sut.ContainsKey("Code"));
        Assert.Contains(sut["Code"], new object[] { "upper", "lower" });
    }

    [Fact]
    public void Ctor_ShouldRethrowFatalException_WhenPropertyGetterThrowsFatalException()
    {
        var ex = Assert.Throws<System.Reflection.TargetInvocationException>(() => new Failure(new FatalGetterException(), FaultSensitivityDetails.All));

        Assert.IsType<OutOfMemoryException>(ex.InnerException);
    }

    [Fact]
    public void Ctor_ShouldPreferMostDerivedProperty_WhenInheritedPropertyNamesDifferOnlyByCasing()
    {
        IReadOnlyDictionary<string, object> sut = new Failure(new CaseCollidingDerivedException(), FaultSensitivityDetails.All);

        Assert.Equal("derived", sut["Detail"]);
        Assert.Equal("derived", sut["detail"]);
    }

    [Fact]
    public void Ctor_ShouldIgnoreWriteOnlyNonPublicStaticAndThrowingProperties()
    {
        IReadOnlyDictionary<string, object> sut = new Failure(new InaccessibleAndThrowingPropertiesException(), FaultSensitivityDetails.All);

        Assert.Equal("ok", sut["Good"]);
        Assert.False(sut.ContainsKey("WriteOnly"));
        Assert.False(sut.ContainsKey("PrivateSecret"));
        Assert.False(sut.ContainsKey("InternalSecret"));
        Assert.False(sut.ContainsKey("ProtectedSecret"));
        Assert.False(sut.ContainsKey("PrivateGetter"));
        Assert.False(sut.ContainsKey("StaticProp"));
        Assert.False(sut.ContainsKey("ThrowingProp"));
    }

    [Serializable]
    private sealed class NullToStringKey
    {
        public override string ToString()
        {
            return null;
        }
    }

    private class BaseException : Exception
    {
        public int Reason => 42;

        public string detail => "base";

        public string Tag => "base-tag";

        public string this[int index] => index.ToString();
    }

    private sealed class DerivedException : BaseException
    {
        public new string Reason => "derived";
    }

    private sealed class NullShadowingException : BaseException
    {
        public new string Reason => null;
    }

    private sealed class ThrowingShadowingException : BaseException
    {
        public new string Reason => throw new InvalidOperationException("shadowed getter failed");
    }

    private sealed class NonPublicAndStaticShadowingException : BaseException
    {
        private new string Reason => "private-derived";

        public static new string detail => "static-derived";

        private new string Tag => "private-same-type-derived";
    }

    private sealed class SameDepthCaseCollidingException : Exception
    {
        public string Code => "upper";

        public string code => "lower";
    }

    private sealed class FatalGetterException : Exception
    {
        public string Fatal => throw new OutOfMemoryException("simulated fatal");
    }

    private sealed class CaseCollidingDerivedException : BaseException
    {
        public string Detail => "derived";
    }

    private sealed class InaccessibleAndThrowingPropertiesException : Exception
    {
        private string _sink;

        public string Good => "ok";

        public string WriteOnly
        {
            set { _sink = value; }
        }

        private string PrivateSecret => _sink ?? "private-secret";

        internal string InternalSecret => "internal-secret";

        protected string ProtectedSecret => "protected-secret";

        public string PrivateGetter { private get; set; } = "private-getter-secret";

        public static string StaticProp => "static-value";

        public string ThrowingProp => throw new InvalidOperationException("getter failed");
    }
}
