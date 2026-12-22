using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Cuemon.Threading.Assets;
/// <summary>
/// Executes the same workload with any member of the parallel loop family.
/// </summary>
internal static class LoopRunner
{
    public static IEnumerable<LoopVariant> Variants => Enum.GetValues(typeof(LoopVariant)).Cast<LoopVariant>();

    public static bool IsAsynchronous(LoopVariant variant)
    {
        return variant >= LoopVariant.ForAsync;
    }

    public static bool HasSource(LoopVariant variant)
    {
        return variant != LoopVariant.For && variant != LoopVariant.ForResult && variant != LoopVariant.ForAsync && variant != LoopVariant.ForResultAsync;
    }

    /// <returns>The result of the loop, or <c>null</c> when <paramref name="variant"/> does not produce a result.</returns>
    public static Task<IReadOnlyCollection<int>> RunAsync(LoopVariant variant, int count, Func<int, CancellationToken, Task<int>> worker, Action<AsyncWorkloadOptions> setup)
    {
        return RunAsync(variant, count, Enumerable.Range(0, count).Where(_ => true), worker, setup);
    }

    /// <returns>The result of the loop, or <c>null</c> when <paramref name="variant"/> does not produce a result.</returns>
    public static Task<IReadOnlyCollection<int>> RunAsync(LoopVariant variant, IEnumerable<int> source, Func<int, CancellationToken, Task<int>> worker, Action<AsyncWorkloadOptions> setup)
    {
        return RunAsync(variant, 0, source, worker, setup);
    }

    private static async Task<IReadOnlyCollection<int>> RunAsync(LoopVariant variant, int count, IEnumerable<int> source, Func<int, CancellationToken, Task<int>> worker, Action<AsyncWorkloadOptions> setup)
    {
        int SyncWorker(int i) => worker(i, CancellationToken.None).GetAwaiter().GetResult();
        void SyncSetup(AsyncTaskFactoryOptions options) => setup(options);
        switch (variant)
        {
            case LoopVariant.For:
                ParallelFactory.For(0, count, i => { SyncWorker(i); }, SyncSetup);
                return null;
            case LoopVariant.ForResult:
                return ParallelFactory.ForResult(0, count, i => SyncWorker(i), SyncSetup);
            case LoopVariant.ForEach:
                ParallelFactory.ForEach(source, i => { SyncWorker(i); }, SyncSetup);
                return null;
            case LoopVariant.ForEachResult:
                return ParallelFactory.ForEachResult(source, i => SyncWorker(i), SyncSetup);
            case LoopVariant.ForAsync:
                await ParallelFactory.ForAsync(0, count, (i, ct) => worker(i, ct), setup).ConfigureAwait(false);
                return null;
            case LoopVariant.ForResultAsync:
                return await ParallelFactory.ForResultAsync(0, count, worker, setup).ConfigureAwait(false);
            case LoopVariant.ForEachAsync:
                await ParallelFactory.ForEachAsync(source, (i, ct) => worker(i, ct), setup).ConfigureAwait(false);
                return null;
            case LoopVariant.ForEachResultAsync:
                return await ParallelFactory.ForEachResultAsync(source, worker, setup).ConfigureAwait(false);
        }

        using (var reader = source.GetEnumerator())
        {
            switch (variant)
            {
                case LoopVariant.While:
                    AdvancedParallelFactory.While(reader, reader.MoveNext, r => r.Current, i => { SyncWorker(i); }, SyncSetup);
                    return null;
                case LoopVariant.WhileResult:
                    return AdvancedParallelFactory.WhileResult(reader, reader.MoveNext, r => r.Current, i => SyncWorker(i), SyncSetup);
                case LoopVariant.WhileAsync:
                    await AdvancedParallelFactory.WhileAsync(reader, () => Task.FromResult(reader.MoveNext()), r => r.Current, (i, ct) => worker(i, ct), setup).ConfigureAwait(false);
                    return null;
                case LoopVariant.WhileResultAsync:
                    return await AdvancedParallelFactory.WhileResultAsync(reader, () => Task.FromResult(reader.MoveNext()), r => r.Current, worker, setup).ConfigureAwait(false);
                default:
                    throw new ArgumentOutOfRangeException(nameof(variant), variant, null);
            }
        }
    }
}
