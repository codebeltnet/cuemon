using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Codebelt.Extensions.Xunit;
using Cuemon.Assets;
using Xunit;

namespace Cuemon.Security.Cryptography;
public class KeyedHashFactoryTest : Test
{
    public KeyedHashFactoryTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void CreateHmacCryptoMd5_ShouldBeValidHashResult()
    {
        var h = KeyedHashFactory.CreateHmacCryptoMd5(Decorator.Enclose("unittest").ToByteArray());
        Assert.Equal("d0ee1decd115feac4608976f28e19e10", h.ComputeHash(Alphanumeric.LettersAndNumbers).ToHexadecimalString());
        Assert.Equal("34bdd10e5c71eb6860294d19f2db8233", h.ComputeHash(Alphanumeric.Numbers).ToHexadecimalString());
        Assert.Equal("70adffcc026ac757db66de1bbb005e04", h.ComputeHash("what-a-feeling-#-¤-%-!-cover-from-dj-bobo-128379539285784289529893278278173981247983251311").ToHexadecimalString());
    }

    [Fact]
    public void CreateHmacCryptoSha1_ShouldBeValidHashResult()
    {
        var h = KeyedHashFactory.CreateHmacCryptoSha1(Decorator.Enclose("unittest").ToByteArray());
        Assert.Equal("0c7d9d4461c66d2d6eafef7211689abd20b28b39", h.ComputeHash(Alphanumeric.LettersAndNumbers).ToHexadecimalString());
        Assert.Equal("62ea258e7e4d0522fe5e2b06e1ab600051c542c4", h.ComputeHash(Alphanumeric.Numbers).ToHexadecimalString());
        Assert.Equal("bae9d2e09c9b5f65f9a7a3c5a55748b180ee65c1", h.ComputeHash("what-a-feeling-#-¤-%-!-cover-from-dj-bobo-128379539285784289529893278278173981247983251311").ToHexadecimalString());
    }

    [Fact]
    public void CreateHmacCryptoSha256_ShouldBeValidHashResult()
    {
        var h = KeyedHashFactory.CreateHmacCryptoSha256(Decorator.Enclose("unittest").ToByteArray());
        Assert.Equal("c06272f221bcbfc6783c059e85d7ecdb412e80f2c2b704c27885d64d984d95e3", h.ComputeHash(Alphanumeric.LettersAndNumbers).ToHexadecimalString());
        Assert.Equal("1fd4ff25f71fa49435bc6996bbbaeeb9abe2f47ed3256b8a9f44b8eea49a23b5", h.ComputeHash(Alphanumeric.Numbers).ToHexadecimalString());
        Assert.Equal("38367544d02183414967e4669cd298ca6d644db6c6bfa903afae497c6ab300fa", h.ComputeHash("what-a-feeling-#-¤-%-!-cover-from-dj-bobo-128379539285784289529893278278173981247983251311").ToHexadecimalString());
    }

    [Fact]
    public void CreateHmacCryptoSha384_ShouldBeValidHashResult()
    {
        var h = KeyedHashFactory.CreateHmacCryptoSha384(Decorator.Enclose("unittest").ToByteArray());
        Assert.Equal("87d90ce62441fd39f81d327fb4d3a9902d80a0d8312a961fdfc9b1bcf756afd77f0f0596d30a868a3cda1c49abf1a3ee", h.ComputeHash(Alphanumeric.LettersAndNumbers).ToHexadecimalString());
        Assert.Equal("7a90151a628de76431d11cf01200a7213f0dc491f7677aafbcd232e512521ca1ac3771d2b6204fa1ab6b54cf085ba2d3", h.ComputeHash(Alphanumeric.Numbers).ToHexadecimalString());
        Assert.Equal("3b00f1f207819422761a22b918c69a3e16ae0d5268c01ad331311184b6a809b927b324f75d8cb8f1cee0f849382558bd", h.ComputeHash("what-a-feeling-#-¤-%-!-cover-from-dj-bobo-128379539285784289529893278278173981247983251311").ToHexadecimalString());
    }

