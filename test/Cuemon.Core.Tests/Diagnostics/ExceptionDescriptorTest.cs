using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading;
using Cuemon.Collections.Generic;
using Cuemon.Assets;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Diagnostics;
public class ExceptionDescriptorTest : Test
{
    public ExceptionDescriptorTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void Extract_VerifyThatInlineExceptionIncludesSystemSnapshot()
    {
        var ane = new ArgumentNullException("myParam", "myMessage");
        var enrichedException = ExceptionInsights.Embed(ane, MethodBase.GetCurrentMethod(), Arguments.ToArray(null, "myParam", "myMessage"), SystemSnapshots.CaptureAll);
        var ed = ExceptionDescriptor.Extract(enrichedException);

        Assert.Equal(enrichedException.ToString(), ed.ToString());
        Assert.Equal("UnhandledException", ed.Code);
        Assert.Equal("An unhandled exception occurred.", ed.Message);
        Assert.Equal(4, ed.Evidence.Count);
        var me = ed.Evidence.Single(pair => pair.Key == "Thrower").Value as MemberEvidence;
        Assert.Equal(me.MemberSignature, "Cuemon.Diagnostics.ExceptionDescriptorTest.Extract_VerifyThatInlineExceptionIncludesSystemSnapshot()");
        Assert.Equal(3, me.RuntimeParameters.Count);
        Assert.True(me.RuntimeParameters.ContainsKey("arg1"));
        Assert.True(me.RuntimeParameters.ContainsKey("arg2"));
        Assert.True(me.RuntimeParameters.ContainsKey("arg3"));
        Assert.Null(me.RuntimeParameters["arg1"]);
        Assert.Equal("myParam", me.RuntimeParameters["arg2"]);
        Assert.Equal("myMessage", me.RuntimeParameters["arg3"]);
        var ti = ed.Evidence.Single(pair => pair.Key == "Thread").Value as IDictionary<string, object>;
        Assert.NotNull(ti);
        Assert.True(ti.Count > 0);
        TestOutput.WriteLine(DelimitedString.Create(ti, o => o.Delimiter = Environment.NewLine));
        var pi = ed.Evidence.Single(pair => pair.Key == "Process").Value as IDictionary<string, object>;
        Assert.NotNull(pi);
        Assert.True(pi.Count > 0);
        TestOutput.WriteLine(DelimitedString.Create(pi, o => o.Delimiter = Environment.NewLine));
        var ei = ed.Evidence.Single(pair => pair.Key == "Environment").Value as IDictionary<string, object>;
        Assert.NotNull(ei);
        Assert.True(ei.Count > 0);
        TestOutput.WriteLine(DelimitedString.Create(ei, o => o.Delimiter = Environment.NewLine));
    }

    [Fact]
    public void ShouldCreateDefaultInstance()
    {
        var hu = new Uri("https://docs.cuemon.net/api/dotnet/Cuemon.Diagnostics.ExceptionDescriptor.html");
        var ex = new InvalidOperationException("Invalid operation test.");
        var ed = new ExceptionDescriptor(ex, "Invalid Operation Exception", "Developer did something unexpected.", hu);

        Assert.Equal(ex.ToString(), ed.ToString());
        Assert.Equal("InvalidOperationException", ed.Code);
        Assert.Equal("Developer did something unexpected.", ed.Message);
        Assert.Equal(hu, ed.HelpLink);
        Assert.Equal(0, ed.Evidence.Count);
        Assert.Equal(ex, ed.Failure);
    }

    [Fact]
    public void ShouldCreateDefaultInstanceWithPostInitializeUsingCustomImplementedExceptionDescriptorAttribute()
    {
        var sc = new SomeClass();
        var hu = new Uri("https://docs.cuemon.net/api/dotnet/Cuemon.Diagnostics.ExceptionDescriptor.html");
        var ex = Assert.Throws<ArgumentNullException>(() => sc.StringToArray(null));
        var ed = new ExceptionDescriptor(ex, "Not Null Exception", "Null is not allowed.", hu);

        Assert.StartsWith("Null is a no-go!", ex.Message);
        Assert.Contains("value", ex.Message);
        Assert.Equal(ex.ToString(), ed.ToString());
        Assert.Equal("NotNullException", ed.Code);
        Assert.Equal("Null is not allowed.", ed.Message);
        Assert.Equal(hu, ed.HelpLink);
        Assert.Equal(0, ed.Evidence.Count);
        Assert.Equal(ex, ed.Failure);

        Thread.CurrentThread.CurrentUICulture = CultureInfo.InvariantCulture;

        ed.PostInitializeWith(sc.GetType().GetMethod("StringToArray").GetCustomAttribute<ArgumentNullExceptionDescriptorAttribute>());

        Assert.Equal("ArgumentNullException", ed.Code);
        Assert.NotEqual("The value cannot be null (none-resource).", ed.Message);
        Assert.Equal("Value cannot be null.", ed.Message);

        Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo("da-DK");

        ed.PostInitializeWith(sc.GetType().GetMethod("StringToArray").GetCustomAttribute<ArgumentNullExceptionDescriptorAttribute>());

        Assert.Equal("ArgumentNullException", ed.Code);
        Assert.NotEqual("Value cannot be null.", ed.Message);
        Assert.Equal("Null er ikke en gyldig værdi.", ed.Message);
    }

