using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Text;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Text;
public class ByteOrderMarkTest : Test
{
    public static IEnumerable<object[]> GetKnownByteOrderMarks()
    {
        yield return new object[] { Encoding.UTF8.GetPreamble(), Encoding.UTF8.CodePage, Encoding.UTF8.GetPreamble() };
        yield return new object[] { new UTF32Encoding(true, true).GetPreamble(), Encoding.GetEncoding("UTF-32BE").CodePage, new UTF32Encoding(true, true).GetPreamble() };
        yield return new object[] { Encoding.UTF32.GetPreamble(), Encoding.UTF32.CodePage, Encoding.UTF32.GetPreamble() };
        yield return new object[] { Encoding.BigEndianUnicode.GetPreamble(), Encoding.BigEndianUnicode.CodePage, Encoding.BigEndianUnicode.GetPreamble() };
        yield return new object[] { Encoding.Unicode.GetPreamble(), Encoding.Unicode.CodePage, Encoding.Unicode.GetPreamble() };
    }

    public static IEnumerable<object[]> GetUnknownByteOrderMarks()
    {
        yield return new object[] { Array.Empty<byte>() };
        yield return new object[] { new byte[] { 0xEF, 0xBB } };
        yield return new object[] { new byte[] { 0x00, 0x00, 0xFE } };
        yield return new object[] { new byte[] { 0x01 } };
        yield return new object[] { new byte[] { 0xAA, 0xBB, 0xCC, 0xDD } };
    }

    public static IEnumerable<object[]> GetEncodingsThatDoNotEmitPreamble()
    {
        foreach (var throwOnInvalidBytes in new[] { false, true })
        {
            yield return new object[] { new UTF8Encoding(false, throwOnInvalidBytes), new byte[] { 0xEF, 0xBB, 0xBF } };
            yield return new object[] { new UnicodeEncoding(false, false, throwOnInvalidBytes), new byte[] { 0xFF, 0xFE } };
            yield return new object[] { new UnicodeEncoding(true, false, throwOnInvalidBytes), new byte[] { 0xFE, 0xFF } };
            yield return new object[] { new UTF32Encoding(false, false, throwOnInvalidBytes), new byte[] { 0xFF, 0xFE, 0x00, 0x00 } };
            yield return new object[] { new UTF32Encoding(true, false, throwOnInvalidBytes), new byte[] { 0x00, 0x00, 0xFE, 0xFF } };
        }
    }

    public static IEnumerable<object[]> GetInputWithoutPreambleOfEncoding()
    {
        yield return new object[] { new byte[] { 0xFF, 0xFE, 0x41, 0x00 }, new UTF8Encoding(false, true) };
        yield return new object[] { new byte[] { 0xEF, 0xBB, 0xBF, 0x41 }, new UnicodeEncoding(false, false) };
        yield return new object[] { new byte[] { 0xFE, 0xFF, 0x00, 0x41 }, new UnicodeEncoding(false, false) };
        yield return new object[] { new byte[] { 0xFF, 0xFE, 0x41, 0x00 }, new UnicodeEncoding(true, false) };
        yield return new object[] { new byte[] { 0xFF, 0xFE, 0x41, 0x00 }, new UTF32Encoding(false, false) };
        yield return new object[] { new byte[] { 0xEF, 0xBB, 0xBF, 0x41 }, Encoding.ASCII };
        yield return new object[] { new byte[] { 0xEF, 0xBB, 0xBF, 0x41 }, Encoding.GetEncoding("ISO-8859-1") };
        yield return new object[] { new byte[] { 0xEF, 0xBB, 0xBE, 0x41 }, new UTF8Encoding(false, true) };
        yield return new object[] { new byte[] { 0xEF, 0xBB }, new UTF8Encoding(false, true) };
        yield return new object[] { new byte[] { 0x41, 0xEF, 0xBB, 0xBF }, new UTF8Encoding(false, true) };
        yield return new object[] { Array.Empty<byte>(), new UTF8Encoding(false, true) };
    }

    [Theory]
    [MemberData(nameof(GetKnownByteOrderMarks))]
    public void Decode_ShouldReturnEncoding_WhenByteOrderMarkIsKnown(byte[] bytes, int expectedCodePage, byte[] expectedPreamble)
    {
        var result = ByteOrderMark.Decode(bytes);

        Assert.Equal(expectedCodePage, result.CodePage);
        Assert.Equal(expectedPreamble, result.GetPreamble());
    }