    [Fact]
    public void CreateHmacCryptoSha512_ShouldBeValidHashResult()
    {
        var h = KeyedHashFactory.CreateHmacCryptoSha512(Decorator.Enclose("unittest").ToByteArray());
        Assert.Equal("db0087dde1ad907c11037243bf700a9f08430899edfc19fe1fadb7d4e6846182fa0100762cf42c64828f1bfe41493275b98f5c0c1a80300656e0d97f9f1d892e", h.ComputeHash(Alphanumeric.LettersAndNumbers).ToHexadecimalString());
        Assert.Equal("7b674e1138c2ee91828fcf5318d356e72a9c9e4e533234181640b0d1728f305db656bb7e57c95e101c0efbed9290454ef0c37f514c8dfb85f003c483bf0f236a", h.ComputeHash(Alphanumeric.Numbers).ToHexadecimalString());
        Assert.Equal("33520bc89652184cf5a17600a78a513db44a0b7eb1fb001525ab0e77c94afcb45b7878b259cd37896ddbbc5dff76d2cbb8f57eaf44c4f4aac77695fe8fe28992", h.ComputeHash("what-a-feeling-#-¤-%-!-cover-from-dj-bobo-128379539285784289529893278278173981247983251311").ToHexadecimalString());
    }

    public static IEnumerable<object[]> GetAlgorithms()
    {
        return Enum.GetValues(typeof(KeyedCryptoAlgorithm)).Cast<KeyedCryptoAlgorithm>().Select(algorithm => new object[] { algorithm });
    }

    [Theory]
    [MemberData(nameof(GetAlgorithms))]
    public void ComputeHash_ShouldMatchPlatformImplementation(KeyedCryptoAlgorithm algorithm)
    {
        foreach (var secretLength in new[] { 1, 63, 64, 65, 127, 128, 129, 200 }) // around the block size of the algorithms
        {
            var secret = GeneratedStream.GetContent(secretLength);
            var sut = KeyedHashFactory.CreateHmacCrypto(secret, algorithm);
            foreach (var length in new[] { 0, 1, 64, 128, 4097, 81921, 200000 })
            {
                var content = GeneratedStream.GetContent(length);
                var expected = ComputePlatformHash(algorithm, secret, content);

                Assert.Equal(expected, sut.ComputeHash(content).GetBytes());
                Assert.Equal(expected, sut.ComputeHash(new MemoryStream(content)).GetBytes());
                Assert.Equal(expected, sut.ComputeHash(new GeneratedStream(length, false, 1000)).GetBytes());
            }
        }
    }

    [Theory]
    [MemberData(nameof(GetAlgorithms))]
    public void ComputeHash_ShouldHashEntireStream_AndRestorePosition_WhenStreamCanSeek(KeyedCryptoAlgorithm algorithm)
    {
        var secret = GeneratedStream.GetContent(20);
        using (var stream = new GeneratedStream(200000).Skip(5))
        {
            Assert.Equal(ComputePlatformHash(algorithm, secret, GeneratedStream.GetContent(200000)), KeyedHashFactory.CreateHmacCrypto(secret, algorithm).ComputeHash(stream).GetBytes());
            Assert.Equal(5, stream.Position);
            Assert.False(stream.IsDisposed);
        }
    }

    [Theory]
    [MemberData(nameof(GetAlgorithms))]
    public void ComputeHash_ShouldThrow_WhenInputIsInvalid(KeyedCryptoAlgorithm algorithm)
    {
        var sut = KeyedHashFactory.CreateHmacCrypto(GeneratedStream.GetContent(20), algorithm);

        Assert.Throws<ArgumentNullException>(() => sut.ComputeHash((byte[])null));
        Assert.Throws<ArgumentNullException>(() => sut.ComputeHash((Stream)null));
        Assert.Throws<ArgumentNullException>(() => KeyedHashFactory.CreateHmacCrypto(null, algorithm));
    }

