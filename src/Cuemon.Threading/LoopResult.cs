using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Cuemon.Threading;
internal sealed class LoopResult<TResult>
{
#if NET10_0_OR_GREATER
    private readonly System.Threading.Lock _lock = new();
#else
    private readonly object _lock = new();
#endif
    private readonly List<TResult> _result = new List<TResult>();

    public void Set(int index, TResult result)
    {
        lock (_lock)
        {
            while (_result.Count <= index) { _result.Add(default); }
            _result[index] = result;
        }
    }

    public IReadOnlyCollection<TResult> ToReadOnlyCollection()
    {
        return new ReadOnlyCollection<TResult>(_result);
    }
}
