using System;
using System.Threading;

namespace Cuemon.Threading.Assets;
/// <summary>
/// Records how many workers are running at the same time.
/// </summary>
internal sealed class ConcurrencyGauge
{
    private readonly object _lock = new object();

    public int Active { get; private set; }

    public int Maximum { get; private set; }

    public int Total { get; private set; }

    public IDisposable Enter()
    {
        lock (_lock)
        {
            Active++;
            Total++;
            Maximum = Math.Max(Maximum, Active);
        }
        return new Exit(this);
    }

    private sealed class Exit : IDisposable
    {
        private ConcurrencyGauge _gauge;

        public Exit(ConcurrencyGauge gauge)
        {
            _gauge = gauge;
        }

        public void Dispose()
        {
            var gauge = Interlocked.Exchange(ref _gauge, null);
            if (gauge == null) { return; }
            lock (gauge._lock) { gauge.Active--; }
        }
    }
}