    [Theory]
    [MemberData(nameof(GetUnknownByteOrderMarks))]
    public void Decode_ShouldThrowArgumentException_WhenByteOrderMarkIsUnknown(byte[] bytes)
    {
        Assert.Throws<ArgumentException>(() => ByteOrderMark.Decode(bytes));
    }

    [Fact]
    public void Decode_ShouldThrowArgumentNullException_WhenBytesIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => ByteOrderMark.Decode(null));
    }

    [Fact]
    public void DetectEncodingOrDefault_ShouldReturnDetectedEncoding_WhenByteArrayContainsPreamble()
    {
        var result = ByteOrderMark.DetectEncodingOrDefault(Encoding.UTF8.GetPreamble(), Encoding.Unicode);

        Assert.Equal(Encoding.UTF8.CodePage, result.CodePage);
    }

    [Fact]
    public void DetectEncodingOrDefault_ShouldReturnFallbackEncoding_WhenByteArrayDoesNotContainPreamble()
    {
        var fallback = Encoding.BigEndianUnicode;

        var result = ByteOrderMark.DetectEncodingOrDefault(new byte[] { 0x01, 0x02, 0x03 }, fallback);

        Assert.Same(fallback, result);
    }

    [Fact]
    public void DetectEncodingOrDefault_ShouldReturnDefaultEncoding_WhenByteArrayDoesNotContainPreambleAndFallbackIsNull()
    {
        var result = ByteOrderMark.DetectEncodingOrDefault(new byte[] { 0x01, 0x02, 0x03 }, null);

        Assert.Same(EncodingOptions.DefaultEncoding, result);
    }

    [Fact]
    public void DetectEncodingOrDefault_ShouldReturnDetectedEncoding_WhenStreamContainsPreamble()
    {
        using var stream = new MemoryStream(Encoding.Unicode.GetPreamble());

        var result = ByteOrderMark.DetectEncodingOrDefault(stream, Encoding.UTF8);

        Assert.Equal(Encoding.Unicode.CodePage, result.CodePage);
    }

    [Fact]
    public void DetectEncodingOrDefault_ShouldReturnFallbackEncoding_WhenStreamDoesNotContainPreamble()
    {
        var fallback = Encoding.UTF8;
        using var stream = new MemoryStream(new byte[] { 0x01, 0x02, 0x03, 0x04 });

        var result = ByteOrderMark.DetectEncodingOrDefault(stream, fallback);

        Assert.Same(fallback, result);
    }

    [Fact]
    public void TryDetectEncoding_ShouldReturnTrueAndEncoding_WhenByteArrayContainsPreamble()
    {
        var result = ByteOrderMark.TryDetectEncoding(Encoding.BigEndianUnicode.GetPreamble(), out var encoding);

        Assert.True(result);
        Assert.NotNull(encoding);
        Assert.Equal(Encoding.BigEndianUnicode.CodePage, encoding.CodePage);
    }

    [Fact]
    public void TryDetectEncoding_ShouldReturnFalseAndNull_WhenByteArrayDoesNotContainPreamble()
    {
        var result = ByteOrderMark.TryDetectEncoding(new byte[] { 0x01 }, out var encoding);

        Assert.False(result);
        Assert.Null(encoding);
    }

    [Fact]
    public void TryDetectEncoding_ShouldReturnFalseAndNull_WhenStreamIsNull()
    {
        var result = ByteOrderMark.TryDetectEncoding((Stream)null, out var encoding);

        Assert.False(result);
        Assert.Null(encoding);
    }

    [Fact]
    public void TryDetectEncoding_ShouldReturnFalseAndNull_WhenStreamCannotSeek()
    {
        using var stream = new NonSeekableMemoryStream(Encoding.UTF8.GetPreamble());

        var result = ByteOrderMark.TryDetectEncoding(stream, out var encoding);

        Assert.False(result);
        Assert.Null(encoding);
    }

    [Fact]
    public void TryDetectEncoding_ShouldPreserveStreamPosition_WhenStreamCanSeek()
    {
        var bytes = CreateByteArrayWithPreamble(Encoding.UTF8, 0x41, 0x42, 0x43);
        using var stream = new MemoryStream(bytes);
        stream.Position = 2;

        var result = ByteOrderMark.TryDetectEncoding(stream, out var encoding);

        Assert.True(result);
        Assert.NotNull(encoding);
        Assert.Equal(Encoding.UTF8.CodePage, encoding.CodePage);
        Assert.Equal(2, stream.Position);
    }

    [Fact]
    public void Remove_ShouldThrowArgumentNullException_WhenStreamIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => ByteOrderMark.Remove((Stream)null, Encoding.UTF8));
    }

    [Fact]
    public void Remove_ShouldThrowArgumentNullException_WhenStreamEncodingIsNull()
    {
        using var stream = new MemoryStream();

        Assert.Throws<ArgumentNullException>(() => ByteOrderMark.Remove(stream, null));
    }

    [Fact]
    public void Remove_ShouldReturnMemoryStreamWithoutPreamble_AndDisposeInputByDefault()
    {
        var source = new MemoryStream(CreateByteArrayWithPreamble(Encoding.UTF8, 0x41, 0x42, 0x43));

        using var result = ByteOrderMark.Remove(source, Encoding.UTF8);

        Assert.IsType<MemoryStream>(result);
        Assert.Equal(0, result.Position);
        Assert.Equal(new byte[] { 0x41, 0x42, 0x43 }, ReadAllBytes(result));
        Assert.Throws<ObjectDisposedException>(() => source.ReadByte());
    }

    [Fact]
    public void Remove_ShouldLeaveInputOpen_WhenConfiguredToDoSo()
    {
        using var source = new MemoryStream(CreateByteArrayWithPreamble(Encoding.UTF8, 0x41, 0x42));

        using var result = ByteOrderMark.Remove(source, Encoding.UTF8, o => o.LeaveOpen = true);

        Assert.Equal(new byte[] { 0x41, 0x42 }, ReadAllBytes(result));
        Assert.True(source.CanRead);
        source.Position = 0;
        Assert.Equal(0xEF, source.ReadByte());
    }

    [Fact]
    public void Remove_ShouldThrowArgumentNullException_WhenBytesIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => ByteOrderMark.Remove((byte[])null, Encoding.UTF8));
    }

    [Fact]
    public void Remove_ShouldThrowArgumentNullException_WhenByteArrayEncodingIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => ByteOrderMark.Remove(new byte[] { 0x01 }, null));
    }

    [Fact]
    public void Remove_ShouldReturnSameReference_WhenByteArrayLengthIsLessThanTwo()
    {
        var bytes = new byte[] { 0xEF };

        var result = ByteOrderMark.Remove(bytes, Encoding.UTF8);

        Assert.Same(bytes, result);
    }

    [Fact]
    public void Remove_ShouldReturnSameReference_WhenEncodingHasNoPreamble()
    {
        var bytes = new byte[] { 0x41, 0x42, 0x43 };
        var encoding = new UTF8Encoding(false);

        var result = ByteOrderMark.Remove(bytes, encoding);

        Assert.Same(bytes, result);
    }

    [Fact]
    public void Remove_ShouldReturnSameReference_WhenByteArrayIsShorterThanPreamble()
    {
        var bytes = new byte[] { 0xEF, 0xBB };

        var result = ByteOrderMark.Remove(bytes, Encoding.UTF8);

        Assert.Same(bytes, result);
    }

    [Fact]
    public void Remove_ShouldReturnSameReference_WhenByteArrayDoesNotStartWithExactPreamble()
    {
        var bytes = new byte[] { 0xBB, 0xEF, 0xBF, 0x41 };

        var result = ByteOrderMark.Remove(bytes, Encoding.UTF8);

        Assert.Same(bytes, result);
    }

    [Fact]
    public void Remove_ShouldStripPreamble_WhenByteArrayStartsWithExactPreamble()
    {
        var bytes = CreateByteArrayWithPreamble(Encoding.UTF8, 0x41, 0x42, 0x43);

        var result = ByteOrderMark.Remove(bytes, Encoding.UTF8);

        Assert.Equal(new byte[] { 0x41, 0x42, 0x43 }, result);
    }

    [Theory]
    [MemberData(nameof(GetEncodingsThatDoNotEmitPreamble))]
    public void Remove_ShouldStripPreamble_WhenEncodingIsConfiguredToNotEmitPreamble(Encoding encoding, byte[] preamble)
    {
        var expected = encoding.GetBytes("ABC");
        var bytes = preamble.Concat(expected).ToArray();

        Assert.Empty(encoding.GetPreamble());
        Assert.Equal(expected, ByteOrderMark.Remove(bytes, encoding));
        Assert.Empty(ByteOrderMark.Remove(preamble, encoding));
        using (var result = ByteOrderMark.Remove(new MemoryStream(bytes), encoding))
        {
            Assert.Equal(expected, ReadAllBytes(result));
        }
    }

    [Theory]
    [MemberData(nameof(GetInputWithoutPreambleOfEncoding))]
    public void Remove_ShouldReturnSameReference_WhenInputDoesNotStartWithPreambleOfEncoding(byte[] bytes, Encoding encoding)
    {
        var expected = bytes.ToArray();

        var result = ByteOrderMark.Remove(bytes, encoding);

        Assert.Same(bytes, result);
        Assert.Equal(expected, result);
        using (var stream = ByteOrderMark.Remove(new MemoryStream(bytes), encoding))
        {
            Assert.Equal(expected, ReadAllBytes(stream));
        }
    }

    [Fact]
    public void Remove_ShouldOnlyStripPreamble_WhenContentAlsoStartsWithByteOrderMark()
    {
        var bytes = new byte[] { 0xEF, 0xBB, 0xBF, 0xEF, 0xBB, 0xBF, 0x41 };

        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF, 0x41 }, ByteOrderMark.Remove(bytes, Encoding.UTF8));
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF, 0x41 }, ByteOrderMark.Remove(bytes, new UTF8Encoding(false)));
    }

    [Fact]
    public void Remove_ShouldNotMistakeUtf16ForUtf32_WhenContentStartsWithNullCharacter()
    {
        var bytes = new byte[] { 0xFF, 0xFE, 0x00, 0x00, 0x41, 0x00 };

        Assert.Equal(new byte[] { 0x00, 0x00, 0x41, 0x00 }, ByteOrderMark.Remove(bytes, Encoding.Unicode));
        Assert.Equal(new byte[] { 0x00, 0x00, 0x41, 0x00 }, ByteOrderMark.Remove(bytes, new UnicodeEncoding(false, false)));
        Assert.Equal(new byte[] { 0x41, 0x00 }, ByteOrderMark.Remove(bytes, new UTF32Encoding(false, false)));
    }

    [Fact]
    public void Remove_ShouldNotAlterMalformedContent()
    {
        var bytes = new byte[] { 0xEF, 0xBB, 0xBF, 0x41, 0xC3, 0x28, 0xFF };

        Assert.Equal(new byte[] { 0x41, 0xC3, 0x28, 0xFF }, ByteOrderMark.Remove(bytes, new UTF8Encoding(false, true)));
    }

    [Theory]
    [MemberData(nameof(GetUnknownByteOrderMarks))]
    public void TryDetectEncoding_ShouldNotRelyOnExceptions_WhenByteOrderMarkIsAbsent(byte[] bytes)
    {
        using (var stream = new MemoryStream(bytes))
        {
            var exceptions = CountExceptions(() =>
            {
                Assert.False(ByteOrderMark.TryDetectEncoding(bytes, out var fromBytes));
                Assert.False(ByteOrderMark.TryDetectEncoding(stream, out var fromStream));
                Assert.False(ByteOrderMark.TryDetectEncoding((byte[])null, out var fromNull));
                Assert.Null(fromBytes);
                Assert.Null(fromStream);
                Assert.Null(fromNull);
                Assert.Same(Encoding.ASCII, ByteOrderMark.DetectEncodingOrDefault(bytes, Encoding.ASCII));
                Assert.Same(Encoding.ASCII, ByteOrderMark.DetectEncodingOrDefault(stream, Encoding.ASCII));
            });

            Assert.Equal(0, exceptions);
        }
    }

    [Theory]
    [MemberData(nameof(GetKnownByteOrderMarks))]
    public void TryDetectEncoding_ShouldDetectEncoding_WhenStreamReturnsFewerBytesThanRequested(byte[] bytes, int expectedCodePage, byte[] expectedPreamble)
    {
        using (var stream = new OneByteAtATimeStream(bytes.Concat(new byte[] { 0x41, 0x00, 0x00, 0x00 }).ToArray()))
        {
            stream.Position = 1;

            Assert.True(ByteOrderMark.TryDetectEncoding(stream, out var result));
            Assert.Equal(expectedCodePage, result.CodePage);
            Assert.Equal(expectedPreamble, result.GetPreamble());
            Assert.Equal(1, stream.Position);
        }
    }

    [Theory]
    [InlineData(new byte[0], 0)]
    [InlineData(new byte[] { 0xEF }, 0)]
    [InlineData(new byte[] { 0xEF, 0xBB }, 0)]
    [InlineData(new byte[] { 0xEF, 0xBB, 0xBE, 0x41 }, 0)]
    [InlineData(new byte[] { 0xEF, 0xBB, 0xBF }, 65001)]
    [InlineData(new byte[] { 0x41, 0xEF, 0xBB, 0xBF }, 0)]
    [InlineData(new byte[] { 0xFF }, 0)]
    [InlineData(new byte[] { 0xFF, 0xFE }, 1200)]
    [InlineData(new byte[] { 0xFF, 0xFE, 0x00 }, 1200)]
    [InlineData(new byte[] { 0xFF, 0xFE, 0x41, 0x00 }, 1200)]
    [InlineData(new byte[] { 0xFF, 0xFE, 0x00, 0x41 }, 1200)]
    [InlineData(new byte[] { 0xFF, 0xFE, 0x00, 0x00 }, 12000)]
    [InlineData(new byte[] { 0xFE }, 0)]
    [InlineData(new byte[] { 0xFE, 0xFF }, 1201)]
    [InlineData(new byte[] { 0xFE, 0xFF, 0x00, 0x00 }, 1201)]
    [InlineData(new byte[] { 0x00, 0x00 }, 0)]
    [InlineData(new byte[] { 0x00, 0x00, 0xFE }, 0)]
    [InlineData(new byte[] { 0x00, 0x00, 0xFE, 0xFF }, 12001)]
    public void TryDetectEncoding_ShouldInspectBeginningAndPreservePosition_RegardlessOfPosition(byte[] bytes, int expectedCodePage)
    {
        Assert.Equal(expectedCodePage != 0, ByteOrderMark.TryDetectEncoding(bytes, out var fromBytes));
        Assert.Equal(expectedCodePage, fromBytes?.CodePage ?? 0);

        foreach (var stream in new MemoryStream[] { new MemoryStream(bytes), new OneByteAtATimeStream(bytes) })
        {
            using (stream)
            {
                for (var position = 0; position <= bytes.Length + 1; position++) // from the beginning, to the end and beyond
                {
                    stream.Position = position;

                    Assert.Equal(expectedCodePage != 0, ByteOrderMark.TryDetectEncoding(stream, out var fromStream));
                    Assert.Equal(expectedCodePage, fromStream?.CodePage ?? 0);
                    Assert.Equal(position, stream.Position);
                }
            }
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(5)]
    public void TryDetectEncoding_ShouldRestorePosition_WhenReadingFails(int position)
    {
        using (var stream = new OneByteAtATimeStream(new byte[] { 0xEF, 0xBB, 0xBF, 0x41, 0x42 }, failAtPosition: 2))
        {
            stream.Position = position;

            var exception = Assert.Throws<IOException>(() => ByteOrderMark.TryDetectEncoding(stream, out _));

            Assert.Equal("Read failed.", exception.Message);
            Assert.Equal(position, stream.Position);
        }
    }

    [Fact]
    public void TryDetectEncoding_ShouldNotConsumeContent_WhenStreamCannotSeek()
    {
        var bytes = new byte[] { 0xEF, 0xBB, 0xBF, 0x41 };
        using (var stream = new NonSeekableMemoryStream(bytes))
        {
            Assert.False(ByteOrderMark.TryDetectEncoding(stream, out _));
            Assert.Equal(bytes, ReadAllBytes(stream));
        }
    }

    private static int CountExceptions(Action method)
    {
        var count = 0;
        var threadId = Environment.CurrentManagedThreadId; // other tests may run at the same time
        EventHandler<FirstChanceExceptionEventArgs> handler = (sender, args) =>
        {
            if (Environment.CurrentManagedThreadId == threadId) { count++; }
        };
        AppDomain.CurrentDomain.FirstChanceException += handler;
        try
        {
            method();
        }
        finally
        {
            AppDomain.CurrentDomain.FirstChanceException -= handler;
        }
        return count;
    }

    private static byte[] CreateByteArrayWithPreamble(Encoding encoding, params byte[] content)
    {
        var preamble = encoding.GetPreamble();
        var bytes = new byte[preamble.Length + content.Length];
        Array.Copy(preamble, 0, bytes, 0, preamble.Length);
        Array.Copy(content, 0, bytes, preamble.Length, content.Length);
        return bytes;
    }

    private static byte[] ReadAllBytes(Stream stream)
    {
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    private sealed class NonSeekableMemoryStream : MemoryStream
    {
        public NonSeekableMemoryStream(byte[] buffer) : base(buffer)
        {
        }

        public override bool CanSeek => false;
    }

    private sealed class OneByteAtATimeStream : MemoryStream
    {
        private readonly int? _failAtPosition;

        public OneByteAtATimeStream(byte[] buffer, int? failAtPosition = null) : base(buffer)
        {
            _failAtPosition = failAtPosition;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (Position == _failAtPosition) { throw new IOException("Read failed."); }
            return base.Read(buffer, offset, Math.Min(count, 1));
        }
    }
}
