using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit;
using Cuemon.Assets;
using Xunit;

namespace Cuemon.Security.Cryptography;
public class UnkeyedHashFactoryTest : Test
{
    public UnkeyedHashFactoryTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void CreateCryptoSha512256_ShouldBeValidHashResult()
    {
        var h = UnkeyedHashFactory.CreateCryptoSha512Slash256();
        Assert.Equal("cdf1cc0effe26ecc0c13758f7b4a48e000615df241284185c39eb05d355bb9c8", h.ComputeHash(Alphanumeric.LettersAndNumbers).ToHexadecimalString());
        Assert.Equal("d48b2aa4a50d1c3e324a1a762d3b2165244661ef80e004dd3669a77e02c489d8", h.ComputeHash(Alphanumeric.Numbers).ToHexadecimalString());
        Assert.Equal("e41c9660b04714cdf7249f0fd6e6c5556f54a7e04d299958b69a877e0fada2fb", h.ComputeHash(Guid.Empty.ToByteArray()).ToHexadecimalString());
        Assert.Equal("0ac561fac838104e3f2e4ad107b4bee3e938bf15f2b15f009ccccd61a913f017", h.ComputeHash("hello world").ToHexadecimalString());
    }

    [Fact]
    public void CreateCryptoSha512_ShouldBeValidHashResult()
    {
        var h = UnkeyedHashFactory.CreateCryptoSha512();
        Assert.Equal("1e07be23c26a86ea37ea810c8ec7809352515a970e9253c26f536cfc7a9996c45c8370583e0a78fa4a90041d71a4ceab7423f19c71b9d5a3e01249f0bebd5894", h.ComputeHash(Alphanumeric.LettersAndNumbers).ToHexadecimalString());
        Assert.Equal("bb96c2fc40d2d54617d6f276febe571f623a8dadf0b734855299b0e107fda32cf6b69f2da32b36445d73690b93cbd0f7bfc20e0f7f28553d2a4428f23b716e90", h.ComputeHash(Alphanumeric.Numbers).ToHexadecimalString());
        Assert.Equal("0b6cbac838dfe7f47ea1bd0df00ec282fdf45510c92161072ccfb84035390c4da743d9c3b954eaa1b0f86fc9861b23cc6c8667ab232c11c686432ebb5c8c3f27", h.ComputeHash(Guid.Empty.ToByteArray()).ToHexadecimalString());
    }

    [Fact]
    public void CreateCryptoSha384_ShouldBeValidHashResult()
    {
        var h = UnkeyedHashFactory.CreateCryptoSha384();
        Assert.Equal("1761336e3f7cbfe51deb137f026f89e01a448e3b1fafa64039c1464ee8732f11a5341a6f41e0c202294736ed64db1a84", h.ComputeHash(Alphanumeric.LettersAndNumbers).ToHexadecimalString());
        Assert.Equal("90ae531f24e48697904a4d0286f354c50a350ebb6c2b9efcb22f71c96ceaeffc11c6095e9ca0df0ec30bf685dcf2e5e5", h.ComputeHash(Alphanumeric.Numbers).ToHexadecimalString());
        Assert.Equal("d3b3f28933c5c91daa6a355aef5e09252e9c78baf751db717a2fde4b88e962a55e740acd869a3057b6020ad68e650a5f", h.ComputeHash(DayOfWeek.Friday).ToHexadecimalString());
    }

