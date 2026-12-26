using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Extensions;
public class AsyncDisposableTest : Test
{
    public AsyncDisposableTest(ITestOutputHelper output) : base(output)
    {
    }

    private class TestAsyncDisposable : AsyncDisposable
    {
        public bool ManagedResourcesDisposed { get; private set; }

        public bool IsAsyncOperationCompleted { get; private set; }

        public bool UnmanagedResourcesDisposed { get; private set; }

        protected override ValueTask OnDisposeManagedResourcesAsync()
        {
            ManagedResourcesDisposed = true;
            return new ValueTask(Task.Run(async () =>
            {
                await Task.Delay(100); // Simulate async work
                IsAsyncOperationCompleted = true;
            }));
        }

        protected override void OnDisposeUnmanagedResources()
        {
            UnmanagedResourcesDisposed = true;
        }
    }

    [Fact]
    public async Task DisposeAsync_ShouldCallOnDisposeManagedResourcesAsync()
    {
        // Arrange
        var disposable = new TestAsyncDisposable();

        // Act
        await disposable.DisposeAsync();

        // Assert
        Assert.True(disposable.ManagedResourcesDisposed);
    }

    [Fact]
    public async Task DisposeAsync_ShouldSuppressFinalize()
    {
        // Arrange
        var disposable = new TestAsyncDisposable();

        // Act
        await disposable.DisposeAsync();

        // Assert
        Assert.True(disposable.Disposed);
    }

    [Theory]
    [InlineData(100)]  // Fast disposal
    [InlineData(1000)] // Slower disposal
    public async Task DisposeAsync_ShouldHandleVariousAsyncScenarios(int delayMs)
    {
        // Arrange
        var disposable = new TestAsyncDisposable();
        var sw = Stopwatch.StartNew();

        // Act
        await using (disposable)
        {
            await Task.Delay(delayMs);
        }

        sw.Stop();

        // Assert
        Assert.True(disposable.ManagedResourcesDisposed);
        Assert.True(disposable.IsAsyncOperationCompleted);
        Assert.True(sw.ElapsedMilliseconds >= delayMs);
    }

