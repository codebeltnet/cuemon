using System;
using System.Security.Cryptography;
using System.Text;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;

namespace Cuemon.Security.Cryptography;
/// <summary>
/// Compares the complete call, i.e., from input to hexadecimal representation, with the one-shot methods of the platform.
/// </summary>
[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByParams, BenchmarkLogicalGroupRule.ByCategory)]
public class UnkeyedHashFactoryBenchmark
{
    private readonly byte[] _secret = Encoding.UTF8.GetBytes("a-secret-that-is-only-used-here!");
    private readonly Hash _sha256 = UnkeyedHashFactory.CreateCryptoSha256();
    private byte[] _bytes;
    private string _text;

    [Params(0, 32, 1024, 65536)]
    public int Size { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _text = new string('a', Size);
        _bytes = Encoding.UTF8.GetBytes(_text);
        Verify(Sha256_Platform(), Sha256_Cuemon(), Sha256Text_Platform(), Sha256Text_Cuemon(), Convert.ToHexStringLower(Sha256Reused_Platform()), Sha256Reused_Cuemon().ToHexadecimalString());
        Verify(Sha512_Platform(), Sha512_Cuemon());
        Verify(HmacSha256_Platform(), HmacSha256_Cuemon());
    }

    [BenchmarkCategory("SHA-256 bytes")]
    [Benchmark(Baseline = true, Description = "SHA256.HashData - bytes")]
    public string Sha256_Platform()
    {
        return Convert.ToHexStringLower(SHA256.HashData(_bytes));
    }

    [BenchmarkCategory("SHA-256 bytes")]
    [Benchmark(Description = "UnkeyedHashFactory SHA-256 - bytes")]
    public string Sha256_Cuemon()
    {
        return UnkeyedHashFactory.CreateCryptoSha256().ComputeHash(_bytes).ToHexadecimalString();
    }

    [BenchmarkCategory("SHA-256 digest only")]
    [Benchmark(Baseline = true, Description = "SHA256.HashData - digest only")]
    public byte[] Sha256Reused_Platform()
    {
        return SHA256.HashData(_bytes);
    }

    [BenchmarkCategory("SHA-256 digest only")]
    [Benchmark(Description = "Reused SHA-256 instance - digest only")]
    public HashResult Sha256Reused_Cuemon()
    {
        return _sha256.ComputeHash(_bytes);
    }

    [BenchmarkCategory("SHA-256 text")]
    [Benchmark(Baseline = true, Description = "SHA256.HashData - text")]
    public string Sha256Text_Platform()
    {
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(_text)));
    }

    [BenchmarkCategory("SHA-256 text")]
    [Benchmark(Description = "UnkeyedHashFactory SHA-256 - text")]
    public string Sha256Text_Cuemon()
    {
        return UnkeyedHashFactory.CreateCryptoSha256().ComputeHash(_text).ToHexadecimalString();
    }

    [BenchmarkCategory("SHA-512 bytes")]
    [Benchmark(Baseline = true, Description = "SHA512.HashData - bytes")]
    public string Sha512_Platform()
    {
        return Convert.ToHexStringLower(SHA512.HashData(_bytes));
    }

    [BenchmarkCategory("SHA-512 bytes")]
    [Benchmark(Description = "UnkeyedHashFactory SHA-512 - bytes")]
    public string Sha512_Cuemon()
    {
        return UnkeyedHashFactory.CreateCryptoSha512().ComputeHash(_bytes).ToHexadecimalString();
    }

    [BenchmarkCategory("HMAC-SHA-256 bytes")]
    [Benchmark(Baseline = true, Description = "HMACSHA256.HashData - bytes")]
    public string HmacSha256_Platform()
    {
        return Convert.ToHexStringLower(HMACSHA256.HashData(_secret, _bytes));
    }

    [BenchmarkCategory("HMAC-SHA-256 bytes")]
    [Benchmark(Description = "KeyedHashFactory HMAC-SHA-256 - bytes")]
    public string HmacSha256_Cuemon()
    {
        return KeyedHashFactory.CreateHmacCryptoSha256(_secret).ComputeHash(_bytes).ToHexadecimalString();
    }

    private static void Verify(string expected, params string[] values)
    {
        foreach (var actual in values)
        {
            if (!expected.Equals(actual, StringComparison.Ordinal)) { throw new InvalidOperationException($"Expected {expected}, but got {actual}."); }
        }
    }
}