    [Fact]
    public void CreateCryptoSha256_ShouldBeValidHashResult()
    {
        var h = UnkeyedHashFactory.CreateCryptoSha256();
        Assert.Equal("db4bfcbd4da0cd85a60c3c37d3fbd8805c77f15fc6b1fdfe614ee0a7c8fdb4c0", h.ComputeHash(Alphanumeric.LettersAndNumbers).ToHexadecimalString());
        Assert.Equal("db4bfcbd4da0cd85a60c3c37d3fbd8805c77f15fc6b1fdfe614ee0a7c8fdb4c0", h.ComputeHash(Decorator.Enclose(Alphanumeric.LettersAndNumbers).ToStream()).ToHexadecimalString());
        Assert.Equal("84d89877f0d4041efb6bf91a16f0248f2fd573e6af05c19f96bedb9f882f7882", h.ComputeHash(Alphanumeric.Numbers).ToHexadecimalString());
#if NET10_0_OR_GREATER
        Assert.Equal("53ab3a50f51855beeae9721ab68656312c7f105b9b34bbfa97875dbfda72dbc6", h.ComputeHash(DateTime.UnixEpoch).ToHexadecimalString());
#endif
        Assert.Equal("1f1a24c833be74a0f4f99007aa70a51e2456e41f745a5628721ea2b8e1c07641", h.ComputeHash(213, "fdfsfsf", 9999).ToHexadecimalString());
    }

    [Fact]
    public void CreateCryptoSha1_ShouldBeValidHashResult()
    {
        var h = UnkeyedHashFactory.CreateCryptoSha1();
        Assert.Equal("761c457bf73b14d27e9e9265c46f4b4dda11f940", h.ComputeHash(Alphanumeric.LettersAndNumbers).ToHexadecimalString());
        Assert.Equal("761c457bf73b14d27e9e9265c46f4b4dda11f940", h.ComputeHash(Decorator.Enclose(Alphanumeric.LettersAndNumbers).ToStream()).ToHexadecimalString());
        Assert.Equal("87acec17cd9dcd20a716cc2cf67417b71c8a7016", h.ComputeHash(Alphanumeric.Numbers).ToHexadecimalString());
        Assert.Equal("485bad9954c874513b8ff7b6d5ea459ac65dd075", h.ComputeHash(decimal.MinValue).ToHexadecimalString());
        Assert.Equal("ec9a4348d9ffcb19403f5b90e9eefe4cedcd6ee1", h.ComputeHash(43402934324).ToHexadecimalString());
    }

    [Fact]
    public void CreateCryptoMd5_LittleEndian_ShouldBeValidHashResult()
    {
        var h = UnkeyedHashFactory.CreateCryptoMd5(o => o.ByteOrder = Endianness.LittleEndian);
        Assert.Equal("193112cee1d1a35660f02e95a28bfea2", h.ComputeHash(32131535).ToHexadecimalString());
        Assert.Equal("d174ab98d277d9f5a5611c2c9f419d9f", h.ComputeHash(Alphanumeric.LettersAndNumbers).ToHexadecimalString());
        Assert.Equal("d174ab98d277d9f5a5611c2c9f419d9f", h.ComputeHash(Decorator.Enclose(Alphanumeric.LettersAndNumbers).ToStream()).ToHexadecimalString());
        Assert.Equal("781e5e245d69b566979b86e28d23f2c7", h.ComputeHash(Alphanumeric.Numbers).ToHexadecimalString());
        Assert.Equal("612f309087565745ca61c53fcaf6fa7d", h.ComputeHash(212).ToHexadecimalString());
    }

    [Fact]
    public void CreateCryptoMd5_BigEndian_ShouldBeValidHashResult()
    {
        var h = UnkeyedHashFactory.CreateCryptoMd5(o => o.ByteOrder = Endianness.BigEndian);
        Assert.Equal("d52654efa276b2ab12ca067dccaf953f", h.ComputeHash(32131535).ToHexadecimalString());
        Assert.Equal("d174ab98d277d9f5a5611c2c9f419d9f", h.ComputeHash(Alphanumeric.LettersAndNumbers).ToHexadecimalString());
        Assert.Equal("d174ab98d277d9f5a5611c2c9f419d9f", h.ComputeHash(Decorator.Enclose(Alphanumeric.LettersAndNumbers).ToStream()).ToHexadecimalString());
        Assert.Equal("781e5e245d69b566979b86e28d23f2c7", h.ComputeHash(Alphanumeric.Numbers).ToHexadecimalString());
        Assert.Equal("fb7b8d4f62e2be708ceca1114b439d5d", h.ComputeHash(212).ToHexadecimalString());
    }

