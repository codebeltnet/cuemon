---
uid: Cuemon.Data.DatabaseDependency
example:
- *content
---

The following example demonstrates how to use <see cref="DatabaseDependency"/> to monitor a relational data source for changes and notify dependent objects. It sets up a `Lazy<DatabaseWatcher>` with a stub connection and a command that executes `SELECT COUNT(*) FROM Products`, then creates a `DatabaseDependency` with a change event handler that writes to the console. The dependency is started asynchronously, showing how to watch a relational data source for data-change notifications.

```csharp
// Program.cs
using System;
using System.Data;
using System.Threading.Tasks;
using Cuemon.Data;
using Cuemon.Runtime;
using MyApp.Examples;

await new DatabaseDependencyExample().DemonstrateAsync();

namespace MyApp.Examples
{
    public class DatabaseDependencyExample
    {
        public async Task DemonstrateAsync()
        {
            var queryCount = 0;
            var changed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            var lazyWatcher = new Lazy<DatabaseWatcher>(() =>
            {
                var connection = new StubConnection(() => ++queryCount);
                return new DatabaseWatcher(
                    connection,
                    conn =>
                    {
                        var command = conn.CreateCommand();
                        command.CommandText = "SELECT COUNT(*) FROM Products";
                        return command.ExecuteReader();
                    },
                    o =>
                    {
                        o.DueTime = TimeSpan.FromMilliseconds(20);
                        o.Period = TimeSpan.FromMilliseconds(50);
                    });
            });

            var dependency = new DatabaseDependency(lazyWatcher, breakTieOnChanged: true);

            dependency.DependencyChanged += (sender, args) =>
            {
                Console.WriteLine("Database data has changed!");
                changed.TrySetResult(true);
            };

            await dependency.StartAsync();
            Console.WriteLine("Database dependency started.");
            await changed.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Console.WriteLine($"HasChanged: {dependency.HasChanged}");
        }

        private sealed class StubConnection : IDbConnection
        {
            private readonly Func<int> _nextValue;

            public StubConnection(Func<int> nextValue) => _nextValue = nextValue;

            public string ConnectionString { get; set; }
            public int ConnectionTimeout => 30;
            public string Database => "MyDb";
            public ConnectionState State => ConnectionState.Closed;
            public IDbTransaction BeginTransaction() => null;
            public IDbTransaction BeginTransaction(IsolationLevel il) => null;
            public void ChangeDatabase(string databaseName) { }
            public void Close() { }
            public IDbCommand CreateCommand() => new StubCommand(_nextValue);
            public void Open() { }
            public void Dispose() { }
        }

        private sealed class StubCommand : IDbCommand
        {
            private readonly Func<int> _nextValue;

            public StubCommand(Func<int> nextValue) => _nextValue = nextValue;

            public string CommandText { get; set; }
            public int CommandTimeout { get; set; }
            public CommandType CommandType { get; set; }
            public IDbConnection Connection { get; set; }
            public IDataParameterCollection Parameters => null;
            public IDbTransaction Transaction { get; set; }
            public UpdateRowSource UpdatedRowSource { get; set; }
            public bool DesignTimeVisible { get; set; }
            public void Cancel() { }
            public IDbDataParameter CreateParameter() => null;
            public int ExecuteNonQuery() => 0;
            public IDataReader ExecuteReader() => new StubDataReader(_nextValue());
            public IDataReader ExecuteReader(CommandBehavior behavior) => ExecuteReader();
            public object ExecuteScalar() => _nextValue();
            public void Prepare() { }
            public void Dispose() { }
        }

        private sealed class StubDataReader : IDataReader
        {
            private readonly int _value;
            private bool _read;

            public StubDataReader(int value) => _value = value;

            public object this[int i] => _value;
            public object this[string name] => _value;
            public int Depth => 0;
            public bool IsClosed => false;
            public int RecordsAffected => -1;
            public int FieldCount => 1;
            public void Close() { }
            public void Dispose() { }
            public bool GetBoolean(int i) => _value != 0;
            public byte GetByte(int i) => (byte)_value;
            public long GetBytes(int i, long fieldOffset, byte[] buffer, int bufferoffset, int length) => 0;
            public char GetChar(int i) => (char)_value;
            public long GetChars(int i, long fieldoffset, char[] buffer, int bufferoffset, int length) => 0;
            public IDataReader GetData(int i) => null;
            public string GetDataTypeName(int i) => "int";
            public DateTime GetDateTime(int i) => DateTime.MinValue;
            public decimal GetDecimal(int i) => _value;
            public double GetDouble(int i) => _value;
            public Type GetFieldType(int i) => typeof(int);
            public float GetFloat(int i) => _value;
            public Guid GetGuid(int i) => Guid.Empty;
            public short GetInt16(int i) => (short)_value;
            public int GetInt32(int i) => _value;
            public long GetInt64(int i) => _value;
            public string GetName(int i) => "Count";
            public int GetOrdinal(string name) => 0;
            public DataTable GetSchemaTable() => null;
            public string GetString(int i) => _value.ToString();
            public object GetValue(int i) => _value;
            public int GetValues(object[] values) { values[0] = _value; return 1; }
            public bool IsDBNull(int i) => false;
            public bool NextResult() => false;
            public bool Read()
            {
                if (_read) { return false; }
                _read = true;
                return true;
            }
        }
    }
}
```

<!-- docfx-run-actions:start -->
<div class="docfx-run-actions" data-example-id="0f47b5a8c16a523c92e4e178"><a href="~/run-actions/0f47b5a8c16a523c92e4e178/native.ps1" data-transport="native">View Native Script</a> · <a href="~/run-actions/0f47b5a8c16a523c92e4e178/docker.ps1" data-transport="docker">View Docker Script</a></div>
<!-- docfx-run-actions:end -->
