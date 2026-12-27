using System;
using System.IO;
using System.Text;
using Cuemon.IO;

namespace Cuemon.Text;
/// <summary>
/// Provides static helper methods for detecting, decoding, and removing Unicode byte order marks (BOMs).
/// </summary>
public static class ByteOrderMark
{
    /// <summary>
    /// The code page identifier of the UTF-8 encoding (65001).
    /// </summary>
    public const int Utf8CodePage = 65001;

    /// <summary>
    /// The code page identifier of the UTF-16 little endian encoding (1200).
    /// </summary>
    public const int Utf16CodePage = 1200;

    /// <summary>
    /// The code page identifier of the UTF-16 big endian encoding (1201).
    /// </summary>
    public const int Utf16BigEndianCodePage = 1201;

    /// <summary>
    /// The code page identifier of the UTF-32 little endian encoding (12000).
    /// </summary>
    public const int Utf32CodePage = 12000;

    /// <summary>
    /// The code page identifier of the UTF-32 big endian encoding (12001).
    /// </summary>
    public const int Utf32BigEndianCodePage = 12001;

    /// <summary>
    /// Decodes the byte order mark (BOM) in the specified byte array to its corresponding <see cref="Encoding"/>.
    /// </summary>
    /// <param name="bytes">The byte array that contains the BOM to decode.</param>
    /// <returns>The <see cref="Encoding"/> represented by the BOM in <paramref name="bytes"/>.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="bytes"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="bytes"/> does not contain a recognizable byte order mark.
    /// </exception>
    public static Encoding Decode(byte[] bytes)
    {
        Validator.ThrowIfNull(bytes);
        return DecodeOrDefault(bytes, bytes.Length) ?? throw new ArgumentException("Unable to locate and decode BOM.", nameof(bytes));
    }

    private static Encoding DecodeOrDefault(byte[] bytes, int count)
    {
        if (BomIsUtf8(bytes, count)) { return Encoding.UTF8; }
        if (BomIsUtf32BigEndian(bytes, count)) { return Encoding.GetEncoding(Utf32BigEndianCodePage); }
        if (BomIsUtf32(bytes, count)) { return Encoding.UTF32; } // must precede UTF-16, whose BOM is the first half of this one
        if (BomIsUtf16BigEndian(bytes, count)) { return Encoding.BigEndianUnicode; }
        if (BomIsUtf16(bytes, count)) { return Encoding.Unicode; }
        return null;
    }

    private static bool BomIsUtf8(byte[] bytes, int count)
    {
        return count >= 3 &&
               bytes[0] == 0xEF &&
               bytes[1] == 0xBB &&
               bytes[2] == 0xBF;
    }

    private static bool BomIsUtf32BigEndian(byte[] bytes, int count)
    {
        return count >= 4 &&
               bytes[0] == 0x00 &&
               bytes[1] == 0x00 &&
               bytes[2] == 0xFE &&
               bytes[3] == 0xFF;
    }

    private static bool BomIsUtf32(byte[] bytes, int count)
    {
        return count >= 4 &&
               bytes[0] == 0xFF &&
               bytes[1] == 0xFE &&
               bytes[2] == 0x00 &&
               bytes[3] == 0x00;
    }

    private static bool BomIsUtf16BigEndian(byte[] bytes, int count)
    {
        return count >= 2 &&
               bytes[0] == 0xFE &&
               bytes[1] == 0xFF;
    }

    private static bool BomIsUtf16(byte[] bytes, int count)
    {
        return count >= 2 &&
               bytes[0] == 0xFF &&
               bytes[1] == 0xFE;
    }

    /// <summary>
    /// Detects the encoding of the specified byte array, or returns a fallback encoding if detection fails.
    /// </summary>
    /// <param name="input">The byte array to inspect.</param>
    /// <param name="fallbackEncoding">The encoding to return when detection fails.</param>
    /// <returns>
    /// The detected encoding of <paramref name="input"/>, or <paramref name="fallbackEncoding"/> if detection fails.
    /// If <paramref name="fallbackEncoding"/> is <see langword="null"/>, <see cref="EncodingOptions.DefaultEncoding"/> is returned.
    /// </returns>
    public static Encoding DetectEncodingOrDefault(byte[] input, Encoding fallbackEncoding)
    {
        if (TryDetectEncoding(input, out var result))
        {
            return result;
        }
        return fallbackEncoding ?? EncodingOptions.DefaultEncoding;
    }

    /// <summary>
    /// Detects the encoding of the specified stream, or returns a fallback encoding if detection fails.
    /// </summary>
    /// <param name="value">The stream to inspect.</param>
    /// <param name="fallbackEncoding">The encoding to return when detection fails.</param>
    /// <returns>
    /// The detected encoding of <paramref name="value"/>, or <paramref name="fallbackEncoding"/> if detection fails.
    /// </returns>
    public static Encoding DetectEncodingOrDefault(Stream value, Encoding fallbackEncoding)
    {
        if (TryDetectEncoding(value, out var result))
        {
            return result;
        }
        return fallbackEncoding;
    }

    /// <summary>
    /// Tries to detect the encoding represented by the byte order mark in the specified byte array.
    /// </summary>
    /// <param name="input">The byte array to inspect.</param>
    /// <param name="result">
    /// When this method returns, contains the detected <see cref="Encoding"/> if detection succeeds;
    /// otherwise, <see langword="null"/>.
    /// </param>
    /// <returns><see langword="true"/> if an encoding was detected; otherwise, <see langword="false"/>.</returns>
    public static bool TryDetectEncoding(byte[] input, out Encoding result)
    {
        result = input == null ? null : DecodeOrDefault(input, input.Length);
        return result != null;
    }

