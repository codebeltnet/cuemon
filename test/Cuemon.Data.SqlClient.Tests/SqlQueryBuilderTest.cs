using System.Collections.Generic;
using System.Data;
using System.Linq;
using Cuemon.Data.SqlClient.Assets;
using Cuemon.Extensions.Data;
using Codebelt.Extensions.Xunit.Hosting;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Cuemon.Data.SqlClient;
public class SqlQueryBuilderTest : HostTest<UserSecretsHostFixture>
{
    private readonly SqlDataManager _manager;

    public SqlQueryBuilderTest(UserSecretsHostFixture hostFixture, ITestOutputHelper output) : base(hostFixture, output)
    {
        _manager = hostFixture.Host.Services.GetRequiredService<SqlDataManager>();
    }

    [Fact]
    public void BuildSelectQuery_ShouldSelectStateProvince()
    {
        var builder = new SqlQueryBuilder("[Person].[StateProvince]", new Dictionary<string, string>(), new Dictionary<string, string>() { { "name", null } })
        {
            EnableDirtyReads = true,
            EnableReadLimit = true,
            ReadLimit = 10,
            EnableTableAndColumnEncapsulation = true
        };

        Assert.True(builder.EnableDirtyReads);
        Assert.True(builder.EnableReadLimit);
        Assert.True(builder.EnableTableAndColumnEncapsulation);
        Assert.Equal(10, builder.ReadLimit);

        var sql = builder.GetQuery(QueryType.Select);

        Assert.Contains("WITH(NOLOCK)", sql);
        Assert.Contains("TOP 10", sql);

        using (var reader = _manager.ExecuteReader(new DataStatement(sql)))
        {
            var rows = reader.ToRows();
            Assert.Equal(10, rows.Count);

            TestOutput.WriteLine(DelimitedString.Create(rows.Select(dtr => dtr["name"])));

        }
    }

    [Fact]
    public void GetQuery_ShouldUpdateRow_WhenNamesAreNotEncapsulated()
    {
        var update = new SqlQueryBuilder("#Product", new Dictionary<string, string> { { "Id", "@id" } }, new Dictionary<string, string> { { "Name", "@name" }, { "Color", "@color" } }).GetQuery(QueryType.Update);
        var sql = $"CREATE TABLE #Product (Id INT, Name NVARCHAR(50), Color NVARCHAR(50)); INSERT INTO #Product VALUES (1, 'A', 'B'), (2, 'A', 'B'); {update}; SELECT CONCAT(Id, Name, Color) FROM #Product ORDER BY Id";

        using (var reader = _manager.ExecuteReader(new DataStatement(sql, o => o.Parameters = new IDataParameter[] { new SqlParameter("@id", 1), new SqlParameter("@name", "X';--"), new SqlParameter("@color", "Y") })))
        {
            Assert.True(reader.Read());
            Assert.Equal("1X';--Y", reader.GetString(0));
            Assert.True(reader.Read());
            Assert.Equal("2AB", reader.GetString(0));
        }
    }

    [Theory]
    [InlineData("NULL")]
    [InlineData("@value")]
    public void GetQuery_ShouldStoreAndMatchSqlNull(string token)
    {
        var insert = new SqlQueryBuilder("#Product", new Dictionary<string, string>(), new Dictionary<string, string> { { "Color", token } }).GetQuery(QueryType.Insert);
        var exists = new SqlQueryBuilder("#Product", new Dictionary<string, string> { { "Color", null } }).GetQuery(QueryType.Exists);

        Assert.True(_manager.ExecuteExists(new DataStatement($"CREATE TABLE #Product (Color NVARCHAR(50) NULL); {insert}; {exists}", o => o.Parameters = new IDataParameter[] { new SqlParameter("@value", SqlDbType.NVarChar) { Value = null } })));
    }

    [Theory]
    [InlineData(257, true)]
    [InlineData(0, false)]
    public void GetQuery_ShouldEvaluateEveryPredicate_WhenThereAreMoreThan255(int valueOfLast, bool expected)
    {
        var columns = Enumerable.Range(1, 257).ToDictionary(i => $"C{i}", i => $"@p{i}");
        var insert = new SqlQueryBuilder("#Wide", new Dictionary<string, string>(), columns.ToDictionary(pair => pair.Key, pair => pair.Value.Substring(2))).GetQuery(QueryType.Insert);
        var exists = new SqlQueryBuilder("#Wide", columns).GetQuery(QueryType.Exists);
        var parameters = Enumerable.Range(1, 257).Select(i => new SqlParameter($"@p{i}", SqlDbType.Int) { Value = i == 257 ? valueOfLast : i }).ToArray<IDataParameter>();

        Assert.Equal(expected, _manager.ExecuteExists(new DataStatement($"CREATE TABLE #Wide ({string.Join(",", columns.Keys.Select(name => $"{name} INT"))}); {insert}; {exists}", o => o.Parameters = parameters)));
    }

    public override void ConfigureServices(IServiceCollection services)
    {
        var cnn = Configuration.GetConnectionString("AdventureWorks");
        services.AddSingleton(new SqlDataManager(o => o.ConnectionString = cnn));
    }
}
