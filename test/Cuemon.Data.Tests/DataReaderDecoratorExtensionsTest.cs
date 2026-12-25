using System;
using System.Collections.Specialized;
using System.Data;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Linq;
using Codebelt.Extensions.Xunit;
using Cuemon.Text;
using Cuemon.Reflection;
using Xunit;

namespace Cuemon.Data;

/// <summary>
/// Keeps tests that change the process-wide defaults of <see cref="EncodingOptions"/> from running in parallel with other tests.
/// </summary>
[CollectionDefinition(nameof(EncodingDefaultsCollection), DisableParallelization = true)]
public class EncodingDefaultsCollection
{
}

[Collection(nameof(EncodingDefaultsCollection))]
public class DataReaderDecoratorExtensionsTest : Test
{
    public DataReaderDecoratorExtensionsTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void ToEncodedString_ShouldThrowArgumentNullException()
    {
        var sut = Assert.Throws<ArgumentNullException>(() => Decorator.Enclose((IDataReader)null, false).ToEncodedString());
        Assert.Equal("decorator", sut.ParamName);
        Assert.StartsWith("Value cannot be null.", sut.Message);
    }

    [Fact]
    public void ToEncodedString_ShouldThrowArgumentException()
    {
        var file = Decorator.Enclose(typeof(DsvDataReaderTest).Assembly).GetManifestResources("AdventureWorks2022_Product.csv", ManifestResourceMatch.ContainsName).Values.Single();
        using var reader = new DsvDataReader(new StreamReader(file), setup: o => o.Delimiter = ";");
        var sut2 = Assert.Throws<ArgumentException>(() => Decorator.Enclose(reader).ToEncodedString());
        Assert.Equal("reader", sut2.ParamName);
        Assert.StartsWith("The executed command statement appears to contain invalid fields. Expected field count is 1. Actually field count was 25. (Expression 'reader.FieldCount > 1')", sut2.Message);
    }

    [Fact]
    public async Task ToEncodedString_ShouldKeepCharactersIntact_WhenDividedBetweenRows()
    {
        var expected = "{\"name\":\"\U0001F600 blåbærgrød\"}";
        for (var i = 1; i < expected.Length; i++)
        {
            Assert.Equal(expected, Decorator.Enclose(CreateReader(expected.Substring(0, i), expected.Substring(i))).ToEncodedString());
            Assert.Equal(expected, await Decorator.Enclose(CreateReader(expected.Substring(0, i), expected.Substring(i))).ToEncodedStringAsync());
        }
    }

    [Theory]
    [InlineData("a<|>b", "a\U0001F600b")]
    [InlineData("<||>", "\U0001F600")]
    [InlineData("<|><|>", "\U0001F600\U0001F600")]
    [InlineData("a|<", "a\uFFFD")]
    [InlineData("<|b", "\uFFFDb")]
    [InlineData("a|>", "a\uFFFD")]
    [InlineData("e|\u0301", "e\u0301")]
    [InlineData("", "")]
    public void ToStream_ShouldEncodeRowsAsContinuousText(string rows, string expected)
    {
        // an attribute cannot hold an unpaired surrogate; hence < and > represent the high and low surrogate of U+1F600
        var text = rows.Replace('<', '\uD83D').Replace('>', '\uDE00');
        using var sut = Decorator.Enclose(CreateReader(text.Split('|'))).ToStream();

        Assert.Equal(0, sut.Position);
        Assert.Equal(Encoding.UTF8.GetBytes(expected), ToByteArray(sut));
    }

    [Fact]
    public void ToEncodedString_ShouldKeepSurrogatePairsIntact_WhenDividedAtEveryRowBoundary()
    {
        var expected = new StringBuilder("x").Insert(1, "\U0001F600", 5000).ToString(); // odd offset; an even row length divides a pair at every boundary
        var rows = new string[(expected.Length + 2031) / 2032];
        for (var i = 0; i < rows.Length; i++) { rows[i] = expected.Substring(i * 2032, Math.Min(2032, expected.Length - (i * 2032))); }

        Assert.True(char.IsHighSurrogate(rows[0][2031]));
        Assert.Equal(expected, Decorator.Enclose(CreateReader(rows)).ToEncodedString());
    }

    [Fact]
    public void ToStream_ShouldBeEmpty_WhenThereAreNoRows()
    {
        using var sut = Decorator.Enclose(CreateReader()).ToStream();

        Assert.Equal(0, sut.Length);
    }

    [Fact]
    public void ToStream_ShouldThrow_WhenRowHasMissingValue()
    {
        var sut = Assert.Throws<ArgumentNullException>(() => Decorator.Enclose<IDataReader>(new NullDataReader()).ToStream());

        Assert.Equal("decorator", sut.ParamName);
        Assert.StartsWith("The field of the underlying IDataReader cannot be null.", sut.Message);
        Assert.Throws<InvalidCastException>(() => Decorator.Enclose(CreateReader("a", null)).ToStream());
    }

    [Theory]
    [InlineData("utf-8")]
    [InlineData("utf-16")]
    [InlineData("utf-16BE")]
    [InlineData("utf-32")]
    public void ToStream_ShouldUseDefaultEncodingWithSinglePreamble_WhenPreambleIsKept(string encodingName)
    {
        var defaultEncoding = EncodingOptions.DefaultEncoding;
        var defaultPreambleSequence = EncodingOptions.DefaultPreambleSequence;
        try
        {
            EncodingOptions.DefaultEncoding = Encoding.GetEncoding(encodingName);
            EncodingOptions.DefaultPreambleSequence = PreambleSequence.Keep;

            using var sut = Decorator.Enclose(CreateReader("a\uD83D", "\uDE00b")).ToStream();
            using var empty = Decorator.Enclose(CreateReader()).ToStream();

            Assert.Equal(Convertible.GetBytes("a\U0001F600b"), ToByteArray(sut));
            Assert.Equal(0, empty.Length);
        }
        finally
        {
            EncodingOptions.DefaultEncoding = defaultEncoding;
            EncodingOptions.DefaultPreambleSequence = defaultPreambleSequence;
        }
    }

    private static byte[] ToByteArray(Stream stream)
    {
        return Assert.IsType<MemoryStream>(stream).ToArray();
    }

    private static IDataReader CreateReader(params string[] rows)
    {
        var table = new DataTable();
        table.Columns.Add("Text", typeof(string));
        foreach (var row in rows) { table.Rows.Add(row); }
        return table.CreateDataReader();
    }

    private sealed class NullDataReader : DataReader<string>
    {
        public NullDataReader()
        {
            SetFields(new OrderedDictionary { { "Text", null } });
        }

        public override int RowCount { get; protected set; }

        protected override string NullRead => null;

        public override bool Read()
        {
            return RowCount++ == 0;
        }

        protected override string ReadNext(string columns)
        {
            return columns;
        }

        protected override void OnDisposeManagedResources()
        {
        }
    }
}
