using System;
using System.Collections.Generic;
using System.Linq;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Data.SqlClient;
public class SqlQueryBuilderStatementTest : Test
{
    public SqlQueryBuilderStatementTest(ITestOutputHelper output) : base(output)
    {
    }

    [Theory]
    [InlineData(QueryType.Select, false, "SELECT Id,Name FROM Product WHERE Id=@id")]
    [InlineData(QueryType.Select, true, "SELECT [Id],[Name] FROM [Product] WHERE [Id]=@id")]
    [InlineData(QueryType.Insert, false, "INSERT INTO Product (Name) VALUES (@name)")]
    [InlineData(QueryType.Insert, true, "INSERT INTO [Product] ([Name]) VALUES (@name)")]
    [InlineData(QueryType.Update, false, "UPDATE Product SET Name=@name WHERE Id=@id")]
    [InlineData(QueryType.Update, true, "UPDATE [Product] SET [Name]=@name WHERE [Id]=@id")]
    [InlineData(QueryType.Delete, false, "DELETE FROM Product WHERE Id=@id")]
    [InlineData(QueryType.Exists, true, "SELECT 1 FROM [Product] WHERE [Id]=@id")]
    public void GetQuery_ShouldReturnOneStatement_AlsoWhenBuilderIsReused(QueryType type, bool encapsulate, string expected)
    {
        var sut = new SqlQueryBuilder("Product", Column("Id", "@id"), Column("Name", "@name")) { EnableTableAndColumnEncapsulation = encapsulate };

        Assert.Equal(expected, sut.GetQuery(type));
        Assert.Equal(expected, sut.GetQuery(type));
    }

    [Theory]
    [InlineData(255)]
    [InlineData(256)]
    [InlineData(257)]
    [InlineData(1024)]
    public void GetQuery_ShouldIncludeEveryColumn_WhenTableIsWide(int count)
    {
        var columns = Enumerable.Range(1, count).ToDictionary(i => $"C{i}", i => $"@p{i}");
        var insert = new SqlQueryBuilder("Wide", new Dictionary<string, string>(), columns).GetQuery(QueryType.Insert);
        var update = new SqlQueryBuilder("Wide", new Dictionary<string, string>(), columns).GetQuery(QueryType.Update);

        Assert.Equal($"INSERT INTO Wide ({string.Join(",", columns.Keys)}) VALUES ({string.Join(",", columns.Values)})", insert);
        Assert.Equal($"UPDATE Wide SET {string.Join(",", columns.Select(pair => $"{pair.Key}={pair.Value}"))}", update);
    }

    [Fact]
    public void GetQuery_ShouldSelectKeyColumns_WhenThereAreNoOtherColumns()
    {
        Assert.Equal("SELECT Id FROM Product WHERE Id=@id", new SqlQueryBuilder("Product", Column("Id", "@id")).GetQuery(QueryType.Select));
    }

    [Fact]
    public void GetQuery_ShouldThrowArgumentOutOfRangeException_WhenTypeIsUnknown()
    {
        var sut = Assert.Throws<ArgumentOutOfRangeException>(() => new SqlQueryBuilder("Product", Column("Id", "@id")).GetQuery((QueryType)42));

        Assert.Equal("queryType", sut.ParamName);
    }

    [Theory]
    [InlineData(QueryType.Insert, null)]
    [InlineData(QueryType.Insert, "")]
    [InlineData(QueryType.Insert, " ")]
    [InlineData(QueryType.Update, null)]
    [InlineData(QueryType.Update, "")]
    [InlineData(QueryType.Update, " ")]
    public void GetQuery_ShouldThrowInvalidOperationException_WhenColumnHasNoValue(QueryType type, string value)
    {
        var single = new SqlQueryBuilder("Product", Column("Id", "@id"), Column("Name", value));
        var trailing = new SqlQueryBuilder("Product", Column("Id", "@id"), new Dictionary<string, string> { { "Color", "@color" }, { "Name", value } });

        Assert.Contains("'Name'", Assert.Throws<InvalidOperationException>(() => single.GetQuery(type)).Message);
        Assert.Contains("'Name'", Assert.Throws<InvalidOperationException>(() => trailing.GetQuery(type)).Message);
        Assert.Equal(string.Empty, single.ToString());
        Assert.Equal(string.Empty, trailing.ToString());
    }

    [Fact]
    public void GetQuery_ShouldWriteNullKeyword_WhenSpecifiedAsValue()
    {
        Assert.Equal("INSERT INTO Product (Name) VALUES (NULL)", new SqlQueryBuilder("Product", Column("Id", "@id"), Column("Name", "NULL")).GetQuery(QueryType.Insert));
        Assert.Equal("UPDATE Product SET Name=NULL WHERE Id=@id", new SqlQueryBuilder("Product", Column("Id", "@id"), Column("Name", "NULL")).GetQuery(QueryType.Update));
    }

    [Fact]
    public void GetQuery_ShouldIgnoreValueOfColumn_WhenTypeIsSelect()
    {
        Assert.Equal("SELECT Id,Name FROM Product WHERE Id=@id", new SqlQueryBuilder("Product", Column("Id", "@id"), Column("Name", null)).GetQuery(QueryType.Select));
    }

