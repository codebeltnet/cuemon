using System;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Cuemon.Data;
public class DataManagerConnectionTest : Test
{
    public DataManagerConnectionTest(ITestOutputHelper output) : base(output)
    {
    }

    [Theory]
    [InlineData(false, ConnectionState.Closed)]
    [InlineData(true, ConnectionState.Open)]
    public void ExecuteReader_ShouldReleaseConnection_WhenCommandFails(bool leaveConnectionOpen, ConnectionState expected)
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var sut = new SingleConnectionDataManager(connection, o => o.LeaveConnectionOpen = leaveConnectionOpen);

        Assert.Throws<SqliteException>(() => sut.ExecuteReader("SELECT * FROM Missing"));

        Assert.Equal(expected, connection.State);
    }

    [Theory]
    [InlineData(false, ConnectionState.Closed)]
    [InlineData(true, ConnectionState.Open)]
    public async Task ExecuteReaderAsync_ShouldReleaseConnection_WhenCommandFails(bool leaveConnectionOpen, ConnectionState expected)
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var sut = new SingleConnectionDataManager(connection, o => o.LeaveConnectionOpen = leaveConnectionOpen);

        await Assert.ThrowsAsync<SqliteException>(() => sut.ExecuteReaderAsync("SELECT * FROM Missing"));

        Assert.Equal(expected, connection.State);
    }

    [Fact]
    public async Task ExecuteReaderAsync_ShouldReleaseConnection_WhenCanceled()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var sut = new SingleConnectionDataManager(connection, null);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sut.ExecuteReaderAsync("SELECT 1", new CancellationToken(true)));

        Assert.Equal(ConnectionState.Closed, connection.State);
    }

    [Theory]
    [InlineData(false, CommandBehavior.CloseConnection, ConnectionState.Closed)]
    [InlineData(false, CommandBehavior.Default, ConnectionState.Closed)]
    [InlineData(true, CommandBehavior.CloseConnection, ConnectionState.Closed)]
    [InlineData(true, CommandBehavior.Default, ConnectionState.Open)] // opened by the consumer, and a successful reader would not close it either
    public async Task ExecuteReader_ShouldRespectConnectionOwnership_WhenCommandFails(bool openedByConsumer, CommandBehavior behavior, ConnectionState expected)
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        using var asyncConnection = new SqliteConnection("Data Source=:memory:");
        if (openedByConsumer)
        {
            connection.Open();
            asyncConnection.Open();
        }
        var sut = new SingleConnectionDataManager(connection, o => o.PreferredReaderBehavior = behavior);
        var asyncSut = new SingleConnectionDataManager(asyncConnection, o => o.PreferredReaderBehavior = behavior);

        Assert.Throws<SqliteException>(() => sut.ExecuteReader("SELECT * FROM Missing"));
        await Assert.ThrowsAsync<SqliteException>(() => asyncSut.ExecuteReaderAsync("SELECT * FROM Missing"));

        Assert.Equal((expected, expected), (connection.State, asyncConnection.State));
    }

    [Theory]
    [InlineData(false, false, CommandBehavior.CloseConnection, ConnectionState.Closed)]
    [InlineData(false, false, CommandBehavior.Default, ConnectionState.Closed)]
    [InlineData(false, true, CommandBehavior.CloseConnection, ConnectionState.Closed)]
    [InlineData(false, true, CommandBehavior.Default, ConnectionState.Closed)]
    [InlineData(true, true, CommandBehavior.CloseConnection, ConnectionState.Open)]
    [InlineData(true, true, CommandBehavior.Default, ConnectionState.Open)]
    public async Task ExecuteAndExecuteScalar_ShouldIgnorePreferredReaderBehavior_WhenCommandFails(bool leaveConnectionOpen, bool openedByConsumer, CommandBehavior behavior, ConnectionState expected)
    {
        const string sql = "SELECT * FROM Missing";

        var execute = await GetStateAfterFailureAsync(sut => Task.FromResult(sut.Execute(sql)));
        var executeAsync = await GetStateAfterFailureAsync(sut => sut.ExecuteAsync(sql));
        var executeScalar = await GetStateAfterFailureAsync(sut => Task.FromResult(sut.ExecuteScalar(sql)));
        var executeScalarAsync = await GetStateAfterFailureAsync(sut => sut.ExecuteScalarAsync(sql));

        Assert.Equal((expected, expected, expected, expected), (execute, executeAsync, executeScalar, executeScalarAsync));

        async Task<ConnectionState> GetStateAfterFailureAsync(Func<DataManager, Task> executor)
        {
            using var connection = new SqliteConnection("Data Source=:memory:");
            if (openedByConsumer) { connection.Open(); }
            var sut = new SingleConnectionDataManager(connection, o =>
            {
                o.LeaveConnectionOpen = leaveConnectionOpen;
                o.PreferredReaderBehavior = behavior;
            });
            await Assert.ThrowsAsync<SqliteException>(() => executor(sut));
            return connection.State;
        }
    }

    [Fact]
    public async Task ExecuteScalar_ShouldReleaseConnection_WhenOpeningFailsAfterConnectionWasAcquired()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        using var asyncConnection = new SqliteConnection("Data Source=:memory:");
        ThrowOnceWhen(connection, ConnectionState.Open);
        ThrowOnceWhen(asyncConnection, ConnectionState.Open);
        var sut = new SingleConnectionDataManager(connection, null);
        var asyncSut = new SingleConnectionDataManager(asyncConnection, null);

        Assert.Throws<InvalidOperationException>(() => sut.ExecuteScalar("SELECT 1"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => asyncSut.ExecuteScalarAsync("SELECT 1"));

        Assert.Equal((ConnectionState.Closed, ConnectionState.Closed), (connection.State, asyncConnection.State));
    }

    [Fact]
    public async Task ExecuteReader_ShouldThrowOriginalException_WhenReleasingConnectionAlsoFails()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        using var asyncConnection = new SqliteConnection("Data Source=:memory:");
        ThrowOnceWhen(connection, ConnectionState.Closed);
        ThrowOnceWhen(asyncConnection, ConnectionState.Closed);
        var sut = new SingleConnectionDataManager(connection, null);
        var asyncSut = new SingleConnectionDataManager(asyncConnection, null);

        Assert.Throws<SqliteException>(() => sut.ExecuteReader("SELECT * FROM Missing"));
        await Assert.ThrowsAsync<SqliteException>(() => asyncSut.ExecuteReaderAsync("SELECT * FROM Missing"));

        Assert.Equal((ConnectionState.Closed, ConnectionState.Closed), (connection.State, asyncConnection.State));
    }

    [Fact]
    public void ExecuteReader_ShouldLeaveConnectionToReader_WhenCommandSucceeds()
    {
        using var connection = new SqliteConnection("Data Source=:memory:");
        var sut = new SingleConnectionDataManager(connection, o => o.LeaveCommandOpen = true); // SQLite closes the reader together with its command

        using (var reader = sut.ExecuteReader("SELECT 1"))
        {
            Assert.Equal(ConnectionState.Open, connection.State);
            Assert.True(reader.Read());
        }

        Assert.Equal(ConnectionState.Closed, connection.State);
    }

    private static void ThrowOnceWhen(SqliteConnection connection, ConnectionState state)
    {
        connection.StateChange += Handler;

        void Handler(object sender, StateChangeEventArgs e)
        {
            if (e.CurrentState != state) { return; }
            connection.StateChange -= Handler;
            throw new InvalidOperationException($"Injected failure on {state}.");
        }
    }

    private sealed class SingleConnectionDataManager : DataManager
    {
        private readonly SqliteConnection _connection;

        public SingleConnectionDataManager(SqliteConnection connection, Action<DataManagerOptions> setup) : base(o =>
        {
            o.ConnectionString = connection.ConnectionString;
            setup?.Invoke(o);
        })
        {
            _connection = connection;
        }

        public override DataManager Clone()
        {
            throw new NotSupportedException();
        }

        protected override IDbCommand GetDbCommand(DataStatement statement)
        {
            return new SqliteCommand(statement.Text, _connection);
        }
    }
}
