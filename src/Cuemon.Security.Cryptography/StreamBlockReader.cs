using System;
using System.IO;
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
    private readonly bool _canSeek;
    private readonly long _initialPosition;
    private int _bytesUsed;

    internal StreamBlockReader(Stream input)
    {
        if (!input.CanRead) { throw input.CanWrite ? new NotSupportedException("Stream does not support reading.") : new ObjectDisposedException(null, "Cannot access a closed Stream."); } // same as Stream.CopyTo; not every closed stream fails when read
        _input = input;
        _canSeek = input.CanSeek;
        var blockSize = MaximumBlockSize;
        if (_canSeek)
        {
            _initialPosition = input.Position;
            blockSize = GetBlockSize(input);
        }
#if NET10_0_OR_GREATER
        Block = ArrayPool<byte>.Shared.Rent(blockSize);
#else
        Block = new byte[blockSize];
#endif
        if (_canSeek) { input.Position = 0; } // last, as nobody restores the position when a constructor fails
    }

    private static int GetBlockSize(Stream input)
    {
        try
        {
            return (int)Math.Max(MinimumBlockSize, Math.Min(MaximumBlockSize, input.Length + 1)); // room for one more byte; a block that is not full is known to be the last
        }
        catch (Exception e) when (e is NotSupportedException || e is NotImplementedException) // the length only saves memory for small streams; any other exception says something about the state of the stream
        {
            return MaximumBlockSize;
        }
    }

    internal byte[] Block { get; }

    internal int Count { get; private set; }

    internal bool IsLastBlock => Count < Block.Length;

    internal void Read()
    {
        var bytesUsed = _bytesUsed;
        _bytesUsed = Block.Length; // a read that fails could leave content anywhere in the block
        Count = 0;
        int bytesRead;
        while (IsLastBlock && (bytesRead = _input.Read(Block, Count, Block.Length - Count)) > 0) { Count += bytesRead; }
        _bytesUsed = Math.Max(bytesUsed, Count);
    }

    internal void RestorePosition()
    {
        if (_canSeek) { _input.Position = _initialPosition; }
    }

    internal void TryRestorePosition()
    {
        try
        {
            RestorePosition();
        }
        catch (Exception)
        {
            // the caller is about to rethrow the exception that explains what went wrong; do not replace it
        }
    }

    public void Dispose()
    {
        Array.Clear(Block, 0, _bytesUsed); // the content could be sensitive
#if NET10_0_OR_GREATER
        ArrayPool<byte>.Shared.Return(Block);
#endif
    }
}