    public static IEnumerable<object[]> GetAlgorithms()
    {
        return Enum.GetValues(typeof(UnkeyedCryptoAlgorithm)).Cast<UnkeyedCryptoAlgorithm>().Select(algorithm => new object[] { algorithm });
    }

    [Theory]
    [MemberData(nameof(GetAlgorithms))]
    public void ComputeHash_ShouldMatchPlatformImplementation(UnkeyedCryptoAlgorithm algorithm)
    {
        var sut = UnkeyedHashFactory.CreateCrypto(algorithm);
        foreach (var length in new[] { 0, 1, 55, 56, 63, 64, 65, 111, 112, 127, 128, 129, 4095, 4096, 4097, 81919, 81920, 81921, 300000 }) // around the block size of the algorithms and the size of buffers
        {
            var content = GeneratedStream.GetContent(length);
            var expected = ComputePlatformHash(algorithm, content);

            Assert.Equal(expected, sut.ComputeHash(content).GetBytes());
            Assert.Equal(expected, sut.ComputeHash(new MemoryStream(content)).GetBytes());
            Assert.Equal(expected, sut.ComputeHash(new GeneratedStream(length)).GetBytes());
            Assert.Equal(expected, sut.ComputeHash(new GeneratedStream(length, false, 1000)).GetBytes());
        }
    }

    [Theory]
    [MemberData(nameof(GetAlgorithms))]
    public void ComputeHash_ShouldHashEntireStream_AndRestorePosition_WhenStreamCanSeek(UnkeyedCryptoAlgorithm algorithm)
    {
        using (var stream = new GeneratedStream(200000).Skip(5))
        {
            Assert.Equal(ComputePlatformHash(algorithm, GeneratedStream.GetContent(200000)), UnkeyedHashFactory.CreateCrypto(algorithm).ComputeHash(stream).GetBytes());
            Assert.Equal(5, stream.Position);
            Assert.False(stream.IsDisposed);
        }
    }

    [Theory]
    [MemberData(nameof(GetAlgorithms))]
    public void ComputeHash_ShouldHashRemainder_WhenStreamCannotSeek(UnkeyedCryptoAlgorithm algorithm)
    {
        using (var stream = new GeneratedStream(200000, false).Skip(5))
        {
            Assert.Equal(ComputePlatformHash(algorithm, GeneratedStream.GetContent(200000).Skip(5).ToArray()), UnkeyedHashFactory.CreateCrypto(algorithm).ComputeHash(stream).GetBytes());
            Assert.False(stream.IsDisposed);
        }
    }

    [Theory]
    [MemberData(nameof(GetAlgorithms))]
    public void ComputeHash_ShouldThrow_WhenInputIsInvalid(UnkeyedCryptoAlgorithm algorithm)
    {
        var sut = UnkeyedHashFactory.CreateCrypto(algorithm);
        var disposed = new GeneratedStream(10, false);
        disposed.Dispose();

        Assert.Throws<ArgumentNullException>(() => sut.ComputeHash((byte[])null));
        Assert.Throws<ArgumentNullException>(() => sut.ComputeHash((Stream)null));
        Assert.Throws<ObjectDisposedException>(() => sut.ComputeHash(disposed));
        Assert.Equal(ComputePlatformHash(algorithm, new byte[] { 1 }), sut.ComputeHash(new byte[] { 1 }).GetBytes()); // remains usable
    }

    [Theory]
    [MemberData(nameof(GetAlgorithms))]
    public void ComputeHash_ShouldBeThreadSafe_WhenInstanceIsShared(UnkeyedCryptoAlgorithm algorithm)
    {
        var sut = UnkeyedHashFactory.CreateCrypto(algorithm);
        var expected = Enumerable.Range(0, 64).Select(i => ComputePlatformHash(algorithm, GeneratedStream.GetContent(i * 100))).ToList();

        Parallel.For(0, 640, i =>
        {
            Assert.Equal(expected[i % 64], sut.ComputeHash(GeneratedStream.GetContent(i % 64 * 100)).GetBytes());
            Assert.Equal(expected[i % 64], sut.ComputeHash(new GeneratedStream(i % 64 * 100)).GetBytes());
        });
    }