    [Fact]
    public void ShouldCreateDefaultInstanceWithPostInitializeUsingExceptionDescriptorAttributeWithLocalization()
    {
        var sc = new SomeClass();
        var hu = new Uri("https://docs.cuemon.net/api/dotnet/Cuemon.Diagnostics.ExceptionDescriptor.html");
        var ex = Assert.Throws<ArgumentNullException>(() => sc.Shuffle(null));
        var ed = new ExceptionDescriptor(ex, "Not Null Exception", "Null is not allowed.", hu);

        Assert.StartsWith("Null is a no-go!", ex.Message);
        Assert.Contains("value", ex.Message);
        Assert.Equal(ex.ToString(), ed.ToString());
        Assert.Equal("NotNullException", ed.Code);
        Assert.Equal("Null is not allowed.", ed.Message);
        Assert.Equal(hu, ed.HelpLink);
        Assert.Equal(0, ed.Evidence.Count);
        Assert.Equal(ex, ed.Failure);

        Thread.CurrentThread.CurrentUICulture = CultureInfo.InvariantCulture;

        ed.PostInitializeWith(sc.GetType().GetMethod("Shuffle").GetCustomAttribute<ExceptionDescriptorAttribute>());

        Assert.Equal("ArgumentNullException", ed.Code);
        Assert.NotEqual("The value cannot be null (none-resource).", ed.Message);
        Assert.Equal("Value cannot be null.", ed.Message);

        Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo("da-DK");

        ed.PostInitializeWith(sc.GetType().GetMethod("Shuffle").GetCustomAttribute<ExceptionDescriptorAttribute>());

        Assert.Equal("ArgumentNullException", ed.Code);
        Assert.NotEqual("Value cannot be null.", ed.Message);
        Assert.Equal("Null er ikke en gyldig værdi.", ed.Message);
    }

    [Fact]
    public void ShouldCreateDefaultInstanceWithPostInitializeUsingExceptionDescriptorAttributeWithoutLocalization()
    {
        var sc = new SomeClass();
        var hu = new Uri("https://docs.cuemon.net/api/dotnet/Cuemon.Diagnostics.ExceptionDescriptor.html");
        var ex = Assert.Throws<ArgumentNullException>(() => sc.ShuffleNoLoc(null));
        var ed = new ExceptionDescriptor(ex, "Not Null Exception", "Null is not allowed.", hu);

        Assert.StartsWith("Null is a no-go!", ex.Message);
        Assert.Contains("value", ex.Message);
        Assert.Equal(ex.ToString(), ed.ToString());
        Assert.Equal("NotNullException", ed.Code);
        Assert.Equal("Null is not allowed.", ed.Message);
        Assert.Equal(hu, ed.HelpLink);
        Assert.Equal(0, ed.Evidence.Count);
        Assert.Equal(ex, ed.Failure);

        Thread.CurrentThread.CurrentUICulture = CultureInfo.InvariantCulture;

        ed.PostInitializeWith(sc.GetType().GetMethod("ShuffleNoLoc").GetCustomAttribute<ExceptionDescriptorAttribute>());

        Assert.Equal("ArgumentNullException", ed.Code);
        Assert.Equal("The value cannot be null (none-resource).", ed.Message);
        Assert.NotEqual("Value cannot be null.", ed.Message);

        Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo("da-DK");

        ed.PostInitializeWith(sc.GetType().GetMethod("ShuffleNoLoc").GetCustomAttribute<ExceptionDescriptorAttribute>());

        Assert.Equal("ArgumentNullException", ed.Code);
        Assert.Equal("The value cannot be null (none-resource).", ed.Message);
        Assert.NotEqual("Null er ikke en gyldig værdi.", ed.Message);
    }