    /// <summary>
    /// Tries to detect the encoding represented by the byte order mark in the specified stream.
    /// </summary>
    /// <param name="value">The stream to inspect.</param>
    /// <param name="result">
    /// When this method returns, contains the detected <see cref="Encoding"/> if detection succeeds;
    /// otherwise, <see langword="null"/>.
    /// </param>
    /// <returns><see langword="true"/> if an encoding was detected; otherwise, <see langword="false"/>.</returns>
    /// <remarks>
    /// This method reads up to the first four bytes of <paramref name="value"/>, counted from the beginning of the stream, and restores
    /// the original stream position before returning, including when reading fails. The stream must support seeking; otherwise, nothing is
    /// read and <see langword="false"/> is returned.
    /// </remarks>
    public static bool TryDetectEncoding(Stream value, out Encoding result)
    {
        if (value == null || !value.CanSeek)
        {
            result = null;
            return false;
        }

        var bytes = new byte[4];
        var bytesRead = 0;
        var startingPosition = value.Position;
        value.Position = 0;
        try
        {
            int read;
            while (bytesRead < bytes.Length && (read = value.Read(bytes, bytesRead, bytes.Length - bytesRead)) > 0) { bytesRead += read; } // a stream may return less than requested
        }
        finally
        {
            value.Seek(startingPosition, SeekOrigin.Begin); // reset to original position, also when reading fails
        }

        result = DecodeOrDefault(bytes, bytesRead);
        return result != null;
    }

    /// <summary>
    /// Removes the preamble, if present, from the specified stream.
    /// </summary>
    /// <param name="value">The stream to process.</param>
    /// <param name="encoding">The encoding used to determine which preamble to remove.</param>
    /// <param name="setup">The delegate that configures disposable behavior.</param>
    /// <returns>A stream whose content does not include the detected preamble.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="value"/> or <paramref name="encoding"/> is <see langword="null"/>.
    /// </exception>
    /// <remarks>
    /// The preamble is removed regardless of whether <paramref name="encoding"/> is configured to emit one, e.g., <c>new UTF8Encoding(false, true)</c>.
    /// Only the preamble of <paramref name="encoding"/> is removed; a byte order mark that belongs to another encoding is preserved.
    /// </remarks>
    public static Stream Remove(Stream value, Encoding encoding, Action<DisposableOptions> setup = null)
    {
        Validator.ThrowIfNull(value);
        Validator.ThrowIfNull(encoding);

        var option = Patterns.Configure(setup);
        var bytes = Decorator.Enclose(value).InvokeToByteArray(leaveOpen: option.LeaveOpen);
        var preambleLength = GetPreambleLength(bytes, encoding);
        return Patterns.SafeInvoke(() => new MemoryStream(bytes.Length - preambleLength), ms =>
        {
            ms.Write(bytes, preambleLength, bytes.Length - preambleLength);
            ms.Position = 0;
            return ms;
        });
    }

    /// <summary>
    /// Removes the preamble, if present, from the specified byte array.
    /// </summary>
    /// <param name="bytes">The byte array to process.</param>
    /// <param name="encoding">The encoding used to determine which preamble to remove.</param>
    /// <returns>A byte array whose content does not include the detected preamble.</returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="bytes"/> or <paramref name="encoding"/> is <see langword="null"/>.
    /// </exception>
    /// <remarks>
    /// The preamble is removed regardless of whether <paramref name="encoding"/> is configured to emit one, e.g., <c>new UTF8Encoding(false, true)</c>.
    /// Only the preamble of <paramref name="encoding"/> is removed; a byte order mark that belongs to another encoding is preserved.
    /// </remarks>
    public static byte[] Remove(byte[] bytes, Encoding encoding)
    {
        Validator.ThrowIfNull(bytes);
        Validator.ThrowIfNull(encoding);
        var preambleLength = GetPreambleLength(bytes, encoding);
        if (preambleLength == 0) { return bytes; }
        var bytesWithNoPreamble = new byte[bytes.Length - preambleLength];
        Array.Copy(bytes, preambleLength, bytesWithNoPreamble, 0, bytesWithNoPreamble.Length);
        return bytesWithNoPreamble;
    }

    private static int GetPreambleLength(byte[] bytes, Encoding encoding)
    {
        if (bytes.Length <= 1) { return 0; }
        var preamble = encoding.GetPreamble();
        if (preamble.Length > 0) { return StartsWith(bytes, preamble) ? preamble.Length : 0; }
        switch (encoding.CodePage) // the encoding is configured to not emit a preamble; that does not tell whether the bytes have one
        {
            case Utf8CodePage:
                return BomIsUtf8(bytes, bytes.Length) ? 3 : 0;
            case Utf16CodePage:
                return BomIsUtf16(bytes, bytes.Length) ? 2 : 0;
            case Utf16BigEndianCodePage:
                return BomIsUtf16BigEndian(bytes, bytes.Length) ? 2 : 0;
            case Utf32CodePage:
                return BomIsUtf32(bytes, bytes.Length) ? 4 : 0;
            case Utf32BigEndianCodePage:
                return BomIsUtf32BigEndian(bytes, bytes.Length) ? 4 : 0;
            default:
                return 0;
        }
    }

    private static bool StartsWith(byte[] bytes, byte[] preamble)
    {
        if (bytes.Length < preamble.Length) { return false; }
        for (var i = 0; i < preamble.Length; i++)
        {
            if (preamble[i] != bytes[i]) { return false; }
        }
        return true;
    }
}
