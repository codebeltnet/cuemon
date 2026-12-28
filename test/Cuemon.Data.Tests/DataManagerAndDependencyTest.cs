using System;
using System.Data;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit;
using Cuemon.Runtime;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Cuemon.Data;
public class DataManagerAndDependencyTest : Test
{
    public DataManagerAndDependencyTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public async Task AsyncAndWatcherDependency_ShouldReactToChanges()
    {
        var manager = CreateManager();
        var affected = await manager.ExecuteAsync(new DataStatement("UPDATE Product SET DiscontinuedDate = @expired", o =>
        {
            o.Parameters = new IDataParameter[] { new SqliteParameter("@expired", DateTime.UtcNow) };
        }));
        var scalar = await manager.ExecuteScalarAsync(new DataStatement("SELECT Name FROM Product WHERE ProductID = 1"));

        Assert.Equal(504, affected);
        Assert.Equal("Adjustable Race", scalar);

        var connectionString = $"Data Source=watcher-{Guid.NewGuid():N};Mode=Memory;Cache=Shared";
        using var rootConnection = new SqliteConnection(connectionString);
        rootConnection.Open();
        using (var command = rootConnection.CreateCommand())
        {
            command.CommandText = "CREATE TABLE Item (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL); INSERT INTO Item VALUES (1, 'Alpha');";
            command.ExecuteNonQuery();
        }

        using var watcherConnection = new SqliteConnection(connectionString);
        var watcher = new TestDatabaseWatcher(watcherConnection, CreateReader, o =>
        {
            o.DueTime = Timeout.InfiniteTimeSpan;
            o.Period = Timeout.InfiniteTimeSpan;
        });
        var changedSignals = 0;
        watcher.Changed += (_, _) => changedSignals++;

        await watcher.SignalAsync();
        Assert.NotNull(watcher.Checksum);
        Assert.Equal(0, changedSignals);
        Assert.Equal(ConnectionState.Closed, watcherConnection.State);

        using (var command = rootConnection.CreateCommand())
        {
            command.CommandText = "UPDATE Item SET Name = 'Beta' WHERE Id = 1;";
            command.ExecuteNonQuery();
        }

        await watcher.SignalAsync();
        Assert.Equal(1, changedSignals);
        Assert.Equal(ConnectionState.Closed, watcherConnection.State);

        var dependencyChanged = new TaskCompletionSource<DateTime?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var dependency = new DatabaseDependency(new Lazy<DatabaseWatcher>(() => watcher));
        dependency.DependencyChanged += (_, e) => dependencyChanged.TrySetResult(e.UtcLastModified);
        await dependency.StartAsync();

        using (var command = rootConnection.CreateCommand())
        {
            command.CommandText = "INSERT INTO Item VALUES (2, 'Gamma');";
            command.ExecuteNonQuery();
        }

        watcher.ChangeSignaling(TimeSpan.Zero, Timeout.InfiniteTimeSpan);
        var modified = await WaitOrThrowAsync(dependencyChanged.Task, TimeSpan.FromSeconds(5));
        Assert.True(dependency.HasChanged);
        Assert.Equal(modified, dependency.UtcLastModified);
        Assert.Throws<ArgumentNullException>(() => new DatabaseWatcher(null, CreateReader));
        Assert.Throws<ArgumentNullException>(() => new DatabaseWatcher(watcherConnection, null));
        Assert.Throws<ArgumentNullException>(() => new DatabaseDependency((Lazy<DatabaseWatcher>)null));

        static IDataReader CreateReader(IDbConnection connection)
        {
            var command = connection.CreateCommand();
            command.CommandText = "SELECT Id, Name FROM Item ORDER BY Id";
            return command.ExecuteReader();
        }
    }

    private static async Task<T> WaitOrThrowAsync<T>(Task<T> task, TimeSpan timeout)
    {
        var timeoutTask = Task.Delay(timeout);
        if (await Task.WhenAny(task, timeoutTask) != task) { throw new TimeoutException(); }
        return await task;
    }

    private static Assets.FakeDataManager CreateManager()
    {
        var manager = new Assets.FakeDataManager(o =>
        {
            o.LeaveConnectionOpen = true;
            o.LeaveCommandOpen = true;
            o.ConnectionString = $"Data Source=coverage-{Guid.NewGuid():N};Mode=Memory;Cache=Shared";
        });
        Assets.SqliteDatabase.Create(manager, null);
        return manager;
    }

    private sealed class TestDatabaseWatcher : DatabaseWatcher
    {
        public TestDatabaseWatcher(IDbConnection connection, Func<IDbConnection, IDataReader> readerFactory, Action<WatcherOptions> setup = null) : base(connection, readerFactory, setup)
        {
        }

