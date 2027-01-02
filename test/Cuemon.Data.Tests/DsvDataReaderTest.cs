using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit;
using Cuemon.Reflection;
using Xunit;

namespace Cuemon.Data;
public class DsvDataReaderTest : Test
{
    public DsvDataReaderTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void Read_ShouldReadEmbeddedResourceLineByLine()
    {
        var file = Decorator.Enclose(typeof(DsvDataReaderTest).Assembly).GetManifestResources("DsvDataReaderTest_Wiki.csv", ManifestResourceMatch.ContainsName).Values.Single();
        DsvDataReader reader = null;
        using (reader = new DsvDataReader(new StreamReader(file)))
        {
            while (reader.Read())
            {
                TestOutput.WriteLine(reader.ToString());
            }
        }
        Assert.Equal(5, reader.FieldCount);
        Assert.Equal(4, reader.RowCount);
        Assert.True(reader.Disposed);
        Assert.Throws<ObjectDisposedException>(() => reader.Read());
    }

    [Fact]
    public void Read_ShouldReadLargeEmbeddedResourceLineByLine()
    {
        var file = Decorator.Enclose(typeof(DsvDataReaderTest).Assembly).GetManifestResources("DsvDataReaderTest_100000_SalesRecords.csv", ManifestResourceMatch.ContainsName).Values.Single();
        DsvDataReader reader = null;
        using (reader = new DsvDataReader(new StreamReader(file)))
        {
            while (reader.Read())
            {
                TestOutput.WriteLine(reader.ToString());
            }
        }
        Assert.Equal(14, reader.FieldCount);
        Assert.Equal(100000, reader.RowCount);
        Assert.True(reader.Disposed);
        Assert.Throws<ObjectDisposedException>(() => reader.Read());
    }

