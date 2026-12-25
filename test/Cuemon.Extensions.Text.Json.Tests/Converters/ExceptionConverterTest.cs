using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Extensions.Text.Json.Converters;
public class ExceptionConverterTest : Test
{
    public ExceptionConverterTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void Read_ShouldOnlyReadItsOwnObject_WhenPartOfAnotherObject()
    {
        foreach (var policy in new[] { null, JsonNamingPolicy.CamelCase, JsonNamingPolicy.SnakeCaseLower, new PrefixNamingPolicy() })
        {
            var options = new JsonSerializerOptions() { PropertyNamingPolicy = policy };
            options.Converters.Add(new ExceptionConverter());
            var expected = new Report() { Before = 1, Failure = new ArgumentException("Outer.", "id", new InvalidOperationException("Inner.")), After = 2 };

            var json = JsonSerializer.Serialize(expected, options);
            TestOutput.WriteLine(json);
            var actual = JsonSerializer.Deserialize<Report>(json, options);

            Assert.Equal(1, actual.Before);
            Assert.Equal(2, actual.After);
            var failure = Assert.IsType<ArgumentException>(actual.Failure);
            Assert.StartsWith("Outer.", failure.Message);
            Assert.Equal("id", failure.ParamName);
            Assert.Equal("Inner.", Assert.IsType<InvalidOperationException>(failure.InnerException).Message);
        }
    }

    [Fact]
    public void Read_ShouldStopAtItsOwnEndObject_WhenInnerExceptionsAreNested()
    {
        var json = Encoding.UTF8.GetBytes("""{"Failure":{"Type":"System.InvalidOperationException","Message":"1","Inner":{"Type":"System.InvalidOperationException","Message":"2"}},"After":2}""");
        var reader = new Utf8JsonReader(json);
        reader.Read();
        reader.Read();
        reader.Read();
        var depth = reader.CurrentDepth;

        var actual = new ExceptionConverter().Read(ref reader, typeof(Exception), new JsonSerializerOptions());

        Assert.Equal("2", actual.InnerException.Message);
        Assert.Equal(JsonTokenType.EndObject, reader.TokenType);
        Assert.Equal(depth, reader.CurrentDepth);
        Assert.True(reader.Read());
        Assert.Equal("After", reader.GetString());
    }

    [Fact]
    public void Read_ShouldReadEveryException_WhenPartOfAnArray()
    {
        var options = new JsonSerializerOptions();
        options.Converters.Add(new ExceptionConverter());

        var json = JsonSerializer.Serialize(new Exception[] { new InvalidOperationException("1", new ArithmeticException("2")), new ArithmeticException("3") }, options);
        var actual = JsonSerializer.Deserialize<Exception[]>(json, options);

        Assert.Equal(2, actual.Length);
        Assert.Equal("2", Assert.IsType<ArithmeticException>(actual[0].InnerException).Message);
        Assert.Equal("3", Assert.IsType<ArithmeticException>(actual[1]).Message);
    }

    [Fact]
    public async Task Read_ShouldReadExceptionAndSkipUnknownMember_WhenStreamIsBufferedInParts()
    {
        var options = new JsonSerializerOptions() { DefaultBufferSize = 1 };
        options.Converters.Add(new ExceptionConverter());
        var unknown = new string('x', 4096);

        using (var stream = new MemoryStream(Encoding.UTF8.GetBytes($$"""{"Before":1,"Failure":{"Type":"System.InvalidOperationException","Unknown":["{{unknown}}"],"Message":"own"},"After":2}""")))
        {
            var actual = await JsonSerializer.DeserializeAsync<Report>(stream, options, TestContext.Current.CancellationToken);

            Assert.Equal(1, actual.Before);
            Assert.Equal("own", actual.Failure.Message);
            Assert.Equal(2, actual.After);
        }
    }

    [Theory]
    [InlineData("""{"Message":"nested"}""")]
    [InlineData("""{"Type":"System.ArithmeticException","Message":"nested"}""")]
    [InlineData("""[{"Message":"nested"}]""")]
    public void Read_ShouldSkipUnknownMember(string unknown)
    {
        var options = new JsonSerializerOptions();
        options.Converters.Add(new ExceptionConverter());

        var actual = JsonSerializer.Deserialize<Exception>($$"""{"Type":"System.InvalidOperationException","Unknown":{{unknown}},"Message":"own"}""", options);

        Assert.Equal("own", Assert.IsType<InvalidOperationException>(actual).Message);
        Assert.Null(actual.InnerException);
    }

    [Fact]
    public void Read_ShouldMatchNameOfProperty_WhenNamingPolicyMakesNamesCollide()
    {
        var options = new JsonSerializerOptions() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
        options.Converters.Add(new ExceptionConverter());

        var json = JsonSerializer.Serialize(new AmbiguousException("Ambiguous.") { StatusCode = 1, Status_Code = 2 }, options);
        TestOutput.WriteLine(json);
        var actual = JsonSerializer.Deserialize<AmbiguousException>(json, options);

        Assert.Equal(0, actual.StatusCode);
        Assert.Equal(2, actual.Status_Code);
    }

    public class AmbiguousException : Exception
    {
        public AmbiguousException()
        {
        }

        public AmbiguousException(string message) : base(message)
        {
        }

        public int StatusCode { get; set; }

        public int Status_Code { get; set; }
    }

    private sealed class PrefixNamingPolicy : JsonNamingPolicy
    {
        public override string ConvertName(string name)
        {
            return "x-" + name;
        }
    }

    public class Report
    {
        public int Before { get; set; }

        public Exception Failure { get; set; }

        public int After { get; set; }
    }
}
