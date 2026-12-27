using System;
using System.Collections;
using System.Collections.Specialized;
using System.Data;
using System.IO;
using System.Linq;
using System.Xml;
using Codebelt.Extensions.Xunit;
using Cuemon.Data.Xml;
using Cuemon.Extensions.Data;
using Cuemon.Reflection;
using Xunit;

namespace Cuemon.Data;
public class DataTransferTest : Test
{
    public DataTransferTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void ShouldExposeRowsColumnsAndTypedValues()
    {
        using var reader = CreateDataTable().CreateDataReader();

        var rows = DataTransfer.GetRows(reader);
        var first = rows[0];
        var second = rows[1];
        var columns = first.Columns;
        var enumerable = (IEnumerable)rows;

        Assert.Equal(2, rows.Count);
        Assert.Equal(new[] { "Id", "Name", "Created", "Notes" }, rows.ColumnNames.ToArray());
        Assert.True(rows.Contains(first));
        Assert.Equal(0, rows.IndexOf(first));
        Assert.True(enumerable.GetEnumerator().MoveNext());

        Assert.Equal(1, first.Number);
        Assert.Equal(4, columns.Count);
        Assert.Equal("Id", columns[0].Name);
        Assert.Equal(typeof(int), columns[0].DataType);
        Assert.Equal("Id", columns[0].ToString());
        Assert.Same(columns[0], columns["Id"]);
        Assert.Null(columns["Missing"]);

        Assert.Equal(1, first[(DataTransferColumn)columns[0]]);
        Assert.Equal("Alice", first["Name"]);
        Assert.Null(first[(DataTransferColumn)null]);
        Assert.Null(first["Missing"]);
        Assert.Null(first[-1]);
        Assert.Equal(1, first.As<int>(0));
        Assert.Equal(1, first.As<int>(columns[0]));
        Assert.Equal(new DateTime(2024, 1, 2, 3, 4, 5, DateTimeKind.Utc), first.As<DateTime>("Created"));
        Assert.Throws<TypeArgumentOutOfRangeException>(() => first.As<Guid>(0));
        Assert.Null(second["Notes"]);

        var rowText = first.ToString();
        TestOutput.WriteLine(rowText);
        Assert.Contains("Id=1 [Int32]", rowText);
        Assert.Contains("Name=Alice [String]", rowText);
    }

    [Fact]
    public void ShouldValidateReaderArguments()
    {
        Assert.Throws<ArgumentNullException>(() => DataTransfer.GetRows(null));
        Assert.Throws<ArgumentNullException>(() => DataTransfer.GetColumns(null));

        using var closedReader = CreateDataTable().CreateDataReader();
        closedReader.Close();

        Assert.Throws<ArgumentException>(() => DataTransfer.GetRows(closedReader));
        Assert.Throws<ArgumentException>(() => DataTransfer.GetColumns(closedReader));
    }

