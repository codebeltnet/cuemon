using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
#if NET10_0_OR_GREATER
using System.Buffers;
#endif

namespace Cuemon.Security.Cryptography;
/// <summary>
/// Reads a <see cref="Stream"/> one block at a time into the same buffer, hence memory consumption does not depend on the length of the stream.
/// </summary>
/// <remarks>A <see cref="Stream"/> that supports seeking is read from the beginning.</remarks>
internal sealed class StreamBlockReader : IDisposable
{
    private const int MinimumBlockSize = 4096;
    private const int MaximumBlockSize = 81920;
    private readonly Stream _input;
    private readonly long _initialPosition;
    private int _bytesUsed;

    internal StreamBlockReader(Stream input)
    {
        _input = input;
        var blockSize = MaximumBlockSize;
        if (input.CanSeek)
        {
            _initialPosition = input.Position;
            input.Position = 0;
            blockSize = (int)Math.Max(MinimumBlockSize, Math.Min(MaximumBlockSize, input.Length + 1)); // room for one more byte; a block that is not full is known to be the last
        }
#if NET10_0_OR_GREATER
        Block = ArrayPool<byte>.Shared.Rent(blockSize);
#else
        Block = new byte[blockSize];
#endif
    }

    internal byte[] Block { get; }

    internal int Count { get; private set; }

    internal bool IsLastBlock => Count < Block.Length;

    internal void Read()
    {
        Count = 0;
        int bytesRead;
        while (IsLastBlock && (bytesRead = _input.Read(Block, Count, Block.Length - Count)) > 0) { Advance(bytesRead); }
    }

    internal async Task ReadAsync(CancellationToken cancellationToken)
    {
        Count = 0;
        int bytesRead;
#if NET10_0_OR_GREATER
        while (IsLastBlock && (bytesRead = await _input.ReadAsync(Block.AsMemory(Count), cancellationToken).ConfigureAwait(false)) > 0) { Advance(bytesRead); }
#else
        while (IsLastBlock && (bytesRead = await _input.ReadAsync(Block, Count, Block.Length - Count, cancellationToken).ConfigureAwait(false)) > 0) { Advance(bytesRead); }
#endif
    }

    private void Advance(int bytesRead)
    {
        Count += bytesRead;
        _bytesUsed = Math.Max(_bytesUsed, Count);
    }

    internal void RestorePosition()
    {
        if (_input.CanSeek) { _input.Position = _initialPosition; }
    }

    public void Dispose()
    {
        Array.Clear(Block, 0, _bytesUsed); // the content could be sensitive
#if NET10_0_OR_GREATER
        ArrayPool<byte>.Shared.Return(Block);
#endif
    }
}
