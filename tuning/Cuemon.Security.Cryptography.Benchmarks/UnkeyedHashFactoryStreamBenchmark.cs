using System;
using System.Buffers;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;

namespace Cuemon.Security.Cryptography;
/// <summary>
/// Compares the hashing of a stream with the equivalent of the platform. The file resides in the cache of the operating system, hence it represents the cost of processing rather than the speed of a disk.
/// </summary>
[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByParams, BenchmarkLogicalGroupRule.ByCategory)]
public class UnkeyedHashFactoryStreamBenchmark
{
    private MemoryStream _stream;
    private string _path;

    [Params(1024, 1048576, 16777216)]
    public int Size { get; set; }

    [GlobalSetup]
    public async Task Setup()
    {
        var bytes = new byte[Size];
        new Random(42).NextBytes(bytes);
        _stream = new MemoryStream(bytes);
        _path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        await File.WriteAllBytesAsync(_path, bytes);

        var expected = new HashResult(SHA256.HashData(bytes));
        foreach (var actual in new[] { Stream_Platform(), Stream_Cuemon(), await StreamAsync_Platform(), await StreamAsync_Cuemon(), File_Platform(), File_PlatformWithSameBlockSize(), File_Cuemon() })
        {
            if (!expected.FixedTimeEquals(new HashResult(actual))) { throw new InvalidOperationException($"Expected {expected}, but got {new HashResult(actual)}."); }
        }
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        File.Delete(_path);
    }

    [BenchmarkCategory("Memory")]
    [Benchmark(Baseline = true, Description = "SHA256.HashData - memory")]
    public byte[] Stream_Platform()
    {
        _stream.Position = 0;
        return SHA256.HashData(_stream);
    }

    [BenchmarkCategory("Memory")]
    [Benchmark(Description = "UnkeyedHashFactory - memory")]
    public byte[] Stream_Cuemon()
    {
        return UnkeyedHashFactory.CreateCryptoSha256().ComputeHash(_stream).GetBytes();
    }

    [BenchmarkCategory("Memory, asynchronous")]
    [Benchmark(Baseline = true, Description = "SHA256.HashDataAsync - memory")]
    public async Task<byte[]> StreamAsync_Platform()
    {
        _stream.Position = 0;
        return await SHA256.HashDataAsync(_stream).ConfigureAwait(false);
    }

    [BenchmarkCategory("Memory, asynchronous")]
    [Benchmark(Description = "UnkeyedHashFactory, asynchronous - memory")]
    public async Task<byte[]> StreamAsync_Cuemon()
    {
        return (await UnkeyedHashFactory.CreateCryptoSha256().ComputeHashAsync(_stream).ConfigureAwait(false)).GetBytes();
    }

    [BenchmarkCategory("File")]
    [Benchmark(Baseline = true, Description = "SHA256.HashData - file")]
    public byte[] File_Platform()
    {
        using (var file = File.OpenRead(_path))
        {
            return SHA256.HashData(file);
        }
    }

    [BenchmarkCategory("File")]
    [Benchmark(Description = "IncrementalHash, same block size - file")]
    public byte[] File_PlatformWithSameBlockSize() // SHA256.HashData reads 4 KB at a time; this tells the effect of the block size from the one of the implementation
    {
        using (var file = File.OpenRead(_path))
        {
            using (var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            {
                var block = ArrayPool<byte>.Shared.Rent(81920); // the pool provides 128 KB, as it does for UnkeyedHashFactory
                int bytesRead;
                while ((bytesRead = file.Read(block, 0, block.Length)) > 0) { hash.AppendData(block, 0, bytesRead); }
                ArrayPool<byte>.Shared.Return(block, true);
                return hash.GetHashAndReset();
            }
        }
    }

    [BenchmarkCategory("File")]
    [Benchmark(Description = "UnkeyedHashFactory - file")]
    public byte[] File_Cuemon()
    {
        using (var file = File.OpenRead(_path))
        {
            return UnkeyedHashFactory.CreateCryptoSha256().ComputeHash(file).GetBytes();
        }
    }
}
