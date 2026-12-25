using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.Json;
using Cuemon.Extensions.IO;
using Cuemon.Extensions.Text.Json.Formatters;
using Codebelt.Extensions.Xunit;
using Cuemon.Reflection;
using Xunit;

namespace Cuemon.Resilience;
public class TransientFaultExceptionTest : Test
{
    public TransientFaultExceptionTest(ITestOutputHelper output) : base(output)
    {
    }

    [Theory]
    [MemberData(nameof(GetRandomString))]
    public void TransientFaultException_ShouldBeSerializable_Json(string random)
    {
        var sut1 = new TransientFaultException(random, new TransientFaultEvidence(10, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(2), MethodDescriptor.Create(MethodBase.GetCurrentMethod()).AppendRuntimeArguments(random)));
        var sut2 = new JsonFormatter();
        var sut3 = sut2.Serialize(sut1);
        var sut4 = sut3.ToEncodedString(o => o.LeaveOpen = true);

        TestOutput.WriteLine(sut4);

        var original = sut2.Deserialize<TransientFaultException>(sut3);

        sut3.Dispose();

        Assert.Equal(sut1.Message, original.Message);
        Assert.Equal(sut1.ToString(), original.ToString());

        Assert.Equal($$"""
                           {
                             "type": "Cuemon.Resilience.TransientFaultException",
                             "message": "{{random}}",
                             "evidence": {
                               "attempts": 10,
                               "recoveryWaitTime": "00:00:05",
                               "totalRecoveryWaitTime": "00:00:15",
                               "latency": "00:00:02",
                               "descriptor": {
                                 "caller": "Cuemon.Resilience.TransientFaultExceptionTest",
                                 "methodName": "TransientFaultException_ShouldBeSerializable_Json",
                                 "parameters": [
                                   "random"
                                 ],
                                 "arguments": [
                                   "{{random}}"
                                 ]
                               }
                             }
                           }
                           """.ReplaceLineEndings(), sut4);
    }

    [Fact]
    public void TransientFaultException_WithInnerException_ShouldBeSerializable_Json()
    {
        var sut1 = new TransientFaultException("The transient operation has failed.", new ArithmeticException(), new TransientFaultEvidence(10, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(2), MethodDescriptor.Create(MethodBase.GetCurrentMethod())));
        var sut2 = new JsonFormatter();
        var sut3 = sut2.Serialize(sut1);
        var sut4 = sut3.ToEncodedString(o => o.LeaveOpen = true);

        TestOutput.WriteLine(sut4);

        var original = sut2.Deserialize<TransientFaultException>(sut3);

        sut3.Dispose();

        Assert.Equal(sut1.Message, original.Message);
        Assert.Equal(sut1.ToString(), original.ToString());

        Assert.Equal("""
                           {
                             "type": "Cuemon.Resilience.TransientFaultException",
                             "message": "The transient operation has failed.",
                             "evidence": {
                               "attempts": 10,
                               "recoveryWaitTime": "00:00:05",
                               "totalRecoveryWaitTime": "00:00:15",
                               "latency": "00:00:02",
                               "descriptor": {
                                 "caller": "Cuemon.Resilience.TransientFaultExceptionTest",
                                 "methodName": "TransientFaultException_WithInnerException_ShouldBeSerializable_Json",
                                 "parameters": [],
                                 "arguments": []
                               }
                             },
                             "inner": {
                               "type": "System.ArithmeticException",
                               "message": "Overflow or underflow in the arithmetic operation."
                             }
                           }
                           """.ReplaceLineEndings(), sut4);
    }

    public static IEnumerable<object[]> GetRandomString()
    {
        var parameters = new List<object[]>()
        {
            new object[]
            {
                Generate.RandomString(25)
            }
        };
        return parameters;
    }

    [Fact]
    public void TransientFaultException_ShouldBeRestored_ForAnyNamingPolicyAndArgument()
    {
        foreach (var policy in new[] { null, JsonNamingPolicy.CamelCase, JsonNamingPolicy.SnakeCaseLower, new PrefixNamingPolicy() })
        {
            var signature = new MethodSignature("Caller", "Method", new[] { "id", "name", "missing" }, new object[] { 42, "unit", null });
            var expected = new TransientFaultException("Failed.", new InvalidOperationException("Inner."), new TransientFaultEvidence(3, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(2), signature));
            var sut = new JsonFormatter(o => o.Settings.PropertyNamingPolicy = policy);

            using (var json = sut.Serialize(expected))
            {
                TestOutput.WriteLine(json.ToEncodedString(o => o.LeaveOpen = true));
                var actual = sut.Deserialize<TransientFaultException>(json);

                Assert.Equal("Failed.", actual.Message);
                Assert.Equal("Inner.", Assert.IsType<InvalidOperationException>(actual.InnerException).Message);
                Assert.Equal(3, actual.Evidence.Attempts);
                Assert.Equal(TimeSpan.FromSeconds(2), actual.Evidence.Latency);
                Assert.Equal("Method", actual.Evidence.Descriptor.MethodName);
                Assert.Equal(new object[] { "42", "unit", null }, actual.Evidence.Descriptor.Arguments);
            }
        }
    }

    [Fact]
    public void TransientFaultException_ShouldReadCamelCase_WhenNamingPolicyDiffers()
    {
        var signature = new MethodSignature("Caller", "Method", new[] { "id" }, new object[] { "42" });
        var expected = new TransientFaultException("Failed.", new InvalidOperationException("Inner."), new TransientFaultEvidence(3, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(2), signature));

        using (var json = new JsonFormatter().Serialize(expected))
        {
            var actual = new JsonFormatter(o => o.Settings.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower).Deserialize<TransientFaultException>(json);

            Assert.Equal(expected.ToString(), actual.ToString());
            Assert.Equal("Inner.", actual.InnerException.Message);
        }
    }

    private sealed class PrefixNamingPolicy : JsonNamingPolicy
    {
        public override string ConvertName(string name)
        {
            return "x-" + name;
        }
    }
}