    [Fact]
    public void ShouldReturnColumns_WhenReaderHasBeenRead()
    {
        using var reader = CreateDataTable().CreateDataReader();

        Assert.True(reader.Read());

        var columns = DataTransfer.GetColumns(reader);

        Assert.Equal(4, columns.Count);
        Assert.Equal("Created", columns[2].Name);
        Assert.Equal(typeof(DateTime), columns[2].DataType);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GetRows_ShouldPreserveMissingValue_WhenOtherRowsHaveValue(bool useDbNull)
    {
        using var reader = CreateQuantityReader(useDbNull ? DBNull.Value : null);

        var rows = DataTransfer.GetRows(reader);

        Assert.Equal(new object[] { null, 2, null }, rows.Select(row => row["Quantity"]));
        Assert.Equal(new object[] { "alpha", "beta", "gamma" }, rows.Select(row => row["Name"]));
    }

    [Fact]
    public void GetRows_ShouldPreserveMissingValue_WhenColumnIsValueType()
    {
        var table = new DataTable();
        table.Columns.Add("Quantity", typeof(int));
        table.Rows.Add(DBNull.Value);
        table.Rows.Add(2);
        using var reader = table.CreateDataReader();

        var rows = DataTransfer.GetRows(reader);

        Assert.Equal(new object[] { null, 2 }, rows.Select(row => row["Quantity"]));
        Assert.Equal(typeof(int), rows[0].Columns["Quantity"].DataType);
    }

    [Fact]
    public void GetColumns_ShouldDescribeMissingValueAsObject()
    {
        using var reader = CreateQuantityReader(null);

        Assert.True(reader.Read());
        Assert.Equal(new[] { typeof(object), typeof(string) }, DataTransfer.GetColumns(reader).Select(column => column.DataType));
        Assert.True(reader.Read());
        Assert.Equal(new[] { typeof(int), typeof(string) }, DataTransfer.GetColumns(reader).Select(column => column.DataType));
    }

    [Fact]
    public void GetRows_ShouldReadDistinctRowsAndColumns_WhenUsingXmlDataReader()
    {
        DataTransferRowCollection rows;
        using (var reader = CreateXmlDataReader("<r><i>1</i><i>2</i><i>3</i></r>"))
        {
            rows = DataTransfer.GetRows(reader);
            Assert.False(((IDataReader)reader).IsClosed);
            Assert.Equal(3, reader.RowCount);
            Assert.False(reader.Read());
        }

        Assert.Equal(3, rows.Count);
        Assert.Equal(new object[] { (byte)1, (byte)2, (byte)3 }, rows.Select(row => row[0]).ToArray());
        Assert.Equal(new[] { "i" }, rows.ColumnNames.ToArray());
        Assert.Equal(new[] { 1, 2, 3 }, rows.Select(row => row.Number).ToArray());
        Assert.Equal(new object[] { (byte)1, (byte)2, (byte)3 }, rows.Select(row => row["i"]).ToArray());
        Assert.Equal(new object[] { (byte)1, (byte)2, (byte)3 }, rows.Select(row => row[rows[0].Columns["i"]]).ToArray());
        Assert.Equal(new byte[] { 1, 2, 3 }, rows.Select(row => row.As<byte>(0)).ToArray());
        Assert.Equal(new byte[] { 1, 2, 3 }, rows.Select(row => row.As<byte>("i")).ToArray());
        Assert.Equal(new byte[] { 1, 2, 3 }, rows.Select(row => row.As<byte>(rows[0].Columns["i"])).ToArray());
        Assert.All(rows, row =>
        {
            Assert.Single(row.Columns);
            Assert.Equal("i", row.Columns[0].Name);
            Assert.Equal(typeof(byte), row.Columns[0].DataType);
        });
        Assert.Equal("i=1 [Byte]", rows[0].ToString());
        Assert.Equal("i=2 [Byte]", rows[1].ToString());
        Assert.Equal("i=3 [Byte]", rows[2].ToString());

        using var readerForExtension = CreateXmlDataReader("<r><i>1</i><i>2</i><i>3</i></r>");
        var extensionRows = readerForExtension.ToRows();
        Assert.Equal(new[] { "i" }, extensionRows.ColumnNames.ToArray());
        Assert.Equal(new object[] { (byte)1, (byte)2, (byte)3 }, extensionRows.Select(row => row[0]).ToArray());
    }

    [Fact]
    public void GetRows_ShouldHandleEmptyAndSingleRecordReaders()
    {
        var emptyTable = new DataTable();
        emptyTable.Columns.Add("Id", typeof(int));
        emptyTable.Columns.Add("Name", typeof(string));
        using (var tableReader = emptyTable.CreateDataReader())
        {
            var rows = DataTransfer.GetRows(tableReader);
            Assert.Equal(0, rows.Count);
            Assert.Equal(new[] { "Id", "Name" }, rows.ColumnNames.ToArray());
            Assert.False(tableReader.IsClosed);
        }

        using (var dsvReader = new DsvDataReader(new StreamReader(new MemoryStream(Convertible.GetBytes("Id;Name"))), setup: o => o.Delimiter = ";"))
        {
            var rows = DataTransfer.GetRows(dsvReader);
            Assert.Equal(0, rows.Count);
            Assert.Equal(new[] { "Id", "Name" }, rows.ColumnNames.ToArray());
            Assert.False(((IDataReader)dsvReader).IsClosed);
        }

        using (var emptyXml = CreateXmlDataReader("<r />"))
        {
            var rows = DataTransfer.GetRows(emptyXml);
            Assert.Equal(0, rows.Count);
            Assert.Empty(rows.ColumnNames);
            Assert.False(((IDataReader)emptyXml).IsClosed);
        }

        using (var singleXml = CreateXmlDataReader("<r><i>42</i></r>"))
        {
            var rows = DataTransfer.GetRows(singleXml);
            Assert.Equal(1, rows.Count);
            Assert.Equal(new[] { "i" }, rows.ColumnNames.ToArray());
            Assert.Equal((byte)42, rows[0][0]);
            Assert.Equal((byte)42, rows[0]["i"]);
            Assert.Equal("i=42 [Byte]", rows[0].ToString());
        }
    }

    [Fact]
    public void GetRows_ShouldHandleVariableWidthRows_WhenSubsequentRowIsNarrower()
    {
        using var reader = CreateXmlDataReader("<r><a x=\"1\" y=\"2\"/><b x=\"3\"/><c x=\"4\" y=\"5\"/></r>");

        var rows = DataTransfer.GetRows(reader);

        Assert.Equal(3, rows.Count);
        Assert.Equal(new[] { "x", "y" }, rows.ColumnNames.ToArray());

        Assert.Equal(2, rows[0].Columns.Count);
        Assert.Equal((byte)1, rows[0][0]);
        Assert.Equal((byte)2, rows[0][1]);
        Assert.Equal("x=1 [Byte],y=2 [Byte]", rows[0].ToString());

        Assert.Single(rows[1].Columns);
        Assert.Equal((byte)3, rows[1][0]);
        Assert.Equal((byte)3, rows[1]["x"]);
        Assert.Null(rows[1]["y"]);
        Assert.Null(rows[1][rows[0].Columns["y"]]);
        Assert.Equal((byte)0, rows[1].As<byte>("y"));
        Assert.Equal((byte)0, rows[1].As<byte>(rows[0].Columns["y"]));
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = rows[1][1]);
        Assert.Equal("x=3 [Byte]", rows[1].ToString());

        Assert.Equal(2, rows[2].Columns.Count);
        Assert.Equal((byte)4, rows[2][0]);
        Assert.Equal((byte)5, rows[2][1]);
        Assert.Equal((byte)4, rows[2]["x"]);
        Assert.Equal((byte)5, rows[2]["y"]);
        Assert.Equal("x=4 [Byte],y=5 [Byte]", rows[2].ToString());
    }

