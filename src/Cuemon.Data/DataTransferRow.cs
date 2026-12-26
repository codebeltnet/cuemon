using System;
using System.Globalization;
using System.Text;

namespace Cuemon.Data;
/// <summary>
/// Represents the row of a table in a database. This class cannot be inherited.
/// </summary>
public sealed class DataTransferRow
{
    internal DataTransferRow(int rowNumber, DataTransferColumnCollection columns, object[] values)
    {
        Number = rowNumber;
        Columns = columns;
        Values = values;
    }

    private object[] Values { get; }

    /// <summary>
    /// Gets the row number.
    /// </summary>
    /// <value>The row number.</value>
    public int Number { get; private set; }

    /// <summary>
    /// Gets the associated columns of this row.
    /// </summary>
    /// <value>The associated columns of this row.</value>
    public DataTransferColumnCollection Columns { get; }

    /// <summary>
    /// Gets the value of a <see cref="DataTransferColumn"/> from the <see cref="Columns"/> with the specified <paramref name="column"/>.
    /// </summary>
    /// <param name="column">The column from which to return the value from.</param>
    /// <returns>An <see cref="object"/> that contains the data of the column, or <c>null</c> if <paramref name="column"/> is <c>null</c> or not present in this row.</returns>
    /// <remarks>Resolution checks <see cref="DataTransferColumn.Ordinal"/> first when the ordinal is in range and its column name matches <see cref="DataTransferColumn.Name"/>; otherwise, for non-empty names, it falls back to matching by <see cref="DataTransferColumn.Name"/>.</remarks>
    public object this[DataTransferColumn column]
    {
        get
        {
            var index = ResolveOrdinal(column);
            return index.HasValue ? this[index.Value] : null;
        }
    }

    /// <summary>
    /// Gets the value of a <see cref="DataTransferColumn"/> from the <see cref="Columns"/> with the specified <paramref name="name"/>.
    /// </summary>
    /// <param name="name">The name of the column from which to return the value from.</param>
    /// <returns>An <see cref="object"/> that contains the data of the column, or <c>null</c> if no column with the specified <paramref name="name"/> is present in this row.</returns>
    public object this[string name]
    {
        get
        {
            var index = Columns.GetIndex(name);
            return index.HasValue ? this[index.Value] : null;
        }
    }

    /// <summary>
    /// Gets the value of a <see cref="DataTransferColumn"/> from the <see cref="Columns"/> with the specified <paramref name="index"/>.
    /// </summary>
    /// <param name="index">The zero-based index of the column from which to return the value from.</param>
    /// <returns>An <see cref="object"/> that contains the data of the column, or <c>null</c> if <paramref name="index"/> is less than zero.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="index"/> is greater than or equal to the number of columns in this row.
    /// </exception>
    public object this[int index]
    {
        get
        {
            if (index < 0) { return null; }
            Validator.ThrowIfGreaterThanOrEqual(index, Values.Length, nameof(index));
            return Values[index];
        }
    }

    /// <summary>
    /// Gets the value of a <see cref="DataTransferColumn"/> from the <see cref="Columns"/> with the specified <paramref name="column"/>.
    /// </summary>
    /// <typeparam name="TResult">The type of the result.</typeparam>
    /// <param name="column">The column from which to return the value from.</param>
    /// <returns>The value associated with the <paramref name="column"/> converted to the specified <typeparamref name="TResult"/>, or the default value of <typeparamref name="TResult"/> if <paramref name="column"/> is <c>null</c> or not present in this row.</returns>
    /// <remarks>Resolution checks <see cref="DataTransferColumn.Ordinal"/> first when the ordinal is in range and its column name matches <see cref="DataTransferColumn.Name"/>; otherwise, for non-empty names, it falls back to matching by <see cref="DataTransferColumn.Name"/>.</remarks>
    public TResult As<TResult>(DataTransferColumn column)
    {
        var index = ResolveOrdinal(column);
        return index.HasValue ? As<TResult>(index.Value) : default;
    }

    /// <summary>
    /// Gets the value of a <see cref="DataTransferColumn"/> from the <see cref="Columns"/> with the specified <paramref name="name"/>.
    /// </summary>
    /// <typeparam name="TResult">The type of the result.</typeparam>
    /// <param name="name">The name of the column from which to return the value from.</param>
    /// <returns>The value associated with the <paramref name="name"/> of a column converted to the specified <typeparamref name="TResult"/>.</returns>
    public TResult As<TResult>(string name)
    {
        var index = Columns.GetIndex(name);
        return index.HasValue ? As<TResult>(index.Value) : default;
    }

    /// <summary>
    /// Gets the value of a <see cref="DataTransferColumn"/> from the <see cref="Columns"/> with the specified <paramref name="index"/>.
    /// </summary>
    /// <typeparam name="TResult">The type of the result.</typeparam>
    /// <param name="index">The zero-based index of the column from which to return the value from.</param>
    /// <returns>The value associated with the zero-based <paramref name="index"/> of a column converted to the specified <typeparamref name="TResult"/>.</returns>
    public TResult As<TResult>(int index)
    {
        if (index < 0) { return default; }
        var target = typeof(TResult);
        var source = Columns[index].DataType;
        if (source != target) { throw new TypeArgumentOutOfRangeException("TResult", string.Format(CultureInfo.InvariantCulture, "There is a mismatch between the specified column referenced by 'index' and the type parameter 'TResult'. Expected type of 'TResult' was '{0}'.", Decorator.Enclose(source).ToFriendlyName(o => o.FullName = true))); }
        return (TResult)this[index];
    }

    private int? ResolveOrdinal(DataTransferColumn column)
    {
        if (column == null) { return null; }
        if (column.Ordinal >= 0 && column.Ordinal < Columns.Count && string.Equals(Columns[column.Ordinal].Name, column.Name, StringComparison.Ordinal))
        {
            return column.Ordinal;
        }
        return string.IsNullOrEmpty(column.Name) ? null : Columns.GetIndex(column.Name);
    }

    /// <summary>
    /// Returns a <see cref="string" /> that represents this instance.
    /// </summary>
    /// <returns>A <see cref="string" /> that represents this instance, or <see cref="string.Empty"/> when this row has no columns.</returns>
    public override string ToString()
    {
        if (Columns.Count == 0) { return string.Empty; }
        var builder = new StringBuilder();
        for (var i = 0; i < Columns.Count; i++)
        {
            var column = Columns[i];
            builder.AppendFormat(CultureInfo.InvariantCulture, "{0}={1} [{2}],", column.Name, Values[column.Ordinal], column.DataType.Name);
        }
        return builder.ToString(0, builder.Length - 1);
    }
}
