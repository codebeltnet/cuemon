using System;

namespace Cuemon.AspNetCore.Authentication.Assets;

public static class TamperingFactory
{
    public static string Create(string hexadecimal, Tampering tampering)
    {
        switch (tampering)
        {
            case Tampering.None:
                return hexadecimal;
            case Tampering.FirstCharacter:
                return Replace(hexadecimal[0]) + hexadecimal.Substring(1);
            case Tampering.LastCharacter:
                return hexadecimal.Substring(0, hexadecimal.Length - 1) + Replace(hexadecimal[hexadecimal.Length - 1]);
            case Tampering.Truncated:
                return hexadecimal.Substring(0, hexadecimal.Length - 1);
            case Tampering.Extended:
                return hexadecimal + "0";
            case Tampering.UpperCase:
                return hexadecimal.ToUpperInvariant();
            case Tampering.NonAscii:
                return hexadecimal.Substring(0, hexadecimal.Length - 1) + "\u00E6";
            default:
                throw new ArgumentOutOfRangeException(nameof(tampering));
        }
    }

    private static string Replace(char digit)
    {
        return digit == '0' ? "1" : "0";
    }
}
