using System;
using System.Collections.Generic;

namespace Cuemon.Threading;
internal sealed class ActionForEachSynchronousLoop<TSource> : ForEachSynchronousLoop<TSource>
{
    public ActionForEachSynchronousLoop(IEnumerable<TSource> source, Action<AsyncTaskFactoryOptions> setup) : base(source, setup)
    {
        WhileCondition = () => true; // ends with an empty partition, hence elements added by workers of the last partition are included; with PartitionerLifetime.Transient, the source is enumerated once more for this
    }

    protected override void FillWorkQueueWorkerFactory<TWorker>(MutableTupleFactory<TWorker> worker, long sorter)
    {
        if (worker is ActionFactory<TWorker> wf) { wf.ExecuteMethod(); }
    }
}