    [Fact]
    public void GetRows_ShouldHandleVariableWidthRows_WhenSubsequentRowIsWider()
    {
        using var reader = CreateXmlDataReader("<r><a x=\"1\"/><b x=\"2\" y=\"3\"/><c x=\"4\"/></r>");

        var rows = DataTransfer.GetRows(reader);

        Assert.Equal(3, rows.Count);
        Assert.Equal(new[] { "x", "y" }, rows.ColumnNames.ToArray());

        Assert.Single(rows[0].Columns);
        Assert.Equal((byte)1, rows[0][0]);
        Assert.Equal((byte)1, rows[0]["x"]);
        Assert.Null(rows[0]["y"]);
        Assert.Null(rows[0][rows[1].Columns["y"]]);
        Assert.Equal("x=1 [Byte]", rows[0].ToString());

        Assert.Equal(2, rows[1].Columns.Count);
        Assert.Equal((byte)2, rows[1][0]);
        Assert.Equal((byte)3, rows[1][1]);
        Assert.Equal((byte)2, rows[1]["x"]);
        Assert.Equal((byte)3, rows[1]["y"]);
        Assert.Equal((byte)3, rows[1].As<byte>(1));
        Assert.Equal((byte)3, rows[1].As<byte>("y"));
        Assert.Equal("x=2 [Byte],y=3 [Byte]", rows[1].ToString());

        Assert.Single(rows[2].Columns);
        Assert.Equal((byte)4, rows[2][0]);
        Assert.Equal((byte)4, rows[2]["x"]);
        Assert.Null(rows[2]["y"]);
        Assert.Equal("x=4 [Byte]", rows[2].ToString());
    }

