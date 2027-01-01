using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Cuemon.AspNetCore.Authentication.Assets;

public sealed class AsyncOnlyStreamState
{
    public bool SyncReadCalled { get; set; }
    public bool AsyncReadCalled { get; set; }
}

public sealed class NonSeekableAsyncOnlyStream : Stream
{
    private readonly Stream _inner;
    private readonly AsyncOnlyStreamState _state;
    private readonly Func<int, Exception> _failOnAsyncRead;
    private int _asyncReadCount;

    public NonSeekableAsyncOnlyStream(Stream inner, AsyncOnlyStreamState state = null, Func<int, Exception> failOnAsyncRead = null)
    {
        _inner = inner;
        _state = state;
        _failOnAsyncRead = failOnAsyncRead;
    }

    public override bool CanRead => _inner.CanRead;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override void Flush() => throw new NotSupportedException();

    public override int Read(byte[] buffer, int offset, int count)
    {
        if (_state != null) { _state.SyncReadCalled = true; }
        throw new InvalidOperationException("Synchronous operations are disallowed. Call ReadAsync or set AllowSynchronousIO to true instead.");
    }

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        if (_state != null) { _state.AsyncReadCalled = true; }
        var readIndex = ++_asyncReadCount;
        var failure = _failOnAsyncRead?.Invoke(readIndex);
        if (failure != null) { return Task.FromException<int>(failure); }
        return _inner.ReadAsync(buffer, offset, count, cancellationToken);
    }

    public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (_state != null) { _state.AsyncReadCalled = true; }
        var readIndex = ++_asyncReadCount;
        var failure = _failOnAsyncRead?.Invoke(readIndex);
        if (failure != null) { return ValueTask.FromException<int>(failure); }
        return _inner.ReadAsync(buffer, cancellationToken);
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
