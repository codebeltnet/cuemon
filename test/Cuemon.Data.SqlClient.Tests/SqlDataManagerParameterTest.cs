using System;
using System.Data;
using System.Globalization;
using System.Linq;
using Codebelt.Extensions.Xunit;
using Microsoft.Data.SqlClient;
using Xunit;

namespace Cuemon.Data.SqlClient;
public class SqlDataManagerParameterTest : Test
{
    public SqlDataManagerParameterTest(ITestOutputHelper output) : base(output)
    {
    }

    [Theory]
    [InlineData(SqlDbType.DateTime, "1753-01-01")]
    [InlineData(SqlDbType.SmallDateTime, "1900-01-01")]
    public void GetDbCommand_ShouldRaiseMinimumDate(SqlDbType type, string expected)
    {
        Assert.Equal(DateTime.Parse(expected, CultureInfo.InvariantCulture), GetParameterValue(type, DateTime.MinValue));
    }

    [Fact]
    public void GetDbCommand_ShouldLowerMaximumDate_WhenTypeIsSmallDateTime()
    {
        Assert.Equal(new DateTime(2079, 6, 6, 23, 59, 0), GetParameterValue(SqlDbType.SmallDateTime, DateTime.MaxValue));
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("da-DK")]
    [InlineData("th-TH")]
    [InlineData("ar-SA")]
    public void GetDbCommand_ShouldAdjustDates_RegardlessOfCulture(string cultureName)
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo(cultureName, false);
        try
        {
            Assert.Equal(new DateTime(1753, 1, 1), GetParameterValue(SqlDbType.DateTime, DateTime.MinValue));
            Assert.Equal(new DateTime(1900, 1, 1), GetParameterValue(SqlDbType.SmallDateTime, DateTime.MinValue));
            Assert.Equal(new DateTime(2079, 6, 6, 23, 59, 0), GetParameterValue(SqlDbType.SmallDateTime, DateTime.MaxValue));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void GetDbCommand_ShouldAdjustDate_WhenValueIsText()
    {
        Assert.Equal(new DateTime(1753, 1, 1), GetParameterValue(SqlDbType.DateTime, "0001-01-01"));
        Assert.Equal("2026-02-03", GetParameterValue(SqlDbType.DateTime, "2026-02-03"));
        Assert.Equal("not a date", GetParameterValue(SqlDbType.DateTime, "not a date"));
    }

    [Fact]
    public void GetDbCommand_ShouldKeepOtherValues()
    {
        var expected = new DateTime(2026, 2, 3, 4, 5, 6, 789);

        Assert.Equal(expected, GetParameterValue(SqlDbType.DateTime, expected));
        Assert.Equal(expected, GetParameterValue(SqlDbType.SmallDateTime, expected));
        Assert.Equal(new DateTime(2079, 6, 6, 12, 0, 0), GetParameterValue(SqlDbType.SmallDateTime, new DateTime(2079, 6, 6, 12, 0, 0)));
        Assert.Equal(DateTime.MaxValue, GetParameterValue(SqlDbType.DateTime, DateTime.MaxValue));
        Assert.Equal(DBNull.Value, GetParameterValue(SqlDbType.DateTime, null));
        Assert.Equal(DateTime.MinValue, GetParameterValue(SqlDbType.DateTime2, DateTime.MinValue));
    }

    [Fact]
    public void ExecuteIdentity_ShouldThrowArgumentException_WhenCommandIsNotText()
    {
        var sut = new ExposedSqlDataManager();
        var statement = new DataStatement("sp_who", o => o.Type = CommandType.StoredProcedure);

        Assert.Equal("statement", Assert.Throws<ArgumentException>(() => sut.ExecuteIdentityInt32(statement)).ParamName);
        Assert.Equal("statement", Assert.Throws<ArgumentException>(() => sut.ExecuteIdentityInt64(statement)).ParamName);
        Assert.Equal("statement", Assert.Throws<ArgumentException>(() => sut.ExecuteIdentityDecimal(statement)).ParamName);
    }

    private static object GetParameterValue(SqlDbType type, object value)
    {
        using var command = new ExposedSqlDataManager().CreateCommand(new DataStatement("SELECT @value", o => o.Parameters = new IDataParameter[] { new SqlParameter("@value", type) { Value = value } }));
        return command.Parameters.Cast<SqlParameter>().Single().Value;
    }

    private sealed class ExposedSqlDataManager : SqlDataManager
    {
        public ExposedSqlDataManager() : base(o => o.ConnectionString = "Server=localhost")
        {
        }

        public IDbCommand CreateCommand(DataStatement statement)
        {
            return GetDbCommand(statement);
        }
    }
}