    [Theory]
    [InlineData(QueryType.Select, "SELECT Id,Color,Name FROM Product WHERE Id IS NULL AND Color=@color")]
    [InlineData(QueryType.Update, "UPDATE Product SET Name=@name WHERE Id IS NULL AND Color=@color")]
    [InlineData(QueryType.Delete, "DELETE FROM Product WHERE Id IS NULL AND Color=@color")]
    [InlineData(QueryType.Exists, "SELECT 1 FROM Product WHERE Id IS NULL AND Color=@color")]
    public void GetQuery_ShouldWriteIsNull_WhenKeyColumnIsNull(QueryType type, string expected)
    {
        var sut = new SqlQueryBuilder("Product", new Dictionary<string, string> { { "Id", null }, { "Color", "@color" } }, Column("Name", "@name"));

        Assert.Equal(expected, sut.GetQuery(type));
    }

    [Theory]
    [InlineData(QueryType.Select)]
    [InlineData(QueryType.Update)]
    [InlineData(QueryType.Delete)]
    [InlineData(QueryType.Exists)]
    public void GetQuery_ShouldThrowInvalidOperationException_WhenKeyColumnsAreInvalid(QueryType type)
    {
        Assert.Contains("'Id'", Assert.Throws<InvalidOperationException>(() => new SqlQueryBuilder("Product", Column("Id", ""), Column("Name", "@name")).GetQuery(type)).Message);
        Assert.Contains("without a name", Assert.Throws<InvalidOperationException>(() => new SqlQueryBuilder("Product", Column("", "@id"), Column("Name", "@name")).GetQuery(type)).Message);

        var missing = new SqlQueryBuilder("Product", null, Column("Name", "@name"));
        Assert.Contains(nameof(QueryBuilder.KeyColumns), Assert.Throws<InvalidOperationException>(() => missing.GetQuery(type)).Message);
        Assert.Equal(string.Empty, missing.ToString()); // an unfiltered DELETE or UPDATE must never be the outcome
    }

    [Theory]
    [InlineData(QueryType.Insert)]
    [InlineData(QueryType.Update)]
    public void GetQuery_ShouldThrowInvalidOperationException_WhenColumnsAreMissing(QueryType type)
    {
        Assert.Contains(nameof(QueryBuilder.Columns), Assert.Throws<InvalidOperationException>(() => new SqlQueryBuilder("Product", Column("Id", "@id")).GetQuery(type)).Message);
    }

    [Fact]
    public void GetQuery_ShouldDistinguishInsertFromUpdate_WhenColumnsAreEmpty()
    {
        var sut = new SqlQueryBuilder("Product", Column("Id", "@id"), new Dictionary<string, string>());

        Assert.Throws<InvalidOperationException>(() => sut.GetQuery(QueryType.Update));
        Assert.Equal("INSERT INTO Product DEFAULT VALUES", sut.GetQuery(QueryType.Insert));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(255)]
    [InlineData(256)]
    [InlineData(257)]
    public void GetQuery_ShouldIncludeEveryKeyColumn_InOrder(int count)
    {
        var keyColumns = Enumerable.Range(1, count).ToDictionary(i => $"C{i}", i => i % 2 == 0 ? null : $"@p{i}");
        var predicates = string.Join(" AND ", keyColumns.Select(pair => pair.Value == null ? $"[{pair.Key}] IS NULL" : $"[{pair.Key}]={pair.Value}"));
        var sut = new SqlQueryBuilder("Wide", keyColumns) { EnableTableAndColumnEncapsulation = true };

        Assert.Equal(count == 0 ? "SELECT 1 FROM [Wide]" : $"SELECT 1 FROM [Wide] WHERE {predicates}", sut.GetQuery(QueryType.Exists));
    }

    [Fact]
    public void GetQuery_ShouldKeepTokensVerbatim_WhenTheyContainBraces()
    {
        Assert.Equal("UPDATE Product SET Name='{0}' WHERE Id=@id", new SqlQueryBuilder("Product", Column("Id", "@id"), Column("Name", "'{0}'")).GetQuery(QueryType.Update));
    }

    [Fact]
    public void GetQuery_ShouldIncludeFragmentsOfDerivedClass_OnEveryCall()
    {
        var sut = new PrefixedSqlQueryBuilder("Product", Column("Id", "@id"));

        Assert.Equal("SET NOCOUNT ON; DELETE FROM Product WHERE Id=@id", sut.GetQuery(QueryType.Delete));
        Assert.Equal("SET NOCOUNT ON; SELECT 1 FROM Product WHERE Id=@id", sut.GetQuery(QueryType.Exists));
        Assert.Equal("SET NOCOUNT ON; DELETE FROM Product WHERE Id=@idSET NOCOUNT ON; SELECT 1 FROM Product WHERE Id=@id", sut.ToString());
    }

    [Fact]
    public void GetQuery_ShouldBeUsable_AfterFailure()
    {
        var sut = new SqlQueryBuilder("Product", Column("Id", "@id"));

        Assert.Throws<ArgumentOutOfRangeException>(() => sut.GetQuery((QueryType)42));
        Assert.Throws<InvalidOperationException>(() => sut.GetQuery(QueryType.Update));
        Assert.Equal("SELECT Id FROM Product WHERE Id=@id", sut.GetQuery(QueryType.Select));
    }

    private sealed class PrefixedSqlQueryBuilder : SqlQueryBuilder
    {
        public PrefixedSqlQueryBuilder(string tableName, IDictionary<string, string> keyColumns) : base(tableName, keyColumns)
        {
        }

        public override string GetQuery(QueryType queryType, string tableName)
        {
            Append("SET NOCOUNT ON; ");
            return base.GetQuery(queryType, tableName);
        }
    }

    private static Dictionary<string, string> Column(string name, string parameter)
    {
        return new Dictionary<string, string> { { name, parameter } };
    }
}
