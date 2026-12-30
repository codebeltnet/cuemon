using System;
using System.IO;
using System.Linq;

namespace Cuemon.Assets;
/// <summary>
/// A read-only stream of predictable content that does not occupy memory, regardless of its length.
/// </summary>
public class GeneratedStream : Stream
{
    private readonly long _length;
    private readonly int _maximumBytesPerRead;
    private long _position;

    public GeneratedStream(long length, bool canSeek = true, int maximumBytesPerRead = int.MaxValue)
    {
        _length = length;
        _maximumBytesPerRead = maximumBytesPerRead;
        CanSeek = canSeek;
    }

    public static byte[] GetContent(int length)
    {
        return Enumerable.Range(0, length).Select(i => ValueAt(i)).ToArray();
    }

    private static byte ValueAt(long position)
    {
        return (byte)(position ^ (position >> 8) ^ (position >> 16));
    }

    /// <summary>
    /// Invoked before every read with the number of reads so far, including the current.
    /// </summary>
    public Action<int> OnRead { get; set; }

    /// <summary>
    /// Invoked before every change of the position.
    /// </summary>
    public Action<long> OnSeek { get; set; }

    /// <summary>
    /// Invoked before the length is reported.
    /// </summary>
    public Action OnLength { get; set; }

    /// <summary>
    /// The buffer that was specified by the most recent read.
    /// </summary>
    public byte[] Buffer { get; private set; }

    public int Reads { get; private set; }

    public bool IsDisposed { get; private set; }

    public override bool CanRead => !IsDisposed;

    public override bool CanSeek { get; }

    public override bool CanWrite => false;

    public override long Length
    {
        get
        {
            if (!CanSeek) { throw new NotSupportedException(); }
            OnLength?.Invoke();
            return _length;
        }
    }

    public override long Position
    {
        get => CanSeek ? _position : throw new NotSupportedException();
        set => Seek(value, SeekOrigin.Begin);
    }

    /// <summary>
    /// Consumes the specified number of bytes; also works for a stream that cannot seek.
    /// </summary>
    public GeneratedStream Skip(int count)
    {
        _position += count;
        return this;
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        if (IsDisposed) { throw new ObjectDisposedException(nameof(GeneratedStream)); }
        Buffer = buffer;
        Reads++;
        OnRead?.Invoke(Reads);
        var bytesRead = (int)Math.Min(Math.Min(count, _maximumBytesPerRead), _length - _position);
        for (var i = 0; i < bytesRead; i++) { buffer[offset + i] = ValueAt(_position + i); }
        _position += bytesRead;
        return bytesRead;
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        if (!CanSeek) { throw new NotSupportedException(); }
        var position = origin == SeekOrigin.Begin ? offset : origin == SeekOrigin.End ? _length + offset : _position + offset;
        OnSeek?.Invoke(position);
        _position = position;
        return _position;
    }

    public override void Flush()
    {
    }

    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    protected override void Dispose(bool disposing)
    {
        IsDisposed = true;
        base.Dispose(disposing);
    }
}