    [Theory]
    [MemberData(nameof(GetAlgorithms))]
    public void ComputeHash_ShouldBeThreadSafe_WhenInstanceIsShared(KeyedCryptoAlgorithm algorithm)
    {
        var secret = GeneratedStream.GetContent(20);
        var sut = KeyedHashFactory.CreateHmacCrypto(secret, algorithm);
        var expected = Enumerable.Range(0, 64).Select(i => ComputePlatformHash(algorithm, secret, GeneratedStream.GetContent(i * 100))).ToList();

        Parallel.For(0, 640, i =>
        {
            Assert.Equal(expected[i % 64], sut.ComputeHash(GeneratedStream.GetContent(i % 64 * 100)).GetBytes());
            Assert.Equal(expected[i % 64], sut.ComputeHash(new GeneratedStream(i % 64 * 100)).GetBytes());
        });
    }

    [Theory]
    [MemberData(nameof(GetAlgorithms))]
    public void ComputeHash_ShouldUseBoundedMemory_RegardlessOfLength(KeyedCryptoAlgorithm algorithm)
    {
        const int limit = 256 * 1024; // a buffer of 80 KB, or the 128 KB of a pooled array, and some room for the algorithm
        var sut = KeyedHashFactory.CreateHmacCrypto(GeneratedStream.GetContent(20), algorithm);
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
    public void ComputeHash_ShouldHashEntireStream_WhenLengthIsUnavailable(KeyedCryptoAlgorithm algorithm)
    {
        var secret = GeneratedStream.GetContent(20);
        foreach (var length in new[] { 0, 1000, 81920, 200000 })
        {
            var stream = new GeneratedStream(length).Skip(Math.Min(length, 5));
            stream.OnLength = () => throw new NotSupportedException();

            Assert.Equal(ComputePlatformHash(algorithm, secret, GeneratedStream.GetContent(length)), KeyedHashFactory.CreateHmacCrypto(secret, algorithm).ComputeHash(stream).GetBytes());
            Assert.Equal(Math.Min(length, 5), stream.Position);
        }
    }

    [Theory]
    [MemberData(nameof(GetAlgorithms))]
    public void ComputeHash_ShouldRestorePosition_WhenReadingFails(KeyedCryptoAlgorithm algorithm)
    {
        foreach (var failingRead in new[] { 1, 2, 3 })
        {
            var failure = new IOException();
            var stream = new GeneratedStream(200000, true, 70000).Skip(5);
            stream.OnRead = reads =>
            {
                if (reads == failingRead) { throw failure; }
            };

            Assert.Same(failure, Assert.Throws<IOException>(() => KeyedHashFactory.CreateHmacCrypto(GeneratedStream.GetContent(20), algorithm).ComputeHash(stream)));
            Assert.Equal(5, stream.Position);
            Assert.False(stream.IsDisposed);
        }
    }

    [Theory]
    [MemberData(nameof(GetAlgorithms))]
    public void ComputeHash_ShouldPreserveException_WhenPositionCannotBeRestored(KeyedCryptoAlgorithm algorithm)
    {
        var failure = new IOException();
        var stream = new GeneratedStream(200000).Skip(5);
        stream.OnRead = _ => throw failure;
        stream.OnSeek = position =>
        {
            if (position == 5) { throw new NotSupportedException(); }
        };

        Assert.Same(failure, Assert.Throws<IOException>(() => KeyedHashFactory.CreateHmacCrypto(GeneratedStream.GetContent(20), algorithm).ComputeHash(stream)));

        stream.OnRead = null;
        Assert.Throws<NotSupportedException>(() => KeyedHashFactory.CreateHmacCrypto(GeneratedStream.GetContent(20), algorithm).ComputeHash(stream.Skip(5))); // nothing else went wrong
    }

    // An implementation that prepends a salt and relies on the inherited implementation for the rest.
    private sealed class SaltedHmac : KeyedCryptoHash<HMACSHA256>
    {
        public SaltedHmac(byte[] secret) : base(secret, null)
        {
        }

        public override HashResult ComputeHash(byte[] input)
        {
            return base.ComputeHash(new byte[] { 1, 2, 3 }.Concat(input).ToArray());
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    [InlineData(200000)]
    public void ComputeHash_ShouldHonorOverrideOfDerivedClass_WhenInputIsStream(int length)
    {
        var secret = GeneratedStream.GetContent(20);
        var sut = new SaltedHmac(secret);
        var expected = ComputePlatformHash(KeyedCryptoAlgorithm.HmacSha256, secret, new byte[] { 1, 2, 3 }.Concat(GeneratedStream.GetContent(length)).ToArray());

        Assert.Equal(expected, sut.ComputeHash(GeneratedStream.GetContent(length)).GetBytes());
        Assert.Equal(expected, sut.ComputeHash(new GeneratedStream(length)).GetBytes());
        Assert.Equal(expected, sut.ComputeHash(new GeneratedStream(length, false, 1000)).GetBytes());
    }

    public static IEnumerable<object[]> GetAlgorithmsWithoutSecret()
    {
        yield return new object[] { new HmacMessageDigest5(null, null) };
        yield return new object[] { new HmacSecureHashAlgorithm1(null, null) };
        yield return new object[] { new HmacSecureHashAlgorithm256(null, null) };
        yield return new object[] { new HmacSecureHashAlgorithm384(null, null) };
        yield return new object[] { new HmacSecureHashAlgorithm512(null, null) };
    }

    [Theory]
    [MemberData(nameof(GetAlgorithmsWithoutSecret))]
    public void ComputeHash_ShouldThrow_AndRestorePosition_WhenSecretIsNull(Hash sut)
    {
        foreach (var length in new[] { 0, 1000, 200000 })
        {
            var stream = new GeneratedStream(length).Skip(5);

            Assert.Throws<TargetInvocationException>(() => sut.ComputeHash(GeneratedStream.GetContent(length))); // never a hash that is computed from an empty secret
            Assert.Throws<TargetInvocationException>(() => sut.ComputeHash(stream));
            Assert.Equal(5, stream.Position);
        }
    }

    [Fact]
    public void ComputeHash_ShouldUseCurrentContentOfSecret_WhenSecretIsChanged()
    {
        var secret = GeneratedStream.GetContent(20);
        var sut = KeyedHashFactory.CreateHmacCryptoSha256(secret);
        secret[0] = 42;

        foreach (var length in new[] { 1000, 200000 })
        {
            Assert.Equal(ComputePlatformHash(KeyedCryptoAlgorithm.HmacSha256, secret, GeneratedStream.GetContent(length)), sut.ComputeHash(new GeneratedStream(length)).GetBytes());
        }
    }

    private static byte[] ComputePlatformHash(KeyedCryptoAlgorithm algorithm, byte[] secret, byte[] content)
    {
        using (var platform = CreatePlatformAlgorithm(algorithm, secret))
        {
            return platform.ComputeHash(content);
        }
    }

    private static HMAC CreatePlatformAlgorithm(KeyedCryptoAlgorithm algorithm, byte[] secret)
    {
        switch (algorithm)
        {
            case KeyedCryptoAlgorithm.HmacMd5:
                return new HMACMD5(secret);
            case KeyedCryptoAlgorithm.HmacSha1:
                return new HMACSHA1(secret);
            case KeyedCryptoAlgorithm.HmacSha256:
                return new HMACSHA256(secret);
            case KeyedCryptoAlgorithm.HmacSha384:
                return new HMACSHA384(secret);
            case KeyedCryptoAlgorithm.HmacSha512:
                return new HMACSHA512(secret);
            default:
                throw new ArgumentOutOfRangeException(nameof(algorithm), algorithm, null);
        }
    }
}