    [Theory]
    [InlineData("first\nsecond")]
    [InlineData("first\r\nsecond")]
    [InlineData("first\rsecond")]
    [InlineData("first\r\n\tsecond")]
    [InlineData("first\n\tsecond")]
    [InlineData("\t\tstart\r\n\t\t\tindented\n\t\t")]
    [InlineData("a\r\n\r\n\r\nb")]
    [InlineData("\r\n\r\nlead\n\r\n")]
    [InlineData("a\r\nb\nc\rd\r\n\ne\n\rf\r\r\ng")]
    [InlineData("a^b\r\nc^d\n\te^f\rg^h")]
    [InlineData("first\r\narg1=second\r\n\r\nthird\r\n")]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("")]
    [InlineData("a^b=c")]
    public void Extract_ShouldPreserveRuntimeParametersOfSeveralLines(string value)
    {
        var sut = ExceptionInsights.Embed(new InvalidOperationException(), MethodBase.GetCurrentMethod(), new object[] { value });

        var evidence = Assert.IsType<MemberEvidence>(ExceptionDescriptor.Extract(sut).Evidence["Thrower"]);

        Assert.Equal(value, Assert.Single(evidence.RuntimeParameters).Value);
    }

    [Theory]
    [InlineData("first\nsecond")]
    [InlineData("first\r\nsecond")]
    [InlineData("first\rsecond")]
    [InlineData("first\r\n\tsecond\n\tthird\r\n")]
    [InlineData("first\r\narg2=injected\r\n\r\nlast")]
    public void Extract_ShouldPreserveMultipleRuntimeParameters_WhenValuesContainLineBreaksAndTabs(string value)
    {
        var sut = ExceptionInsights.Embed(new InvalidOperationException(), MethodBase.GetCurrentMethod(), new object[] { value, null, "trailing" });

        var evidence = Assert.IsType<MemberEvidence>(ExceptionDescriptor.Extract(sut).Evidence["Thrower"]);

        Assert.Equal(3, evidence.RuntimeParameters.Count);
        Assert.Equal(value, evidence.RuntimeParameters["arg1"]);
        Assert.Null(evidence.RuntimeParameters["arg2"]);
        Assert.Equal("trailing", evidence.RuntimeParameters["arg3"]);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void Extract_ShouldSupportCrossPlatformAndLegacyNewlineDelimiters(string lineEnding)
    {
        var thrower = Convert.ToBase64String(Convertible.GetBytes("Sample.Type.Run(String first, String second)"));
        var parameters = Convert.ToBase64String(Convertible.GetBytes(string.Concat(
            "first=line1", lineEnding, "\tline2", lineEnding, "\t\tindented", lineEnding,
            "second=plain")));
        var threadInfo = Convert.ToBase64String(Convertible.GetBytes(string.Concat(
            "ManagedId: 42", lineEnding,
            "Name: worker ^ queue", lineEnding, "\tsecond: detail", lineEnding,
            "IsBackground: True")));
        var processInfo = Convert.ToBase64String(Convertible.GetBytes(string.Concat(
            "Id: 1234", lineEnding,
            "Name: app^worker")));
        var environmentInfo = Convert.ToBase64String(Convertible.GetBytes(string.Concat(
            "CommandLine: tool --flag a^b", lineEnding, "\t--next value", lineEnding,
            "ProcessorCount: 8")));

        var exception = new InvalidOperationException("cross-os");
        exception.Data.Add(ExceptionInsights.Key, string.Join(".", thrower, parameters, threadInfo, processInfo, environmentInfo));

        var sut = ExceptionDescriptor.Extract(exception);

        var member = Assert.IsType<MemberEvidence>(sut.Evidence["Thrower"]);
        Assert.Equal("Sample.Type.Run(String first, String second)", member.MemberSignature);
        Assert.Equal(string.Concat("line1", lineEnding, "line2", lineEnding, "\tindented"), member.RuntimeParameters["first"]);
        Assert.Equal("plain", member.RuntimeParameters["second"]);

        var thread = Assert.IsAssignableFrom<IDictionary<string, object>>(sut.Evidence["Thread"]);
        Assert.Equal((byte)42, thread["ManagedId"]);
        Assert.Equal(string.Concat("worker ^ queue", lineEnding, "second: detail"), thread["Name"]);
        Assert.Equal(true, thread["IsBackground"]);

        var process = Assert.IsAssignableFrom<IDictionary<string, object>>(sut.Evidence["Process"]);
        Assert.Equal(1234, process["Id"]);
        Assert.Equal("app^worker", process["Name"]);

        var environment = Assert.IsAssignableFrom<IDictionary<string, object>>(sut.Evidence["Environment"]);
        Assert.Equal(string.Concat("tool --flag a^b", lineEnding, "--next value"), environment["CommandLine"]);
        Assert.Equal((byte)8, environment["ProcessorCount"]);
    }

    [Theory]
    [InlineData("\n")]
    [InlineData("\r\n")]
    public void Extract_ShouldRemainCompatibleWithLegacySingleLinePayloads(string lineEnding)
    {
        var thrower = Convert.ToBase64String(Convertible.GetBytes("Sample.Legacy.Invoke(String name, String optional)"));
        var parameters = Convert.ToBase64String(Convertible.GetBytes(string.Concat(
            "name=alpha=beta", lineEnding,
            "optional=null")));
        var threadInfo = Convert.ToBase64String(Convertible.GetBytes(string.Concat(
            "Culture: en-US", lineEnding,
            "ManagedId: 7", lineEnding,
            "Name: null", lineEnding,
            "IsBackground: False")));
        var empty = Convert.ToBase64String(Convertible.GetBytes(""));

        var exception = new InvalidOperationException("legacy");
        exception.Data.Add(ExceptionInsights.Key, string.Join(".", thrower, parameters, threadInfo, empty, empty));

        var sut = ExceptionDescriptor.Extract(exception);

        var member = Assert.IsType<MemberEvidence>(sut.Evidence["Thrower"]);
        Assert.Equal("Sample.Legacy.Invoke(String name, String optional)", member.MemberSignature);
        Assert.Equal("alpha=beta", member.RuntimeParameters["name"]);
        Assert.Null(member.RuntimeParameters["optional"]);

        var thread = Assert.IsAssignableFrom<IDictionary<string, object>>(sut.Evidence["Thread"]);
        Assert.Equal("en-US", thread["Culture"]);
        Assert.Equal((byte)7, thread["ManagedId"]);
        Assert.Null(thread["Name"]);
        Assert.Equal(false, thread["IsBackground"]);
        Assert.False(sut.Evidence.ContainsKey("Process"));
        Assert.False(sut.Evidence.ContainsKey("Environment"));
    }

    [Theory]
    [InlineData("worker ^ queue")]
    [InlineData("first\nsecond")]
    [InlineData("first\rsecond")]
    [InlineData("first\r\nsecond: third")]
    [InlineData("first\r\n\tindented")]
    [InlineData("True\n")]
    [InlineData("42\r\n")]
    public void Extract_ShouldPreserveNameOfThread(string name)
    {
        ExceptionDescriptor sut = null;
        Exception failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                sut = ExceptionDescriptor.Extract(ExceptionInsights.Embed(new InvalidOperationException(), MethodBase.GetCurrentMethod(), snapshots: SystemSnapshots.CaptureThreadInfo));
            }
            catch (Exception e)
            {
                failure = e;
            }
        }) { Name = name };
        thread.Start();
        thread.Join();

        Assert.Null(failure);
        Assert.Equal(name, Assert.IsAssignableFrom<IDictionary<string, object>>(sut.Evidence["Thread"])["Name"]);
    }

    [Fact]
    public void Extract_ShouldPreserveBareCarriageReturn_InLegacyUnixPayloads()
    {
        var thrower = Convert.ToBase64String(Convertible.GetBytes("Sample.Legacy.Run(String first, String second)"));
        var parameters = Convert.ToBase64String(Convertible.GetBytes("first=a\rb\nsecond=c"));
        var empty = Convert.ToBase64String(Convertible.GetBytes(""));

        var exception = new InvalidOperationException("legacy-unix-cr");
        exception.Data.Add(ExceptionInsights.Key, string.Join(".", thrower, parameters, empty, empty, empty));

        var sut = ExceptionDescriptor.Extract(exception);

        var member = Assert.IsType<MemberEvidence>(sut.Evidence["Thrower"]);
        Assert.Equal("a\rb", member.RuntimeParameters["first"]);
        Assert.Equal("c", member.RuntimeParameters["second"]);
    }

    [Fact]
    public void Extract_ShouldOmitThrower_WhenExceptionWasNeverThrown()
    {
        var sut = ExceptionDescriptor.Extract(ExceptionInsights.Embed(new InvalidOperationException(), snapshots: SystemSnapshots.CaptureThreadInfo));

        Assert.False(sut.Evidence.ContainsKey("Thrower"));
        Assert.True(sut.Evidence.ContainsKey("Thread"));
    }

    [Fact]
    public void Extract_ShouldIncludeThrower_WhenExceptionHasGenuineThrowLocation()
    {
        InvalidOperationException thrown = null;
        try
        {
            ThrowWithGenuineSite();
        }
        catch (InvalidOperationException ex)
        {
            thrown = ex;
        }

        var sut = ExceptionDescriptor.Extract(ExceptionInsights.Embed(thrown, snapshots: SystemSnapshots.CaptureThreadInfo));

        var evidence = Assert.IsType<MemberEvidence>(sut.Evidence["Thrower"]);
        Assert.Contains(nameof(ThrowWithGenuineSite), evidence.MemberSignature);
        Assert.True(sut.Evidence.ContainsKey("Thread"));
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void ThrowWithGenuineSite()
    {
        throw new InvalidOperationException("thrown");
    }
}
