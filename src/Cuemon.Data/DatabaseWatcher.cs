using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Cuemon.Runtime;
using Cuemon.Security;

namespace Cuemon.Data;
/// <summary>
/// Provides a watcher implementation designed to monitor and signal changes applied to a relational database by raising the <see cref="Watcher.Changed"/> event.
/// </summary>
/// <seealso cref="Watcher" />
public class DatabaseWatcher : Watcher
{
#if NET10_0_OR_GREATER
    private readonly System.Threading.Lock _lock = new();
#else
    private readonly object _lock = new();
#endif

    /// <summary>
    /// Initializes a new instance of the <see cref="DatabaseWatcher"/> class.
    /// </summary>
    /// <param name="connection">The <see cref="IDbConnection"/> used to connect to a database.</param>
    /// <param name="readerFactory">The function delegate that will resolve an implementation of an <see cref="IDataReader"/>.</param>
    /// <param name="setup">The <see cref="WatcherOptions" /> which may be configured.</param>
    public DatabaseWatcher(IDbConnection connection, Func<IDbConnection, IDataReader> readerFactory, Action<WatcherOptions> setup = null) : base(setup)
    {
        Validator.ThrowIfNull(connection);
        Validator.ThrowIfNull(readerFactory);
        Connection = connection;
        ReaderFactory = readerFactory;
    }

    /// <summary>
    /// Gets the <see cref="IDbConnection"/> of this instance.
    /// </summary>
    /// <value>The <see cref="IDbConnection"/> of this instance.</value>
    public IDbConnection Connection { get; }

    /// <summary>
    /// Gets the function delegate that will resolve an implementation of an <see cref="IDataReader"/>.
    /// </summary>
    /// <value>The function delegate that will resolve an implementation of an <see cref="IDataReader"/>.</value>
    public Func<IDbConnection, IDataReader> ReaderFactory { get; }

    /// <summary>
    /// Gets the checksum that is associated with the query specified in <see cref="ReaderFactory"/>.
    /// </summary>
    /// <value>The checksum that is associated with the query specified in <see cref="ReaderFactory"/>.</value>
    public string Checksum { get; private set; }

    /// <summary>
    /// Handles the signaling of this <see cref="DatabaseWatcher" />.
    /// </summary>
    /// <returns>The task object representing the asynchronous operation.</returns>
    protected override Task HandleSignalingAsync()
    {
        lock (_lock)
        {
            try
            {
                if (Connection.State != ConnectionState.Open) { Connection.Open(); }

                var checksums = new List<long>();
                var hasher = HashFactory.CreateFnv64();
                var row = new List<byte>(); // reused by the rows of this signal only
                using (var reader = ReaderFactory.Invoke(Connection))
                {
                    while (reader.Read())
                    {
                        var readerValues = new object[reader.FieldCount];
                        reader.GetValues(readerValues);
                        row.Clear();
                        foreach (var value in readerValues) { AppendValue(row, value, hasher); }
                        checksums.Add(hasher.ComputeHash(row.ToArray()).To(hash => BitConverter.ToInt64(hash, 0)));
                    }
                }

                var currentChecksum = HashFactory.CreateCrc64().ComputeHash(checksums.Cast<IConvertible>()).ToHexadecimalString();

                Checksum ??= currentChecksum;
                if (!Checksum.Equals(currentChecksum, StringComparison.OrdinalIgnoreCase))
                {
                    SetUtcLastModified(DateTime.UtcNow);
                    OnChangedRaised();
                }
                Checksum = currentChecksum;
            }
            finally
            {
                Connection.Close();
            }
        }
        return Task.CompletedTask;
    }

    private static void AppendValue(List<byte> row, object value, Hash hasher)
    {
        if (value == null || value == DBNull.Value)
        {
            row.AddRange(Convertible.GetBytes(-1)); // keeps the position of a missing value, and tells it from an empty one
            return;
        }
        if (value is byte[] bytes)
        {
            row.AddRange(Convertible.GetBytes(bytes.Length));
            row.AddRange(hasher.ComputeHash(bytes).GetBytes()); // a large value is not copied
            return;
        }
        var text = ToInvariantString(value) ?? string.Empty; // a custom type may return null
        row.AddRange(Convertible.GetBytes(text.Length)); // keeps the boundary between two values
        row.AddRange(Convertible.GetBytes(text));
    }

    private static string ToInvariantString(object value)
    {
        switch (value)
        {
            case DateTime dateTime:
                return dateTime.ToString("O", CultureInfo.InvariantCulture);
            case DateTimeOffset dateTimeOffset:
                return dateTimeOffset.ToString("O", CultureInfo.InvariantCulture);
#if NET10_0_OR_GREATER
            case TimeOnly timeOnly:
                return timeOnly.ToString("O", CultureInfo.InvariantCulture); // the default format has no seconds
#endif
            case double number:
                return number.ToString("R", CultureInfo.InvariantCulture);
            case float number:
                return number.ToString("R", CultureInfo.InvariantCulture);
            case IFormattable formattable:
                return formattable.ToString(null, CultureInfo.InvariantCulture);
            default:
                return value.ToString();
        }
    }
}
