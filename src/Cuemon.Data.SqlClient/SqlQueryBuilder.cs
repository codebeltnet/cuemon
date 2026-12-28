using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Cuemon.Data.SqlClient;
/// <summary>
/// A Microsoft SQL implementation of the <see cref="QueryBuilder"/> class.
/// </summary>
public class SqlQueryBuilder : QueryBuilder
{
    private int _offset; // the end of the last returned query; anything beyond belongs to the next

    #region Constructors
    /// <summary>
    /// Initializes a new instance of the <see cref="SqlQueryBuilder"/> class.
    /// </summary>
    public SqlQueryBuilder()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SqlQueryBuilder"/> class.
    /// </summary>
    /// <param name="tableName">The name of the table or view.</param>
    /// <param name="keyColumns">The key columns to be used in this <see cref="SqlQueryBuilder"/> instance.</param>
    public SqlQueryBuilder(string tableName, IDictionary<string, string> keyColumns)
        : base(tableName, keyColumns)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SqlQueryBuilder"/> class.
    /// </summary>
    /// <param name="tableName">The name of the table or view.</param>
    /// <param name="keyColumns">The key columns to be used in this <see cref="SqlQueryBuilder"/> instance.</param>
    /// <param name="columns">The none-key columns to be used in this <see cref="SqlQueryBuilder"/> instance.</param>
    public SqlQueryBuilder(string tableName, IDictionary<string, string> keyColumns, IDictionary<string, string> columns)
        : base(tableName, keyColumns, columns)
    {
    }
    #endregion