    [Theory]
    [MemberData(nameof(GetAlgorithms))]
    public void ComputeHash_ShouldUseBoundedMemory_RegardlessOfLength(UnkeyedCryptoAlgorithm algorithm)
    {
        const int limit = 256 * 1024; // a buffer of 80 KB, or the 128 KB of a pooled array, and some room for the algorithm
        var sut = UnkeyedHashFactory.CreateCrypto(algorithm);
        foreach (var canSeek in new[] { true, false })
        {
            sut.ComputeHash(new GeneratedStream(200000, canSeek)); // everything is compiled before measuring
            foreach (var length in new[] { 1024 * 1024, 8 * 1024 * 1024 })
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                sut.ComputeHash(new GeneratedStream(length, canSeek));
                var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

                TestOutput.WriteLine($"{algorithm}, {length} bytes, seekable: {canSeek}, allocated: {allocated} bytes");
                Assert.InRange(allocated, 0, limit);
            }
        }
    }

    [Theory]
    [MemberData(nameof(GetAlgorithms))]
    public void ComputeHash_ShouldUseLessMemoryThanBlockOfLargeStream_WhenStreamIsSmall(UnkeyedCryptoAlgorithm algorithm)
    {
        const int iterations = 32; // evens out the granularity of the counter on .NET Framework
        var sut = UnkeyedHashFactory.CreateCrypto(algorithm);
        sut.ComputeHash(new GeneratedStream(1000)); // everything is compiled before measuring

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < iterations; i++) { sut.ComputeHash(new GeneratedStream(1000)); }
        var allocated = (GC.GetAllocatedBytesForCurrentThread() - before) / iterations;

        TestOutput.WriteLine($"{algorithm}, allocated: {allocated} bytes");
        Assert.InRange(allocated, 0, 16 * 1024);
    }

    [Theory]
    [MemberData(nameof(GetAlgorithms))]
    public void ComputeHash_ShouldHashEntireStream_WhenLengthIsUnavailable(UnkeyedCryptoAlgorithm algorithm)
    {
        foreach (var failure in new Exception[] { new NotSupportedException(), new NotImplementedException() })
        {
            foreach (var length in new[] { 0, 1000, 81920, 200000 })
            {
                var stream = new GeneratedStream(length).Skip(Math.Min(length, 5));
                stream.OnLength = () => throw failure;

                Assert.Equal(ComputePlatformHash(algorithm, GeneratedStream.GetContent(length)), UnkeyedHashFactory.CreateCrypto(algorithm).ComputeHash(stream).GetBytes());
                Assert.Equal(Math.Min(length, 5), stream.Position);
                Assert.False(stream.IsDisposed);
            }
        }
    }

    [Theory]
    [MemberData(nameof(GetAlgorithms))]
    public void ComputeHash_ShouldPreserveException_WhenLengthFails(UnkeyedCryptoAlgorithm algorithm)
    {
        foreach (var failure in new Exception[] { new ObjectDisposedException(nameof(GeneratedStream)), new IOException() }) // says something about the state of the stream, not that the length is unavailable
        {
            var stream = new GeneratedStream(1000).Skip(5);
            stream.OnLength = () => throw failure;

            Assert.Same(failure, Assert.ThrowsAny<Exception>(() => UnkeyedHashFactory.CreateCrypto(algorithm).ComputeHash(stream)));
            Assert.Equal(5, stream.Position);
            Assert.Equal(0, stream.Reads);
        }
    }

    [Theory]
    [MemberData(nameof(GetAlgorithms))]
    public void ComputeHash_ShouldRestorePosition_WhenReadingFails(UnkeyedCryptoAlgorithm algorithm)
    {
        foreach (var failingRead in new[] { 1, 2, 3 })
        {
            var failure = new IOException();
            var stream = new GeneratedStream(200000, true, 70000).Skip(5);
            stream.OnRead = reads =>
            {
                if (reads == failingRead) { throw failure; }
            };

            Assert.Same(failure, Assert.Throws<IOException>(() => UnkeyedHashFactory.CreateCrypto(algorithm).ComputeHash(stream)));
            Assert.Equal(5, stream.Position);
            Assert.False(stream.IsDisposed);
        }
    }

    [Theory]
    [MemberData(nameof(GetAlgorithms))]
    public void ComputeHash_ShouldPreserveException_WhenPositionCannotBeRestored(UnkeyedCryptoAlgorithm algorithm)
    {
        var failure = new IOException();
        var stream = new GeneratedStream(200000).Skip(5);
        stream.OnRead = _ => throw failure;
        stream.OnSeek = position =>
        {
            if (position == 5) { throw new NotSupportedException(); }
        };

        Assert.Same(failure, Assert.Throws<IOException>(() => UnkeyedHashFactory.CreateCrypto(algorithm).ComputeHash(stream)));

        stream.OnRead = null;
        Assert.Throws<NotSupportedException>(() => UnkeyedHashFactory.CreateCrypto(algorithm).ComputeHash(stream.Skip(5))); // nothing else went wrong
    }

    [Theory]
    [MemberData(nameof(GetAlgorithms))]
    public void ComputeHash_ShouldClearBuffer_WhenReadingFails(UnkeyedCryptoAlgorithm algorithm)
    {
        var stream = new GeneratedStream(200000);
        stream.OnRead = _ =>
        {
            stream.Buffer[100] = 42; // a stream may have written to the buffer before it fails
            throw new IOException();
        };

        Assert.Throws<IOException>(() => UnkeyedHashFactory.CreateCrypto(algorithm).ComputeHash(stream));
        Assert.DoesNotContain(stream.Buffer, b => b != 0);
    }

    // Some streams report the end of the content when they are read after being closed.
    private sealed class ClosedStream : MemoryStream
    {
        private readonly bool _canWrite;

        public ClosedStream(bool canWrite)
        {
            _canWrite = canWrite;
        }

        public override bool CanRead => false;

        public override bool CanWrite => _canWrite;
    }

    [Theory]
    [MemberData(nameof(GetAlgorithms))]
    public void ComputeHash_ShouldThrow_WhenStreamCannotBeRead(UnkeyedCryptoAlgorithm algorithm)
    {
        Assert.Throws<ObjectDisposedException>(() => UnkeyedHashFactory.CreateCrypto(algorithm).ComputeHash(new ClosedStream(false)));
        Assert.Throws<NotSupportedException>(() => UnkeyedHashFactory.CreateCrypto(algorithm).ComputeHash(new ClosedStream(true)));
    }

    private static byte[] ComputePlatformHash(UnkeyedCryptoAlgorithm algorithm, byte[] content)
    {
        using (var platform = CreatePlatformAlgorithm(algorithm))
        {
            return platform.ComputeHash(content);
        }
    }

    private static HashAlgorithm CreatePlatformAlgorithm(UnkeyedCryptoAlgorithm algorithm)
    {
        switch (algorithm)
        {
            case UnkeyedCryptoAlgorithm.Md5:
                return MD5.Create();
            case UnkeyedCryptoAlgorithm.Sha1:
                return SHA1.Create();
            case UnkeyedCryptoAlgorithm.Sha256:
                return SHA256.Create();
            case UnkeyedCryptoAlgorithm.Sha384:
                return SHA384.Create();
            case UnkeyedCryptoAlgorithm.Sha512:
                return SHA512.Create();
            case UnkeyedCryptoAlgorithm.Sha512Slash256:
                return new SHA512256(); // not provided by the platform; verified by the test vectors of SHA512256Test
            default:
                throw new ArgumentOutOfRangeException(nameof(algorithm), algorithm, null);
        }
    }
}
