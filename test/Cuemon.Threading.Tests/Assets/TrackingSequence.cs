using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;

namespace Cuemon.Threading.Assets;
/// <summary>
/// A forward-only sequence that can be enumerated once and records how it was consumed.
/// </summary>
internal sealed class TrackingSequence : IEnumerable<int>
{
    private readonly int _count;
    private readonly Exception _failure;
    private int _enumerations;
    private int _readers;

    public TrackingSequence(int count, Exception failure = null)
    {
        _count = count;
        _failure = failure;
    }

    public int Reads { get; private set; }

    public int Disposals { get; private set; }

    public bool WasReadConcurrently { get; private set; }

    public IEnumerator<int> GetEnumerator()
    {
        if (Interlocked.Increment(ref _enumerations) > 1) { throw new InvalidOperationException("The sequence can only be enumerated once."); }
        return new Enumerator(this);
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    private sealed class Enumerator : IEnumerator<int>
    {
        private readonly TrackingSequence _sequence;

        public Enumerator(TrackingSequence sequence)
        {
            _sequence = sequence;
        }

        public int Current { get; private set; }

        object IEnumerator.Current => Current;

        public bool MoveNext()
        {
            if (Interlocked.Increment(ref _sequence._readers) > 1) { _sequence.WasReadConcurrently = true; }
            try
            {
                if (_sequence.Reads == _sequence._count)
                {
                    if (_sequence._failure != null) { throw _sequence._failure; }
                    return false;
                }
                Current = _sequence.Reads++;
                return true;
            }
            finally
            {
                Interlocked.Decrement(ref _sequence._readers);
            }
        }

        public void Reset()
        {
            throw new NotSupportedException();
        }

        public void Dispose()
        {
            _sequence.Disposals++;
        }
    }
}