        public Task SignalAsync()
        {
            return HandleSignalingAsync();
        }
    }

    [Theory]
    [MemberData(nameof(GetDistinctRows))]
    public async Task DatabaseWatcher_ShouldSignalChange_WhenRowsAreDifferent(object[] before, object[] after)
    {
        var current = before;
        var changes = 0;
        using (var watcher = new TestDatabaseWatcher(new SqliteConnection("Data Source=:memory:"), _ => CreateTable(current).CreateDataReader()))
        {
            watcher.Changed += (_, _) => changes++;

            await watcher.SignalAsync();
            await watcher.SignalAsync();
            Assert.Equal(0, changes);

            current = after;
            await watcher.SignalAsync();
            Assert.Equal(1, changes);

            await watcher.SignalAsync();
            Assert.Equal(1, changes);
        }
    }

    [Fact]
    public async Task DatabaseWatcher_ShouldNotSignalChange_WhenOnlyCultureIsDifferent()
    {
        var changes = 0;
        var previous = CultureInfo.CurrentCulture;
        using (var watcher = new TestDatabaseWatcher(new SqliteConnection("Data Source=:memory:"), _ => CreateTable(new object[] { 1.5m, new DateTime(2024, 1, 31) }).CreateDataReader()))
        {
            watcher.Changed += (_, _) => changes++;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("en-US");
                await watcher.SignalAsync();
                CultureInfo.CurrentCulture = new CultureInfo("da-DK");
                await watcher.SignalAsync();
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
            Assert.Equal(0, changes);
        }
    }

    [Fact]
    public async Task DatabaseWatcher_ShouldKeepBaselineAndCloseConnection_WhenReaderFails()
    {
        var changes = 0;
        var fail = false;
        var current = new object[] { "a", "b" };
        using (var connection = new SqliteConnection("Data Source=:memory:"))
        using (var watcher = new TestDatabaseWatcher(connection, _ => fail ? throw new DataException() : CreateTable(current).CreateDataReader()))
        {
            watcher.Changed += (_, _) => changes++;
            await watcher.SignalAsync();
            var checksum = watcher.Checksum;

            fail = true;
            await Assert.ThrowsAsync<DataException>(() => watcher.SignalAsync());
            Assert.Equal(checksum, watcher.Checksum);
            Assert.Equal(ConnectionState.Closed, connection.State);

            fail = false;
            await watcher.SignalAsync();
            Assert.Equal(0, changes);

            current = new object[] { "a", "c" };
            await watcher.SignalAsync();
            Assert.Equal(1, changes);
        }
    }

    [Fact]
    public async Task DatabaseWatcher_ShouldAcceptValue_WhenTextIsNull()
    {
        using (var watcher = new TestDatabaseWatcher(new SqliteConnection("Data Source=:memory:"), _ => CreateTable(new object[] { new NullText(), "a" }).CreateDataReader()))
        {
            await watcher.SignalAsync();
            Assert.NotNull(watcher.Checksum);
        }
    }

    public static TheoryData<object[], object[]> GetDistinctRows()
    {
        var timestamp = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        return new TheoryData<object[], object[]>
        {
            { new object[] { "a", "b" }, new object[] { "a", "c" } },
            { new object[] { DBNull.Value, "a" }, new object[] { "a", DBNull.Value } },
            { new object[] { DBNull.Value, "a" }, new object[] { "", "a" } },
            { new object[] { "ab", "c" }, new object[] { "a", "bc" } },
            { new object[] { "a", new byte[] { 1 } }, new object[] { "a", new byte[] { 2 } } },
            { new object[] { "a", timestamp }, new object[] { "a", timestamp.AddMilliseconds(1) } },
            { new object[] { "a", new DateTimeOffset(timestamp) }, new object[] { "a", new DateTimeOffset(timestamp).AddTicks(1) } },
            { new object[] { "a", TimeSpan.FromSeconds(1) }, new object[] { "a", TimeSpan.FromSeconds(1).Add(TimeSpan.FromTicks(1)) } },
#if NET10_0_OR_GREATER
            { new object[] { "a", new TimeOnly(1, 2, 3) }, new object[] { "a", new TimeOnly(1, 2, 4) } },
#endif
            { new object[] { "a", 0.84551240822557006d }, new object[] { "a", 0.84551240822557d } }, // the same text with the default format on .NET Framework
            { new object[] { "a", 16777215f }, new object[] { "a", 16777214f } }
        };
    }

    private sealed class NullText
    {
        public override string ToString()
        {
            return null;
        }
    }

    private static DataTable CreateTable(object[] row)
    {
        var table = new DataTable();
        table.Columns.Add("First", typeof(object));
        table.Columns.Add("Second", typeof(object));
        table.Rows.Add(row);
        return table;
    }
}