    [Fact]
    public async Task DisposeAsync_ShouldReleaseResourcesOnce_WhenCalledRepeatedly()
    {
        var sut = new TrackingAsyncDisposable();

        await sut.DisposeAsync();
        await sut.DisposeAsync();

        Assert.True(sut.Disposed);
        Assert.Equal(new[] { "ManagedAsync", "Unmanaged" }, sut.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DisposeAsync_ShouldReleaseResourcesOnce_AlsoWhenManagedResourcesFail(bool failAfterAwait)
    {
        var exception = new InvalidOperationException("Managed cleanup failed.");
        var sut = new TrackingAsyncDisposable(() => failAfterAwait ? FailAfterAwaitAsync(exception) : throw exception);

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(async () => await sut.DisposeAsync());

        Assert.Same(exception, actual);
        Assert.True(sut.Disposed);
        Assert.Equal(new[] { "ManagedAsync", "Unmanaged" }, sut.Calls);

        await sut.DisposeAsync();
        sut.Dispose();

        Assert.Equal(new[] { "ManagedAsync", "Unmanaged" }, sut.Calls);
    }

    [Fact]
    public async Task DisposeAsync_ShouldPreserveBothExceptions_WhenBothCleanupHooksThrow()
    {
        var managedException = new InvalidOperationException("Managed cleanup failed.");
        var unmanagedException = new InvalidOperationException("Unmanaged cleanup failed.");
        var sut = new TrackingAsyncDisposable(() => throw managedException, unmanagedException);

        var actual = await Assert.ThrowsAsync<AggregateException>(async () => await sut.DisposeAsync());

        Assert.Collection(actual.InnerExceptions,
            exception => Assert.Same(managedException, exception),
            exception => Assert.Same(unmanagedException, exception));
        Assert.True(sut.Disposed);

        await sut.DisposeAsync();

        Assert.Equal(new[] { "ManagedAsync", "Unmanaged" }, sut.Calls);
    }

    [Fact]
    public async Task DisposeAsync_ShouldPreserveException_WhenOnlyUnmanagedCleanupThrows()
    {
        var exception = new InvalidOperationException("Unmanaged cleanup failed.");
        var sut = new TrackingAsyncDisposable(unmanagedException: exception);

        Assert.Same(exception, await Assert.ThrowsAsync<InvalidOperationException>(async () => await sut.DisposeAsync()));

        await sut.DisposeAsync();

        Assert.Equal(new[] { "ManagedAsync", "Unmanaged" }, sut.Calls);
    }

    [Fact]
    public async Task DisposeAsync_ShouldReleaseManagedResourcesAsynchronously_WhenAlreadyDisposedSynchronously()
    {
        var sut = new TrackingAsyncDisposable();

        sut.Dispose();
        await sut.DisposeAsync();

        Assert.Equal(new[] { "Managed", "Unmanaged", "ManagedAsync" }, sut.Calls);
    }

    [Fact]
    public async Task Dispose_ShouldDoNothing_WhenAlreadyDisposedAsynchronously()
    {
        var sut = new TrackingAsyncDisposable();

        await sut.DisposeAsync();
        sut.Dispose();

        Assert.Equal(new[] { "ManagedAsync", "Unmanaged" }, sut.Calls);
    }

    [Fact]
    public async Task DisposeAsync_ShouldReturnWithoutReleasingResources_WhenAnotherCallIsInProgress()
    {
        var pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var sut = new TrackingAsyncDisposable(() => pending.Task);

        var first = sut.DisposeAsync().AsTask();
        var second = sut.DisposeAsync().AsTask();
        var firstCompletedEarly = first.IsCompleted;
        var secondCompletedEarly = second.IsCompleted;
        var disposedEarly = sut.Disposed;
        pending.SetResult(true);
        await Task.WhenAll(first, second);

        Assert.False(firstCompletedEarly);
        Assert.True(secondCompletedEarly);
        Assert.False(disposedEarly);
        Assert.True(sut.Disposed);
        Assert.Equal(new[] { "ManagedAsync", "Unmanaged" }, sut.Calls);
    }

    [Fact]
    public async Task Dispose_ShouldReleaseUnmanagedResourcesOnce_WhenDisposeAsyncIsInProgress()
    {
        var pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var sut = new TrackingAsyncDisposable(() => pending.Task);

        var first = sut.DisposeAsync().AsTask();
        sut.Dispose();
        pending.SetResult(true);
        await first;

        Assert.Equal(new[] { "ManagedAsync", "Managed", "Unmanaged" }, sut.Calls);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public void DisposeAsync_ShouldSuppressFinalizer_OnlyWhenSuccessful(bool fail, int expectedFinalizerCalls)
    {
        var finalizerCalls = new StrongBox<int>();
        var reference = DisposeFinalizableInstance(fail, finalizerCalls);

        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced);
        GC.WaitForPendingFinalizers();
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced);

        Assert.False(reference.IsAlive);
        Assert.Equal(expectedFinalizerCalls, finalizerCalls.Value);
    }

    private static async Task FailAfterAwaitAsync(Exception exception)
    {
        await Task.Yield();
        throw exception;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference DisposeFinalizableInstance(bool fail, StrongBox<int> finalizerCalls)
    {
        var sut = new FinalizableAsyncDisposable(fail, finalizerCalls);
        var disposal = sut.DisposeAsync().AsTask();
        Assert.True(disposal.IsCompleted);
        Assert.Equal(fail, disposal.Exception != null);
        return new WeakReference(sut, true);
    }

    private sealed class TrackingAsyncDisposable : AsyncDisposable
    {
        private readonly Func<Task> _managedCleanup;
        private readonly Exception _unmanagedException;

        public TrackingAsyncDisposable(Func<Task> managedCleanup = null, Exception unmanagedException = null)
        {
            _managedCleanup = managedCleanup ?? (() => Task.CompletedTask);
            _unmanagedException = unmanagedException;
        }

        public List<string> Calls { get; } = new List<string>();

        protected override void OnDisposeManagedResources()
        {
            Calls.Add("Managed");
        }

        protected override ValueTask OnDisposeManagedResourcesAsync()
        {
            Calls.Add("ManagedAsync");
            return new ValueTask(_managedCleanup());
        }

        protected override void OnDisposeUnmanagedResources()
        {
            Calls.Add("Unmanaged");
            if (_unmanagedException != null) { throw _unmanagedException; }
        }
    }

    private sealed class FinalizableAsyncDisposable : AsyncDisposable
    {
        private readonly bool _fail;
        private readonly StrongBox<int> _finalizerCalls;

        public FinalizableAsyncDisposable(bool fail, StrongBox<int> finalizerCalls)
        {
            _fail = fail;
            _finalizerCalls = finalizerCalls;
        }

        ~FinalizableAsyncDisposable()
        {
            _finalizerCalls.Value++;
            Dispose(false);
        }

        protected override ValueTask OnDisposeManagedResourcesAsync()
        {
            if (_fail) { throw new InvalidOperationException(); }
            return default;
        }
    }
}
