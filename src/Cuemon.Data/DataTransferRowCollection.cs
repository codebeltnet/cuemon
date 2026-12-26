using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.Linq;

namespace Cuemon.Data;
/// <summary>
/// Represents a collection of <see cref="DataTransferRow"/> objects for a table in a database. This class cannot be inherited.
/// </summary>
public sealed class DataTransferRowCollection : IEnumerable<DataTransferRow>
{
    private readonly bool _hasVariableColumns;
    private IEnumerable<string> _columnNames;

    /// <summary>
    /// Initializes a new instance of the <see cref="DataTransferRowCollection"/> class.
    /// </summary>
    /// <param name="reader">The reader to convert.</param>
    internal DataTransferRowCollection(IDataReader reader)
    {
        Validator.ThrowIfNull(reader);
        Validator.ThrowIfTrue(reader.IsClosed, nameof(reader), "Reader was closed.");

        var columns = new DataTransferColumnCollection(reader);
        var hasDeclaredSchema = columns.Count > 0;
        var hasVariableColumns = false;
        var lastColumns = columns;

        var rowNumber = 1;
        while (reader.Read())
        {
            var fieldCount = reader.FieldCount;
            var rowColumns = ResolveRowColumns(reader, fieldCount, hasDeclaredSchema, ref columns, ref lastColumns, ref hasVariableColumns);

            var values = fieldCount <= 0 ? Array.Empty<object>() : new object[fieldCount];
            if (fieldCount > 0)
            {
                reader.GetValues(values);
                for (var i = 0; i < fieldCount; i++)
                {
                    values[i] = ChangeDbNullToNullWhenApplicable(values[i]);
                }
            }

            DataTransferRows.Add(new DataTransferRow(rowNumber, rowColumns, values));
            rowNumber++;
        }

        Columns = columns;
        _hasVariableColumns = hasVariableColumns;
    }

    private static DataTransferColumnCollection ResolveRowColumns(
        IDataReader reader,
        int fieldCount,
        bool hasDeclaredSchema,
        ref DataTransferColumnCollection columns,
        ref DataTransferColumnCollection lastColumns,
        ref bool hasVariableColumns)
    {
        if (columns.Count == 0 && fieldCount > 0)
        {
            columns = new DataTransferColumnCollection(reader);
            lastColumns = columns;
            return columns;
        }

        if (hasDeclaredSchema)
        {
            if (columns.Count == fieldCount) { return columns; }
            hasVariableColumns = true;
            if (!ReferenceEquals(lastColumns, columns) && HasMatchingColumns(lastColumns, reader, fieldCount, false, out _))
            {
                return lastColumns;
            }

            lastColumns = new DataTransferColumnCollection(reader);
            return lastColumns;
        }

        if (HasMatchingColumns(columns, reader, fieldCount, true, out var namesMatch)) { return columns; }
        if (!namesMatch) { hasVariableColumns = true; }
        if (!ReferenceEquals(lastColumns, columns) && HasMatchingColumns(lastColumns, reader, fieldCount, true, out _))
        {
            return lastColumns;
        }

        lastColumns = new DataTransferColumnCollection(reader);
        return lastColumns;
    }

    private static bool HasMatchingColumns(DataTransferColumnCollection columns, IDataReader reader, int fieldCount, bool compareDataTypes, out bool namesMatch)
    {
        if (columns.Count != fieldCount)
        {
            namesMatch = false;
            return false;
        }

        for (var i = 0; i < fieldCount; i++)
        {
            if (!string.Equals(columns[i].Name, reader.GetName(i), StringComparison.Ordinal))
            {
                namesMatch = false;
                return false;
            }
        }

        namesMatch = true;
        if (!compareDataTypes) { return true; }

        for (var i = 0; i < fieldCount; i++)
        {
            if (columns[i].DataType != reader.GetFieldType(i)) { return false; }
        }

        return true;
    }

    private static object ChangeDbNullToNullWhenApplicable(object value)
    {
        return DBNull.Value.Equals(value) ? null : value;
    }

    private IEnumerable<string> GetColumnNames()
    {
        if (!_hasVariableColumns)
        {
            return Columns.Select(column => column.Name);
        }

        var names = new List<string>(Columns.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var column in Columns)
        {
            if (seen.Add(column.Name))
            {
                names.Add(column.Name);
            }
        }

        var previousColumns = Columns;
        foreach (var row in DataTransferRows)
        {
            if (ReferenceEquals(row.Columns, Columns) || ReferenceEquals(row.Columns, previousColumns)) { continue; }
            previousColumns = row.Columns;
            foreach (var column in row.Columns)
            {
                if (seen.Add(column.Name))
                {
                    names.Add(column.Name);
                }
            }
        }

        return names.AsReadOnly();
    }

    private DataTransferColumnCollection Columns { get; }

    /// <summary>
    /// Gets the column names present in this <see cref="DataTransferRowCollection"/>.
    /// </summary>
    /// <value>The column names across the rows of this collection.</value>
    /// <remarks>For readers with a uniform column layout, this preserves column names in ordinal order. For readers whose rows vary in column count or names, this returns distinct column names in order of first appearance; inspect <see cref="DataTransferRow.Columns"/> for an individual row's layout.</remarks>
    public IEnumerable<string> ColumnNames => _columnNames ??= GetColumnNames();

    private Collection<DataTransferRow> DataTransferRows { get; } = new();

    /// <summary>
    /// Gets the <see cref="DataTransferRow"/> at the specified index.
    /// </summary>
    /// <param name="index">The zero-based index of the row to return.</param>
    /// <returns>The specified <see cref="DataTransferRow"/>.</returns>
    public DataTransferRow this[int index] => DataTransferRows[index];

    /// <summary>
    /// Determines whether the <see cref="ICollection{T}" /> contains a specific value.
    /// </summary>
    /// <param name="item">The object to locate in the <see cref="ICollection{T}" />.</param>
    /// <returns>true if <paramref name="item" /> is found in the <see cref="ICollection{T}" />; otherwise, false.</returns>
    public bool Contains(DataTransferRow item)
    {
        return DataTransferRows.Contains(item);
    }

    /// <summary>
    /// Gets the number of elements contained in the <see cref="ICollection{T}" />.
    /// </summary>
    /// <value>The count.</value>
    /// <returns>The number of elements contained in the <see cref="ICollection{T}" />.</returns>
    public int Count => DataTransferRows.Count;


    /// <summary>
    /// Returns an enumerator that iterates through the collection.
    /// </summary>
    /// <returns>A <see cref="IEnumerator{T}" /> that can be used to iterate through the collection.</returns>
    public IEnumerator<DataTransferRow> GetEnumerator()
    {
        return DataTransferRows.GetEnumerator();
    }


    /// <summary>
    /// Determines the index of a specific item in the <see cref="IList{T}" />.
    /// </summary>
    /// <param name="item">The object to locate in the <see cref="IList{T}" />.</param>
    /// <returns>The index of <paramref name="item" /> if found in the list; otherwise, -1.</returns>
    public int IndexOf(DataTransferRow item)
    {
        return DataTransferRows.IndexOf(item);
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