    [Fact]
    public async Task ReadAsync_ShouldReadEmbeddedResourceLineByLine()
    {
        var file = Decorator.Enclose(typeof(DsvDataReaderTest).Assembly).GetManifestResources("DsvDataReaderTest_Wiki.csv", ManifestResourceMatch.ContainsName).Values.Single();
        DsvDataReader reader = null;
        using (reader = new DsvDataReader(new StreamReader(file)))
        {
            while (await reader.ReadAsync())
            {
                TestOutput.WriteLine(reader.ToString());
            }
        }
        Assert.Equal(5, reader.FieldCount);
        Assert.Equal(4, reader.RowCount);
        Assert.True(reader.Disposed);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => reader.ReadAsync());
    }

    [Fact]
    public async Task ReadAsync_ShouldReadLargeEmbeddedResourceLineByLineAsync()
    {
        var file = Decorator.Enclose(typeof(DsvDataReaderTest).Assembly).GetManifestResources("DsvDataReaderTest_100000_SalesRecords.csv", ManifestResourceMatch.ContainsName).Values.Single();
        DsvDataReader reader = null;
        using (reader = new DsvDataReader(new StreamReader(file)))
        {
            while (await reader.ReadAsync())
            {
                TestOutput.WriteLine(reader.ToString());
            }
        }
        Assert.Equal(14, reader.FieldCount);
        Assert.Equal(100000, reader.RowCount);
        Assert.True(reader.Disposed);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => reader.ReadAsync());
    }

    [Theory]
    [InlineData("\"a,b\",c\n3,4", "\"a,b\"|c||3|4")] // quoted first field
    [InlineData("1,\"a,b\"\n3,4", "1|\"a,b\"||3|4")] // quoted last field
    [InlineData("1,\"a\n\nb\"\n3,4", "1|\"a\n\nb\"||3|4")] // quoted field spanning lines, of which one is blank
    [InlineData("1,\"a \"\"b\"\", c\"\n3,4", "1|\"a \"\"b\"\", c\"||3|4")] // escaped qualifier
    [InlineData("1,\n,4", "1||||4")] // empty fields
    [InlineData("1,2\n\n3,4\n\n", "1|2||3|4")] // blank lines between and after records
    public async Task Read_ShouldPreserveEveryField(string dsv, string expected)
    {
        Assert.Equal(expected, await ReadAllAsync(dsv, reader => Task.FromResult(reader.Read())));
        Assert.Equal(expected, await ReadAllAsync(dsv, reader => reader.ReadAsync()));
    }

    [Theory]
    [InlineData("\"\",,\"\"", "\"\"", "", "\"\"")]
    [InlineData(",,", "", "", "")]
    [InlineData("a,\"b,c\",d", "a", "\"b,c\"", "d")]
    [InlineData("\"a\r\nb\",c,d", "\"a\nb\"", "c", "d")]
    [InlineData("a,\"b\r\n\r\nc\",d", "a", "\"b\n\nc\"", "d")]
    [InlineData("a,b,\"c\rd\"", "a", "b", "\"c\nd\"")]
    [InlineData("a, \"b,c\" ,d", "a", " \"b,c\" ", "d")]
    [InlineData("a,prefix\"b,c\"suffix,d", "a", "prefix\"b,c\"suffix", "d")]
    [InlineData("a, \"b\nc\" ,d", "a", " \"b\nc\" ", "d")]
    [InlineData("a,b,", "a", "b", "")]
    public async Task Read_ShouldPreserveRawFieldsAndNormalizeEmbeddedNewlines(string record, string first, string middle, string last)
    {
        foreach (var asynchronous in new[] { false, true })
        {
            using (var reader = CreateReader(record + "\r\n\rnext,row,here\r\n", "x,y,z"))
            {
                Assert.True(await ReadAsync(reader, asynchronous));
                Assert.Equal(new object[] { first, middle, last }, GetValues(reader));
                Assert.Equal(1, reader.RowCount);
                Assert.True(await ReadAsync(reader, asynchronous));
                Assert.Equal(new object[] { "next", "row", "here" }, GetValues(reader));
                Assert.False(await ReadAsync(reader, asynchronous));
                Assert.False(await ReadAsync(reader, asynchronous));
                Assert.Equal(2, reader.RowCount);
            }
        }
    }

    [Theory]
    [InlineData("1")]
    [InlineData("\"1\"")]
    [InlineData("\"a\nb\"")]
    [InlineData("1,2,3,4")]
    [InlineData("1,2,")]
    [InlineData(" ")]
    public async Task Read_ShouldRejectMalformedRecordWithoutConsumingNextRecord(string malformed)
    {
        foreach (var asynchronous in new[] { false, true })
        {
            using (var reader = CreateReader("a,b\n" + malformed + "\n3,4"))
            {
                Assert.True(await ReadAsync(reader, asynchronous));
                await Assert.ThrowsAsync<InvalidOperationException>(async () => await ReadAsync(reader, asynchronous));
                Assert.Equal(1, reader.RowCount);
                Assert.Equal(new object[] { "a", "b" }, GetValues(reader));
                Assert.True(await ReadAsync(reader, asynchronous));
                Assert.Equal(new object[] { "3", "4" }, GetValues(reader));
                Assert.Equal(2, reader.RowCount);
                Assert.False(await ReadAsync(reader, asynchronous));
            }
        }
    }

    [Theory]
    [InlineData("\"open")]
    [InlineData("1,\"open\n3,4")]
    [InlineData("1,\"open\"\"")]
    public async Task Read_ShouldRejectUnclosedQuotationAtEndOfStream(string record)
    {
        foreach (var asynchronous in new[] { false, true })
        {
            using (var reader = CreateReader(record))
            {
                await Assert.ThrowsAsync<InvalidOperationException>(async () => await ReadAsync(reader, asynchronous));
                Assert.Equal(0, reader.RowCount);
                Assert.False(await ReadAsync(reader, asynchronous));
            }
        }
    }

    [Theory]
    [InlineData(";", "'", "'a;b';''", "'a;b'", "''")]
    [InlineData("|", "\"", "\"a|b\"|", "\"a|b\"", "")]
    [InlineData("\t", "\"", "\t", "", "")]
    public async Task Read_ShouldHonorConfiguredDelimiterAndQualifier(string delimiter, string qualifier, string record, string first, string second)
    {
        foreach (var asynchronous in new[] { false, true })
        {
            using (var reader = new DsvDataReader(new StreamReader(new MemoryStream(Encoding.UTF8.GetBytes("x" + delimiter + "y\n" + record))), parser: field => field, setup: o =>
            {
                o.Delimiter = delimiter;
                o.Qualifier = qualifier;
            }))
            {
                Assert.Equal(new[] { "x", "y" }, reader.Header);
                Assert.True(await ReadAsync(reader, asynchronous));
                Assert.Equal(new object[] { first, second }, GetValues(reader));
                Assert.False(await ReadAsync(reader, asynchronous));
            }
        }
    }

    [Fact]
    public void Read_ShouldPreserveTrailingEmptyHeaderAndNullParserValues()
    {
        using (var reader = new DsvDataReader(new StreamReader(new MemoryStream(Encoding.UTF8.GetBytes("a;\nvalue;\n;last"))), parser: s => s.Length == 0 ? null : s, setup: o => o.Delimiter = ";"))
        {
            Assert.Equal(new[] { "a", "" }, reader.Header);
            Assert.Equal(2, reader.FieldCount);
            Assert.True(reader.Read());
            Assert.Equal("value", reader[0]);
            Assert.True(reader.IsDBNull(1));
            Assert.True(reader.Read());
            Assert.True(reader.IsDBNull(0));
            Assert.Equal("last", reader[1]);
            Assert.False(reader.Read());
        }
    }

    [Fact]
    public void Read_ShouldHonorFormatProviderAndDefaultParser()
    {
        using (var reader = new DsvDataReader(new StreamReader(new MemoryStream(Encoding.UTF8.GetBytes("amount;quantity\n12,5;2"))), setup: o =>
        {
            o.Delimiter = ";";
            o.FormatProvider = CultureInfo.GetCultureInfo("da-DK");
        }))
        {
            Assert.True(reader.Read());
            Assert.Equal(12.5m, reader.GetDecimal(0));
            Assert.Equal(2, reader.GetInt32(1));
            Assert.False(reader.Read());
        }
    }

    [Fact]
    public void Read_ShouldReportActualFieldCount_WhenRecordHasExcessFields()
    {
        using (var reader = CreateReader("1,2,3,4"))
        {
            var exception = Assert.Throws<InvalidOperationException>(() => reader.Read());
            Assert.Contains("Line 1", exception.Message);
            Assert.Contains("Actual columns: 4. Expected: 2.", exception.Message);
        }
    }

    [Fact]
    public void Read_ShouldPreserveSingleColumn_WhenHeaderContainsQualifiedDelimiter()
    {
        using (var reader = CreateReader("\n\"\"\r\nplain\r\n\n", "\"x,y\""))
        {
            Assert.Equal(new[] { "\"x,y\"" }, reader.Header);
            Assert.Equal(1, reader.FieldCount);
            Assert.True(reader.Read());
            Assert.Equal("\"\"", reader[0]);
            Assert.True(reader.Read());
            Assert.Equal("plain", reader[0]);
            Assert.False(reader.Read());
            Assert.Equal(2, reader.RowCount);
        }

        using (var stream = new StreamReader(new MemoryStream()))
        {
            Assert.Throws<ArgumentException>(() => new DsvDataReader(stream, "single"));
        }
    }

    [Fact]
    public void Read_ShouldPreserveQualifiedValuesForDataTransfer()
    {
        using (var reader = CreateReader("\"a,b\",\n1,\"c\nd\""))
        {
            var rows = DataTransfer.GetRows(reader);

            Assert.Equal(2, rows.Count);
            Assert.Equal(new[] { "x", "y" }, rows.ColumnNames.ToArray());
            Assert.Equal("\"a,b\"", rows[0]["x"]);
            Assert.Equal("", rows[0]["y"]);
            Assert.Equal("1", rows[1]["x"]);
            Assert.Equal("\"c\nd\"", rows[1]["y"]);
        }
    }

    [Theory]
    [InlineData("1\n3,4")]
    [InlineData("1,2,3\n3,4")]
    public void Read_ShouldThrowInvalidOperationException_WhenRecordDoesNotMatchHeader(string dsv)
    {
        using (var reader = CreateReader(dsv))
        {
            Assert.Throws<InvalidOperationException>(() => reader.Read());
        }
    }

    private static async Task<string> ReadAllAsync(string dsv, Func<DsvDataReader, Task<bool>> read)
    {
        using (var reader = CreateReader(dsv))
        {
            var records = new List<string>();
            while (await read(reader))
            {
                records.Add($"{reader[0]}|{reader[1]}");
            }
            return string.Join("||", records);
        }
    }

    private static Task<bool> ReadAsync(DsvDataReader reader, bool asynchronous)
    {
        return asynchronous ? reader.ReadAsync() : Task.FromResult(reader.Read());
    }

    private static object[] GetValues(DsvDataReader reader)
    {
        var values = new object[reader.FieldCount];
        Assert.Equal(values.Length, reader.GetValues(values));
        return values;
    }

    private static DsvDataReader CreateReader(string dsv, string header = "x,y")
    {
        return new DsvDataReader(new StreamReader(new MemoryStream(Encoding.UTF8.GetBytes(dsv))), header, field => field);
    }
}
