using System;
using System.Linq;
using System.Text;
using BenchmarkDotNet.Attributes;

namespace Cuemon.Text;
/// <summary>
/// Detects the encoding of a byte array; the equivalent compares with the preambles that are exposed by the encodings of the platform.
/// </summary>
/// <remarks>A single detection is close to the cost of calling a method that does nothing. Hence many different inputs are processed per call, in an order that the processor cannot predict, and the sum of the results is verified, so that the work cannot be optimized away.</remarks>
[MemoryDiagnoser]
public class ByteOrderMarkDetectionBenchmark
{
    private const int Count = 4096;
    private static readonly Encoding[] Encodings = { new UTF32Encoding(false, true), new UTF32Encoding(true, true), Encoding.UTF8, Encoding.Unicode, Encoding.BigEndianUnicode }; // UTF-32 takes precedence as its little endian preamble begins with the one of UTF-16
    private byte[][] _inputs;
    private long _expected;

    [Params("None", "Few", "Mixed")]
    public string Preambles { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(42);
        _inputs = new byte[Count][];
        _expected = 0;
        for (var i = 0; i < Count; i++)
        {
            var encoding = Next(random);
            var content = Enumerable.Range(0, 32 + random.Next(64)).Select(_ => (byte)random.Next(0x20, 0x7F));
            _inputs[i] = encoding == null ? content.ToArray() : encoding.GetPreamble().Concat(content).ToArray();
            _expected += (encoding ?? Encoding.ASCII).CodePage;
        }
        VerifyResult(Detect_Equivalent());
        VerifyResult(Detect());
    }

    [Benchmark(Baseline = true, OperationsPerInvoke = Count, Description = "Encoding.Preamble - detect")]
    public long Detect_Equivalent()
    {
        var sum = 0L;
        foreach (var input in _inputs) { sum += DetectEncodingOrDefault(input).CodePage; }
        return VerifyResult(sum);
    }

    [Benchmark(OperationsPerInvoke = Count, Description = "ByteOrderMark - detect")]
    public long Detect()
    {
        var sum = 0L;
        foreach (var input in _inputs) { sum += ByteOrderMark.DetectEncodingOrDefault(input, Encoding.ASCII).CodePage; }
        return VerifyResult(sum);
    }

    private static Encoding DetectEncodingOrDefault(byte[] input)
    {
        foreach (var encoding in Encodings)
        {
            if (input.AsSpan().StartsWith(encoding.Preamble)) { return encoding; }
        }
        return Encoding.ASCII;
    }

    private Encoding Next(Random random)
    {
        if (Preambles == "None") { return null; }
        if (Preambles == "Few") { return random.Next(16) == 0 ? Encoding.UTF8 : null; }
        return Encodings.Append(null).ElementAt(random.Next(Encodings.Length + 1));
    }

    private long VerifyResult(long actual)
    {
        if (actual != _expected) { throw new InvalidOperationException($"Expected {_expected}, but got {actual}."); }
        return actual;
    }
}