    [Fact]
    public void GetRows_ShouldHandleHeterogeneousColumnNames_WhenUsingXmlDataReader()
    {
        using (var reader = CreateXmlDataReader("<r><a x=\"1\" y=\"2\"/><b y=\"3\" z=\"4\"/><c z=\"5\"/></r>"))
        {
            var rows = DataTransfer.GetRows(reader);

            Assert.Equal(3, rows.Count);
            Assert.Equal(new[] { "x", "y", "z" }, rows.ColumnNames.ToArray());

            Assert.Equal((byte)1, rows[0]["x"]);
            Assert.Equal((byte)2, rows[0]["y"]);
            Assert.Null(rows[0]["z"]);

            Assert.Null(rows[1]["x"]);
            Assert.Equal((byte)3, rows[1]["y"]);
            Assert.Equal((byte)4, rows[1]["z"]);
            Assert.Null(rows[1][rows[0].Columns["x"]]);
            Assert.Equal((byte)3, rows[1][rows[0].Columns["y"]]);
            Assert.Equal((byte)3, rows[1].As<byte>(rows[0].Columns["y"]));

            Assert.Null(rows[2]["x"]);
            Assert.Null(rows[2]["y"]);
            Assert.Equal((byte)5, rows[2]["z"]);
            Assert.Equal((byte)5, rows[2][0]);
            Assert.Equal("z=5 [Byte]", rows[2].ToString());
        }

        var file = Decorator.Enclose(typeof(DataTransferTest).Assembly).GetManifestResources("Professional.xml", ManifestResourceMatch.ContainsName).Values.Single();
        using (var xmlReader = new XmlDataReader(XmlReader.Create(file)))
        {
            var rows = DataTransfer.GetRows(xmlReader);

            Assert.Equal(345, rows.Count);
            Assert.Equal("offlineServicing", rows[0]["pass"]);
            Assert.Equal("Microsoft-Windows-Audio-AudioCore", rows[1]["name"]);
            Assert.Equal("amd64", rows[1]["processorArchitecture"]);
            Assert.Null(rows[1]["pass"]);
            Assert.Equal((byte)2, rows[2]["Start_AudioSrv"]);
            Assert.Contains("pass", rows.ColumnNames);
            Assert.Contains("name", rows.ColumnNames);
            Assert.Contains("Start_AudioSrv", rows.ColumnNames);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GetRows_ShouldPreserveMissingValue_WhenUsingDelayedSchemaXmlDataReader(bool useDbNull)
    {
        object missingValue = useDbNull ? DBNull.Value : null;
        using var reader = new XmlDataReader(
            XmlReader.Create(new StringReader("<r><a Quantity=\"\" Name=\"alpha\"/><b Quantity=\"2\" Name=\"beta\"/><c Quantity=\"\" Name=\"gamma\"/></r>")),
            parser: value =>
            {
                if (value.Length == 0) { return missingValue; }
                return int.TryParse(value, out var quantity) ? quantity : value;
            });

        var rows = DataTransfer.GetRows(reader);

        Assert.Equal(3, rows.Count);
        Assert.Equal(new[] { "Quantity", "Name" }, rows.ColumnNames.ToArray());
        Assert.Equal(new object[] { null, 2, null }, rows.Select(row => row["Quantity"]).ToArray());
        Assert.Equal(new object[] { "alpha", "beta", "gamma" }, rows.Select(row => row["Name"]).ToArray());
        Assert.Equal(useDbNull ? typeof(DBNull) : typeof(object), rows[0].Columns["Quantity"].DataType);
        Assert.Equal(typeof(int), rows[1].Columns["Quantity"].DataType);
        Assert.Equal(2, rows[1].As<int>("Quantity"));
        Assert.Equal(2, rows[1].As<int>(0));
        if (useDbNull)
        {
            Assert.Throws<TypeArgumentOutOfRangeException>(() => rows[1].As<DBNull>("Quantity"));
        }
        else
        {
            Assert.Throws<TypeArgumentOutOfRangeException>(() => rows[1].As<object>("Quantity"));
        }
        Assert.Equal("Quantity=2 [Int32],Name=beta [String]", rows[1].ToString());
        Assert.Same(rows[0].Columns, rows[2].Columns);
        Assert.Contains("Name=alpha [String]", rows[0].ToString());
    }

    [Fact]
    public void GetRows_ShouldTrackPerRowFieldTypes_WhenXmlDataReaderInfersVaryingTypes()
    {
        const string xml = "<r><i>1</i><i>256</i><i>Hello</i></r>";

        var expectedTypes = new Type[3];
        using (var probe = CreateXmlDataReader(xml))
        {
            var idx = 0;
            while (probe.Read())
            {
                expectedTypes[idx++] = probe.GetFieldType(0);
            }
        }

        using var reader = CreateXmlDataReader(xml);
        var rows = DataTransfer.GetRows(reader);

        Assert.Equal(3, rows.Count);
        Assert.Equal(new[] { "i" }, rows.ColumnNames.ToArray());

        Assert.Equal(typeof(byte), expectedTypes[0]);
        Assert.Equal(typeof(int), expectedTypes[1]);
        Assert.Equal(typeof(string), expectedTypes[2]);

        Assert.Equal(typeof(byte), rows[0].Columns[0].DataType);
        Assert.Equal((byte)1, rows[0][0]);
        Assert.Equal((byte)1, rows[0].As<byte>(0));
        Assert.Equal("i=1 [Byte]", rows[0].ToString());

        Assert.Equal(typeof(int), rows[1].Columns[0].DataType);
        Assert.Equal(256, rows[1][0]);
        Assert.Equal(256, rows[1].As<int>(0));
        Assert.Throws<TypeArgumentOutOfRangeException>(() => rows[1].As<byte>(0));
        Assert.Equal("i=256 [Int32]", rows[1].ToString());

        Assert.Equal(typeof(string), rows[2].Columns[0].DataType);
        Assert.Equal("Hello", rows[2][0]);
        Assert.Equal("Hello", rows[2].As<string>(0));
        Assert.Throws<TypeArgumentOutOfRangeException>(() => rows[2].As<byte>(0));
        Assert.Equal("i=Hello [String]", rows[2].ToString());
    }

    [Fact]
    public void GetRows_ShouldTrackPerRowFieldTypes_WhenControlledDelayedReaderVariesRuntimeTypes()
    {
        using var reader = CustomDelayedDataReader.Create(
            new OrderedDictionary(StringComparer.OrdinalIgnoreCase) { { "Value", (byte)1 } },
            new OrderedDictionary(StringComparer.OrdinalIgnoreCase) { { "Value", 256 } },
            new OrderedDictionary(StringComparer.OrdinalIgnoreCase) { { "Value", "Hello" } },
            new OrderedDictionary(StringComparer.OrdinalIgnoreCase) { { "Value", "World" } });

        var rows = DataTransfer.GetRows(reader);

        Assert.Equal(4, rows.Count);
        Assert.Equal(new[] { "Value" }, rows.ColumnNames.ToArray());

        Assert.Equal(typeof(byte), rows[0].Columns[0].DataType);
        Assert.Equal((byte)1, rows[0].As<byte>(0));
        Assert.Equal("Value=1 [Byte]", rows[0].ToString());

        Assert.Equal(typeof(int), rows[1].Columns[0].DataType);
        Assert.Equal(256, rows[1].As<int>(0));
        Assert.Throws<TypeArgumentOutOfRangeException>(() => rows[1].As<byte>(0));
        Assert.Equal("Value=256 [Int32]", rows[1].ToString());

        Assert.Equal(typeof(string), rows[2].Columns[0].DataType);
        Assert.Equal("Hello", rows[2].As<string>(0));
        Assert.Throws<TypeArgumentOutOfRangeException>(() => rows[2].As<byte>(0));
        Assert.Equal("Value=Hello [String]", rows[2].ToString());

        Assert.Same(rows[2].Columns, rows[3].Columns);
        Assert.Equal("World", rows[3].As<string>(0));
        Assert.Equal("Value=World [String]", rows[3].ToString());
    }

    [Fact]
    public void GetRows_ShouldResolveCrossRowDataTransferColumns_AcrossReorderedDuplicateUnnamedAndIndependentSchemas()
    {
        using (var reordered = CreateXmlDataReader("<r><a x=\"1\" y=\"2\"/><b y=\"3\" x=\"4\"/></r>"))
        {
            var rows = DataTransfer.GetRows(reordered);

            Assert.Equal(new[] { "x", "y" }, rows.ColumnNames.ToArray());
            Assert.Equal((byte)4, rows[1][rows[0].Columns["x"]]);
            Assert.Equal((byte)3, rows[1][rows[0].Columns["y"]]);
            Assert.Equal((byte)4, rows[1].As<byte>(rows[0].Columns["x"]));
            Assert.Equal((byte)3, rows[1].As<byte>(rows[0].Columns["y"]));
        }

        using (var duplicateReader = new PositionalDataReader(
            new[] { ("Id", typeof(int)), ("Id", typeof(int)) },
            new object[] { 10, 20 },
            new object[] { 30, 40 }))
        {
            var rows = DataTransfer.GetRows(duplicateReader);

            Assert.Equal(new[] { "Id", "Id" }, rows.ColumnNames.ToArray());
            Assert.Equal(30, rows[1][rows[0].Columns[0]]);
            Assert.Equal(40, rows[1][rows[0].Columns[1]]);
            Assert.Equal(30, rows[1].As<int>(rows[0].Columns[0]));
            Assert.Equal(40, rows[1].As<int>(rows[0].Columns[1]));

            using var independentDuplicateReader = new PositionalDataReader(
                new[] { ("Id", typeof(int)), ("Id", typeof(int)) },
                new object[] { 10, 20 });
            var independentColumns = DataTransfer.GetColumns(independentDuplicateReader);
            Assert.Equal(30, rows[1][independentColumns[0]]);
            Assert.Equal(40, rows[1][independentColumns[1]]);
        }

        using (var unnamedUniformReader = new PositionalDataReader(
            new[] { (string.Empty, typeof(int)), (string.Empty, typeof(int)) },
            new object[] { 10, 20 },
            new object[] { 30, 40 }))
        {
            var rows = DataTransfer.GetRows(unnamedUniformReader);

            Assert.Equal(new[] { string.Empty, string.Empty }, rows.ColumnNames.ToArray());
            Assert.Equal(10, rows[0][rows[0].Columns[0]]);
            Assert.Equal(20, rows[0][rows[0].Columns[1]]);
            Assert.Equal(30, rows[1][rows[0].Columns[0]]);
            Assert.Equal(40, rows[1][rows[0].Columns[1]]);
        }

        using (var unnamedVariableReader = new PositionalDataReader(
            null,
            new[] { (string.Empty, (object)10), (string.Empty, (object)20) },
            new[] { (string.Empty, (object)30) }))
        {
            var rows = DataTransfer.GetRows(unnamedVariableReader);

            Assert.Equal(30, rows[1][rows[0].Columns[0]]);
            Assert.Null(rows[1][rows[0].Columns[1]]);
            Assert.Equal(0, rows[1].As<int>(rows[0].Columns[1]));
        }

        using (var tableReader = CreateDataTable().CreateDataReader())
        using (var independentReader = CreateDataTable().CreateDataReader())
        {
            var rows = DataTransfer.GetRows(tableReader);
            var independentColumns = DataTransfer.GetColumns(independentReader);

            Assert.Equal(1, rows[0][independentColumns["Id"]]);
            Assert.Equal("Alice", rows[0][independentColumns["Name"]]);
            Assert.Equal(1, rows[0].As<int>(independentColumns["Id"]));

            var unrelatedTable = new DataTable();
            unrelatedTable.Columns.Add("Other", typeof(int));
            using var unrelatedReader = unrelatedTable.CreateDataReader();
            var unrelatedColumns = DataTransfer.GetColumns(unrelatedReader);

            Assert.Null(rows[0][unrelatedColumns["Other"]]);
            Assert.Equal(0, rows[0].As<int>(unrelatedColumns["Other"]));
        }
    }

    [Fact]
    public void GetRows_ShouldUseOrdinalNameComparison_WhenHeterogeneousRowsDifferOnlyByCase()
    {
        using var reader = CreateXmlDataReader("<r><a x=\"1\"/><b X=\"2\"/></r>");

        var rows = DataTransfer.GetRows(reader);

        Assert.Equal(2, rows.Count);
        Assert.Equal(new[] { "x", "X" }, rows.ColumnNames.ToArray());
        Assert.Equal((byte)1, rows[0]["x"]);
        Assert.Null(rows[0]["X"]);
        Assert.Null(rows[1]["x"]);
        Assert.Equal((byte)2, rows[1]["X"]);
    }

    [Fact]
    public void GetRows_ShouldDeduplicateColumnNamesForHeterogeneousRows_WhilePreservingUniformDuplicates()
    {
        using (var heterogeneous = new PositionalDataReader(
            null,
            new[] { ("Id", (object)1), ("Id", (object)2) },
            new[] { ("Id", (object)3), ("Id", (object)4), ("Name", (object)"alpha") }))
        {
            var rows = DataTransfer.GetRows(heterogeneous);

            Assert.Equal(2, rows.Count);
            Assert.Equal(new[] { "Id", "Name" }, rows.ColumnNames.ToArray());
            Assert.Equal(2, rows[0].Columns.Count);
            Assert.Equal(3, rows[1].Columns.Count);
            Assert.Equal(1, rows[0][0]);
            Assert.Equal(2, rows[0][1]);
            Assert.Equal(3, rows[1][0]);
            Assert.Equal(4, rows[1][1]);
            Assert.Equal("alpha", rows[1]["Name"]);
        }

        using (var uniformDuplicates = new PositionalDataReader(
            null,
            new[] { ("Id", (object)1), ("Id", (object)2) },
            new[] { ("Id", (object)3), ("Id", (object)4) }))
        {
            var rows = DataTransfer.GetRows(uniformDuplicates);

            Assert.Equal(2, rows.Count);
            Assert.Equal(new[] { "Id", "Id" }, rows.ColumnNames.ToArray());
            Assert.Equal(1, rows[0][0]);
            Assert.Equal(2, rows[0][1]);
            Assert.Equal(3, rows[1][0]);
            Assert.Equal(4, rows[1][1]);
        }

        using (var uniformUnnamed = new PositionalDataReader(
            null,
            new[] { (string.Empty, (object)1), (string.Empty, (object)2) },
            new[] { (string.Empty, (object)3), (string.Empty, (object)4) }))
        {
            var rows = DataTransfer.GetRows(uniformUnnamed);

            Assert.Equal(2, rows.Count);
            Assert.Equal(new[] { string.Empty, string.Empty }, rows.ColumnNames.ToArray());
        }
    }

    [Fact]
    public void GetRows_ShouldHandleZeroColumnRowsAndRejectOutOfRangeRowIndex()
    {
        using (var zeroColReader = CustomDelayedDataReader.Create(
            new OrderedDictionary(StringComparer.OrdinalIgnoreCase),
            new OrderedDictionary(StringComparer.OrdinalIgnoreCase) { { "Id", 7 }, { "Name", "seven" } }))
        {
            var rows = DataTransfer.GetRows(zeroColReader);

            Assert.Equal(2, rows.Count);
            Assert.Equal(new[] { "Id", "Name" }, rows.ColumnNames.ToArray());
            Assert.Empty(rows[0].Columns);
            Assert.Equal(string.Empty, rows[0].ToString());
            Assert.Null(rows[0]["Id"]);
            Assert.Null(rows[0][-1]);
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = rows[0][0]);

            Assert.Equal(2, rows[1].Columns.Count);
            Assert.Equal(7, rows[1]["Id"]);
            Assert.Equal("seven", rows[1]["Name"]);
            Assert.Equal("Id=7 [Int32],Name=seven [String]", rows[1].ToString());
        }

        using (var tableReader = CreateDataTable().CreateDataReader())
        {
            var rows = DataTransfer.GetRows(tableReader);
            Assert.Throws<ArgumentOutOfRangeException>(() => _ = rows[0][4]);
        }
    }

    [Fact]
    public void GetRows_ShouldPreserveDsvDataReaderPreReadSchemaAndValues()
    {
        using var reader = new DsvDataReader(new StreamReader(new MemoryStream(Convertible.GetBytes("Year;Make\n1997;Ford\n1999;Chevy"))), setup: o => o.Delimiter = ";");

        var rows = DataTransfer.GetRows(reader);

        Assert.Equal(2, rows.Count);
        Assert.Equal(new[] { "Year", "Make" }, rows.ColumnNames.ToArray());
        Assert.Same(rows[0].Columns, rows[1].Columns);
        Assert.Equal(typeof(int), rows[0].Columns["Year"].DataType);
        Assert.Equal(typeof(string), rows[0].Columns["Make"].DataType);
        Assert.Equal(1997, rows[0].As<int>("Year"));
        Assert.Equal("Ford", rows[0].As<string>("Make"));
        Assert.Equal(1999, rows[1].As<int>("Year"));
        Assert.Equal("Chevy", rows[1].As<string>("Make"));
    }

    [Fact]
    public void GetRows_ShouldHandlePreReadSchemaReader_WhenRowsHaveVariableWidth()
    {
        var initialSchema = new OrderedDictionary(StringComparer.OrdinalIgnoreCase)
        {
            { "A", string.Empty },
            { "B", string.Empty }
        };
        using var reader = CustomDelayedDataReader.WithInitialSchema(
            initialSchema,
            new OrderedDictionary(StringComparer.OrdinalIgnoreCase) { { "A", 1 }, { "B", 2 } },
            new OrderedDictionary(StringComparer.OrdinalIgnoreCase) { { "A", 3 } },
            new OrderedDictionary(StringComparer.OrdinalIgnoreCase) { { "A", 4 }, { "B", 5 }, { "C", 6 } });

        var rows = DataTransfer.GetRows(reader);

        Assert.Equal(3, rows.Count);
        Assert.Equal(new[] { "A", "B", "C" }, rows.ColumnNames.ToArray());

        Assert.Equal(1, rows[0]["A"]);
        Assert.Equal(2, rows[0]["B"]);
        Assert.Null(rows[0]["C"]);

        Assert.Equal(3, rows[1]["A"]);
        Assert.Null(rows[1]["B"]);
        Assert.Null(rows[1]["C"]);

        Assert.Equal(4, rows[2]["A"]);
        Assert.Equal(5, rows[2]["B"]);
        Assert.Equal(6, rows[2]["C"]);
        Assert.Equal("A=4 [Int32],B=5 [Int32],C=6 [Int32]", rows[2].ToString());
    }

    private static XmlDataReader CreateXmlDataReader(string xml)
    {
        return new XmlDataReader(XmlReader.Create(new StringReader(xml)));
    }

    private sealed class CustomDelayedDataReader : DataReader<IOrderedDictionary>
    {
        private readonly IOrderedDictionary[] _rows;
        private int _position = -1;

        private CustomDelayedDataReader(IOrderedDictionary initialSchema, IOrderedDictionary[] rows)
        {
            if (initialSchema != null) { SetFields(initialSchema); }
            _rows = rows;
        }

        public static CustomDelayedDataReader Create(params IOrderedDictionary[] rows)
        {
            return new CustomDelayedDataReader(null, rows);
        }

        public static CustomDelayedDataReader WithInitialSchema(IOrderedDictionary initialSchema, params IOrderedDictionary[] rows)
        {
            return new CustomDelayedDataReader(initialSchema, rows);
        }

        public override int RowCount { get; protected set; }

        protected override IOrderedDictionary NullRead => null;

        protected override IOrderedDictionary ReadNext(IOrderedDictionary columns)
        {
            return columns;
        }

        public override bool Read()
        {
            _position++;
            if (_position >= _rows.Length) { return false; }
            SetFields(_rows[_position]);
            RowCount++;
            return true;
        }

        protected override void OnDisposeManagedResources()
        {
        }
    }

    [Fact]
    public void GetRows_ShouldReuseColumnCollection_WhenReaderExposesConsistentDeclaredSchema()
    {
        using var reader = new PositionalDataReader(
            new[] { ("Id", typeof(int)), ("Name", typeof(string)) },
            new object[] { 1, "Alice" },
            new object[] { 2, "Bob" },
            new object[] { 3, "Charlie" });

        var rows = DataTransfer.GetRows(reader);

        Assert.Equal(3, rows.Count);
        Assert.Same(rows[0].Columns, rows[1].Columns);
        Assert.Same(rows[0].Columns, rows[2].Columns);
        Assert.Equal(new[] { "Id", "Name" }, rows.ColumnNames.ToArray());
    }

    [Fact]
    public void GetRows_ShouldTrackColumnNamesAndTypes_WhenSchemaBearingReaderChangesSameWidthNamesOrNarrowRowTypes()
    {
        using (var changedNames = new PositionalDataReader(
            new[] { ("A", typeof(string)), ("B", typeof(string)) },
            new[] { ("B", (object)"b-value"), ("C", (object)"c-value") }))
        {
            var rows = DataTransfer.GetRows(changedNames);

            Assert.Single(rows);
            Assert.Equal(new[] { "B", "C" }, rows.ColumnNames.ToArray());
            Assert.Null(rows[0]["A"]);
            Assert.Equal("b-value", rows[0]["B"]);
            Assert.Equal("c-value", rows[0]["C"]);
        }

        using (var changedTypes = new PositionalDataReader(
            new[] { ("A", typeof(object)), ("B", typeof(object)) },
            new[] { ("A", (object)1) },
            new[] { ("A", (object)"text") }))
        {
            var rows = DataTransfer.GetRows(changedTypes);

            Assert.Equal(2, rows.Count);
            Assert.Equal(new[] { "A" }, rows.ColumnNames.ToArray());
            Assert.Equal(1, rows[0].As<int>("A"));
            Assert.Equal("text", rows[1].As<string>("A"));
            Assert.Throws<TypeArgumentOutOfRangeException>(() => rows[1].As<int>("A"));
        }

        using (var unusedSchemaColumn = new PositionalDataReader(
            new[] { ("A", typeof(string)), ("B", typeof(string)) },
            new[] { ("B", (object)"only-b") }))
        {
            var rows = DataTransfer.GetRows(unusedSchemaColumn);

            Assert.Single(rows);
            Assert.Equal(new[] { "B" }, rows.ColumnNames.ToArray());
            Assert.Equal("only-b", rows[0]["B"]);
            Assert.Null(rows[0]["A"]);
        }
    }

    [Fact]
    public void GetRows_ShouldDeduplicateColumnNames_WhenEmptyRowPrecedesDuplicateNamedColumns()
    {
        using var reader = new PositionalDataReader(
            null,
            Array.Empty<(string Name, object Value)>(),
            new[] { ("Id", (object)1), ("Id", (object)2) });

        var rows = DataTransfer.GetRows(reader);

        Assert.Equal(2, rows.Count);
        Assert.Empty(rows[0].Columns);
        Assert.Equal(2, rows[1].Columns.Count);
        Assert.Equal(new[] { "Id" }, rows.ColumnNames.ToArray());
        Assert.Equal(1, rows[1][0]);
        Assert.Equal(2, rows[1][1]);
    }

    [Fact]
    public void GetRows_ShouldAdoptFirstRowLayout_WhenPreReadSchemaDiffersFromUniformRows()
    {
        using (var uniformReader = new PositionalDataReader(
            new[] { ("Id", typeof(int)), ("Name", typeof(string)), ("Id", typeof(int)) },
            new[] { ("Id", (object)1), ("Id", (object)2), ("Name", (object)"Alice") },
            new[] { ("Id", (object)3), ("Id", (object)4), ("Name", (object)"Bob") }))
        {
            var rows = DataTransfer.GetRows(uniformReader);

            Assert.Equal(2, rows.Count);
            Assert.Same(rows[0].Columns, rows[1].Columns);
            Assert.Equal(new[] { "Id", "Id", "Name" }, rows.ColumnNames.ToArray());
            Assert.Equal(1, rows[0][0]);
            Assert.Equal(2, rows[0][1]);
            Assert.Equal("Alice", rows[0][2]);
            Assert.Equal(3, rows[1][0]);
            Assert.Equal(4, rows[1][1]);
            Assert.Equal("Bob", rows[1][2]);
            Assert.Equal(11, uniformReader.GetNameCallCount);
        }

        using (var singleRowReader = new PositionalDataReader(
            new[] { ("Id", typeof(int)), ("Name", typeof(string)), ("Id", typeof(int)) },
            new[] { ("Id", (object)10), ("Id", (object)20), ("Name", (object)"Solo") }))
        {
            var rows = DataTransfer.GetRows(singleRowReader);

            Assert.Single(rows);
            Assert.Equal(new[] { "Id", "Id", "Name" }, rows.ColumnNames.ToArray());
            Assert.Equal(10, rows[0][0]);
            Assert.Equal(20, rows[0][1]);
            Assert.Equal("Solo", rows[0][2]);
        }

        using (var singleRowDuplicateReader = new PositionalDataReader(
            new[] { ("A", typeof(string)), ("B", typeof(string)) },
            new[] { ("Id", (object)100), ("Id", (object)200) }))
        {
            var rows = DataTransfer.GetRows(singleRowDuplicateReader);

            Assert.Single(rows);
            Assert.Equal(new[] { "Id", "Id" }, rows.ColumnNames.ToArray());
            Assert.Equal(100, rows[0][0]);
            Assert.Equal(200, rows[0][1]);
            Assert.Null(rows[0]["A"]);
        }
    }

    [Fact]
    public void GetRows_ShouldReadRemainingRows_WhenXmlDataReaderWasAlreadyAdvanced()
    {
        using (var reader = CreateXmlDataReader("<r><a x=\"1\" y=\"2\"/><b y=\"3\" z=\"4\"/></r>"))
        {
            Assert.True(reader.Read());
            Assert.Equal(2, reader.FieldCount);

            var rows = DataTransfer.GetRows(reader);

            Assert.Single(rows);
            Assert.Equal(new[] { "y", "z" }, rows.ColumnNames.ToArray());
            Assert.Null(rows[0]["x"]);
            Assert.Equal((byte)3, rows[0]["y"]);
            Assert.Equal((byte)4, rows[0]["z"]);
        }

        using (var uniformRemaining = CreateXmlDataReader("<r><a x=\"1\" y=\"2\"/><b y=\"3\" z=\"4\"/><c y=\"5\" z=\"6\"/></r>"))
        {
            Assert.True(uniformRemaining.Read());
            Assert.Equal(2, uniformRemaining.FieldCount);

            var rows = DataTransfer.GetRows(uniformRemaining);

            Assert.Equal(2, rows.Count);
            Assert.Same(rows[0].Columns, rows[1].Columns);
            Assert.Equal(new[] { "y", "z" }, rows.ColumnNames.ToArray());
            Assert.Null(rows[0]["x"]);
            Assert.Equal((byte)3, rows[0]["y"]);
            Assert.Equal((byte)4, rows[0]["z"]);
            Assert.Null(rows[1]["x"]);
            Assert.Equal((byte)5, rows[1]["y"]);
            Assert.Equal((byte)6, rows[1]["z"]);
        }
    }

    private sealed class PositionalDataReader : IDataReader
    {
        private readonly (string Name, Type DataType)[] _initialSchema;
        private readonly (string Name, object Value)[][] _rows;
        private int _position = -1;
        private bool _closed;

        public PositionalDataReader((string Name, Type DataType)[] initialSchema, params object[][] rows)
        {
            _initialSchema = initialSchema;
            _rows = rows.Select(values => values.Select((value, i) => (initialSchema[i].Name, value)).ToArray()).ToArray();
        }

        public PositionalDataReader((string Name, Type DataType)[] initialSchema, params (string Name, object Value)[][] rows)
        {
            _initialSchema = initialSchema;
            _rows = rows;
        }

        public int GetNameCallCount { get; private set; }

        public int GetFieldTypeCallCount { get; private set; }

        private (string Name, object Value)[] CurrentRow => _position >= 0 && _position < _rows.Length ? _rows[_position] : null;

        public int FieldCount => CurrentRow != null ? CurrentRow.Length : (_initialSchema?.Length ?? 0);

        public int Depth => 0;

        public bool IsClosed => _closed;

        public int RecordsAffected => -1;

        public object this[int i] => GetValue(i);

        public object this[string name] => GetValue(GetOrdinal(name));

        public void Close()
        {
            _closed = true;
        }

        public void Dispose()
        {
            _closed = true;
        }

        public string GetName(int i)
        {
            GetNameCallCount++;
            return CurrentRow != null ? CurrentRow[i].Name : _initialSchema[i].Name;
        }

        public Type GetFieldType(int i)
        {
            GetFieldTypeCallCount++;
            return CurrentRow != null ? (CurrentRow[i].Value?.GetType() ?? typeof(object)) : _initialSchema[i].DataType;
        }

        public object GetValue(int i)
        {
            return CurrentRow[i].Value;
        }

        public int GetValues(object[] values)
        {
            var length = Math.Min(values.Length, FieldCount);
            for (var i = 0; i < length; i++)
            {
                values[i] = GetValue(i);
            }
            return length;
        }

        public int GetOrdinal(string name)
        {
            for (var i = 0; i < FieldCount; i++)
            {
                if (string.Equals(GetName(i), name, StringComparison.Ordinal)) { return i; }
            }
            throw new IndexOutOfRangeException(name);
        }

        public bool Read()
        {
            _position++;
            return _position < _rows.Length;
        }

        public bool NextResult() => false;
        public DataTable GetSchemaTable() => null;
        public bool IsDBNull(int i) => GetValue(i) == null || DBNull.Value.Equals(GetValue(i));
        public bool GetBoolean(int i) => (bool)GetValue(i);
        public byte GetByte(int i) => (byte)GetValue(i);
        public long GetBytes(int i, long fieldOffset, byte[] buffer, int bufferoffset, int length) => 0;
        public char GetChar(int i) => (char)GetValue(i);
        public long GetChars(int i, long fieldoffset, char[] buffer, int bufferoffset, int length) => 0;
        public IDataReader GetData(int i) => throw new NotSupportedException();
        public string GetDataTypeName(int i) => GetFieldType(i).Name;
        public DateTime GetDateTime(int i) => (DateTime)GetValue(i);
        public decimal GetDecimal(int i) => (decimal)GetValue(i);
        public double GetDouble(int i) => (double)GetValue(i);
        public float GetFloat(int i) => (float)GetValue(i);
        public Guid GetGuid(int i) => (Guid)GetValue(i);
        public short GetInt16(int i) => (short)GetValue(i);
        public int GetInt32(int i) => (int)GetValue(i);
        public long GetInt64(int i) => (long)GetValue(i);
        public string GetString(int i) => (string)GetValue(i);
    }

    private static DsvDataReader CreateQuantityReader(object missingValue)
    {
        var stream = new MemoryStream(Convertible.GetBytes("Quantity;Name\n;alpha\n2;beta\n;gamma"));
        return new DsvDataReader(new StreamReader(stream), parser: value =>
        {
            if (value.Length == 0) { return missingValue; }
            return int.TryParse(value, out var quantity) ? quantity : value;
        }, setup: o => o.Delimiter = ";");
    }

    private static DataTable CreateDataTable()
    {
        var table = new DataTable();
        table.Columns.Add("Id", typeof(int));
        table.Columns.Add("Name", typeof(string));
        table.Columns.Add("Created", typeof(DateTime));
        table.Columns.Add("Notes", typeof(string));
        table.Rows.Add(1, "Alice", new DateTime(2024, 1, 2, 3, 4, 5, DateTimeKind.Utc), "First");
        table.Rows.Add(2, "Bob", new DateTime(2024, 2, 3, 4, 5, 6, DateTimeKind.Utc), DBNull.Value);
        return table;
    }
}