    #region Methods
    /// <summary>
    /// Create and returns the query from the specified <see cref="QueryType"/>.
    /// </summary>
    /// <param name="queryType">Type of the query to create.</param>
    /// <param name="tableName">The name of the table or view. Overrides the class wide tableName.</param>
    /// <returns>The result of the builder as a T-SQL query.</returns>
    /// <remarks>
    /// Each call returns one query, including any fragments appended by a derived class since the last returned query; <see cref="QueryBuilder.ToString"/> returns everything that was built by this instance.<br/>
    /// A <c>null</c> value of <see cref="QueryBuilder.KeyColumns"/> is written as <c>IS NULL</c>. <see cref="QueryType.Insert"/> and <see cref="QueryType.Update"/> require a value for every one of <see cref="QueryBuilder.Columns"/>; use the <c>NULL</c> keyword, or a parameter having the value <see cref="DBNull"/>, to store a SQL NULL.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="queryType"/> is not supported.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// <see cref="QueryBuilder.KeyColumns"/> or <see cref="QueryBuilder.Columns"/> is missing, or has a column without a name or a required value.
    /// </exception>
    public override string GetQuery(QueryType queryType, string tableName)
    {
        tableName ??= TableName;
        switch (queryType)
        {
            case QueryType.Exists:
                BuildSelectCheckExistsQuery(tableName);
                break;
            case QueryType.Delete:
                BuildDeleteQuery(tableName);
                break;
            case QueryType.Insert:
                BuildInsertQuery(tableName);
                break;
            case QueryType.Select:
                BuildSelectQuery(tableName);
                break;
            case QueryType.Update:
                BuildUpdateQuery(tableName);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(queryType), queryType, string.Format(CultureInfo.InvariantCulture, "The given queryType value ('{0}') is not supported!", queryType));
        }
        var query = ToString().Substring(_offset);
        _offset += query.Length;
        return query;
    }

    private void BuildDeleteQuery(string tableName)
    {
        ValidateKeyColumns();
        Append(EnableTableAndColumnEncapsulation ? "DELETE FROM [{0}]" : "DELETE FROM {0}", string.IsNullOrEmpty(tableName) ? TableName : tableName);
        AppendWhereClause();
    }

    private void BuildInsertQuery(string tableName)
    {
        ValidateColumns(Columns, nameof(Columns), string.IsNullOrWhiteSpace);
        var columns = new string[Columns.Keys.Count];
        var parameters = new string[Columns.Values.Count];

        Columns.Keys.CopyTo(columns, 0);
        Columns.Values.CopyTo(parameters, 0);

        if (columns.Length != 0)
        {
            Append(EnableTableAndColumnEncapsulation ? "INSERT INTO [{0}] ({1}) VALUES ({2})" : "INSERT INTO {0} ({1}) VALUES ({2})",
                string.IsNullOrEmpty(tableName) ? TableName : tableName,
                EnableTableAndColumnEncapsulation ? EncodeFragment(QueryFormat.DelimitedSquareBracket, columns) : EncodeFragment(QueryFormat.Delimited, columns),
                EncodeFragment(QueryFormat.Delimited, parameters));
        }
        else
        {
            Append(EnableTableAndColumnEncapsulation ? "INSERT INTO [{0}] DEFAULT VALUES" : "INSERT INTO {0} DEFAULT VALUES", string.IsNullOrEmpty(tableName) ? TableName : tableName);
        }
    }

    private void BuildUpdateQuery(string tableName)
    {
        ValidateColumns(Columns, nameof(Columns), string.IsNullOrWhiteSpace);
        ValidateKeyColumns();
        if (Columns.Count == 0) { throw new InvalidOperationException($"An update requires at least one column in {nameof(Columns)}."); }
        var assignmentFormat = EnableTableAndColumnEncapsulation ? "[{0}]={1}" : "{0}={1}";
        Append(EnableTableAndColumnEncapsulation ? "UPDATE [{0}] SET " : "UPDATE {0} SET ", string.IsNullOrEmpty(tableName) ? TableName : tableName);
        Append(EncodeFragment(QueryFormat.Delimited, Columns.Select(column => string.Format(CultureInfo.InvariantCulture, assignmentFormat, column.Key, column.Value))));
        AppendWhereClause();
    }

    private void BuildSelectQuery(string tableName)
    {
        ValidateKeyColumns();
        if (Columns != null) { ValidateColumns(Columns, nameof(Columns)); }
        var enableSquareBracketEncapsulationOnTable = EnableTableAndColumnEncapsulation;
        var columns = new string[KeyColumns.Count + (Columns?.Count ?? 0)];
        KeyColumns.Keys.CopyTo(columns, 0);
        Columns?.Keys.CopyTo(columns, KeyColumns.Count);

        if (enableSquareBracketEncapsulationOnTable)
        {
            enableSquareBracketEncapsulationOnTable = !(tableName.Contains("[") && tableName.Contains("]")); // check if we have an overridden tableName with square brackets already integrated and reverse the boolean result.
        }
        var fragment = EnableTableAndColumnEncapsulation ? EncodeFragment(QueryFormat.DelimitedSquareBracket, columns, true) : EncodeFragment(QueryFormat.Delimited, columns, true);

        Append("SELECT ");
        if (EnableReadLimit)
        {
            Append("TOP {0} ", ReadLimit);
        }
        Append(fragment);
        Append(enableSquareBracketEncapsulationOnTable ? " FROM [{0}]" : " FROM {0}", string.IsNullOrEmpty(tableName) ? TableName : tableName);
        if (EnableDirtyReads) { Append(" WITH(NOLOCK)"); }
        AppendWhereClause();
    }

    private void BuildSelectCheckExistsQuery(string tableName)
    {
        ValidateKeyColumns();
        Append("SELECT 1 ");
        Append(EnableTableAndColumnEncapsulation ? "FROM [{0}]" : "FROM {0}", string.IsNullOrEmpty(tableName) ? TableName : tableName);
        if (EnableDirtyReads) { Append(" WITH(NOLOCK)"); }
        AppendWhereClause();
    }

    private void AppendWhereClause()
    {
        var keyword = " WHERE";
        foreach (var keyColumn in KeyColumns)
        {
            Append(keyword);
            Append(EnableTableAndColumnEncapsulation ? " [{0}]{2}{1}" : " {0}{2}{1}", keyColumn.Key, keyColumn.Value ?? "", keyColumn.Value == null ? " IS NULL" : "=");
            keyword = " AND";
        }
    }

    private void ValidateKeyColumns()
    {
        ValidateColumns(KeyColumns, nameof(KeyColumns), value => value != null && string.IsNullOrWhiteSpace(value)); // null is valid, as it translates to IS NULL
    }

    private static void ValidateColumns(IDictionary<string, string> columns, string source, Func<string, bool> isValueMissing = null)
    {
        if (columns == null) { throw new InvalidOperationException($"The query requires {source} to be specified."); }
        foreach (var column in columns)
        {
            if (string.IsNullOrWhiteSpace(column.Key)) { throw new InvalidOperationException($"{source} has a column without a name."); }
            if (isValueMissing != null && isValueMissing(column.Value)) { throw new InvalidOperationException($"The column '{column.Key}' of {source} has no value, eg. a parameter name."); }
        }
    }
    #endregion
}
