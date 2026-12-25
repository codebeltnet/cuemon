using System;
using System.IO;
using System.Linq;
using System.Text;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;

namespace Cuemon.Text;
/// <summary>
/// Detects the byte order mark of a stream and removes the one of a byte array.
/// </summary>
[MemoryDiagnoser]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByParams, BenchmarkLogicalGroupRule.ByCategory)]
public class ByteOrderMarkBenchmark
{
    private byte[] _bytes;
    private MemoryStream _stream;

    [Params("None", "UTF-8", "UTF-16")]
    public string Preamble { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var content = Encoding.ASCII.GetBytes(new string('a', 1024));
        var encoding = Preamble == "None" ? null : Encoding.GetEncoding(Preamble);
        _bytes = encoding == null ? content : encoding.GetPreamble().Concat(content).ToArray();
        _stream = new MemoryStream(_bytes);

        var expected = encoding?.CodePage ?? Encoding.ASCII.CodePage;
        foreach (var actual in new[] { DetectStream_StreamReader(), DetectStream() })
        {
            if (actual.CodePage != expected) { throw new InvalidOperationException($"Expected {expected}, but got {actual.CodePage}."); }
        }
        if (!Remove_Equivalent().SequenceEqual(encoding is UTF8Encoding ? content : _bytes) || !Remove().SequenceEqual(Remove_Equivalent())) { throw new InvalidOperationException("Only the preamble of UTF-8 must be removed."); }
    }

    [BenchmarkCategory("Detect stream")]
    [Benchmark(Baseline = true, Description = "StreamReader - detect stream")]
    public Encoding DetectStream_StreamReader()
    {
        _stream.Position = 0;
        using (var reader = new StreamReader(_stream, Encoding.ASCII, true, 128, true))
        {
            reader.Peek();
            return reader.CurrentEncoding;
        }
    }

    [BenchmarkCategory("Detect stream")]
    [Benchmark(Description = "ByteOrderMark - detect stream")]
    public Encoding DetectStream()
    {
        return ByteOrderMark.DetectEncodingOrDefault(_stream, Encoding.ASCII);
    }

    [BenchmarkCategory("Remove")]
    [Benchmark(Baseline = true, Description = "Encoding.Preamble - remove")]
    public byte[] Remove_Equivalent()
    {
        var preamble = Encoding.UTF8.Preamble;
        return _bytes.AsSpan().StartsWith(preamble) ? _bytes.AsSpan(preamble.Length).ToArray() : _bytes;
    }

    [BenchmarkCategory("Remove")]
    [Benchmark(Description = "ByteOrderMark - remove")]
    public byte[] Remove()
    {
        return ByteOrderMark.Remove(_bytes, Encoding.UTF8);
    }
}
