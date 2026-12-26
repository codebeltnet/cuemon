using System;
using System.Threading;
using System.Threading.Tasks;

namespace Cuemon.Extensions;
/// <summary>
/// Provides a mechanism for asynchronously releasing both managed and unmanaged resources with focus on the former.
/// </summary>
/// <seealso cref="Disposable" />
/// <seealso cref="IAsyncDisposable" />
public abstract class AsyncDisposable : Disposable, IAsyncDisposable
{
    private int _disposing;

    /// <summary>
    /// Called when this object is being disposed by either <see cref="Disposable.Dispose()"/> or <see cref="Disposable.Dispose(bool)"/> having <c>disposing</c> set to <c>true</c> and <see cref="Disposable.Disposed"/> is <c>false</c>.
    /// </summary>
    /// <remarks>You should almost never override this - unless you want to call it from <see cref="OnDisposeManagedResourcesAsync"/>.</remarks>
    protected override void OnDisposeManagedResources()
    {
    }

    /// <summary>
    /// Called when this object is being disposed by <see cref="DisposeAsync()"/>.
    /// </summary>
    protected abstract ValueTask OnDisposeManagedResourcesAsync();

    /// <summary>
    /// Asynchronously releases the resources used by the <see cref="AsyncDisposable"/>.
    /// </summary>
    /// <returns>A <see cref="ValueTask"/> that represents the asynchronous dispose operation.</returns>
    /// <remarks>
    /// Only the first call releases resources; a subsequent call does nothing, also when the first call failed. A call made while the first is still in progress returns without waiting for it.
    /// <br/>
    /// Unmanaged resources are released also when <see cref="OnDisposeManagedResourcesAsync"/> fails. If both fail, an <see cref="AggregateException"/> with both exceptions is thrown.
    /// <br/>
    /// <see cref="Disposable.Dispose()"/> does not call <see cref="OnDisposeManagedResourcesAsync"/>; calling this method afterwards still does.
    /// <br/>
    /// https://learn.microsoft.com/en-us/dotnet/standard/garbage-collection/implementing-disposeasync#the-disposeasync-method
    /// </remarks>
    public async ValueTask DisposeAsync()
    {
        // Disposed is not a substitute for this flag: after Dispose() the asynchronous cleanup has yet to run.
        if (Interlocked.Exchange(ref _disposing, 1) == 1) { return; }
        try
        {
            await OnDisposeManagedResourcesAsync().ConfigureAwait(false);
        }
        catch (Exception managedException)
        {
            try
            {
                Dispose(false);
            }
            catch (Exception unmanagedException)
            {
                throw new AggregateException(managedException, unmanagedException);
            }
            throw;
        }
        Dispose(false);
        GC.SuppressFinalize(this);
    }
}
