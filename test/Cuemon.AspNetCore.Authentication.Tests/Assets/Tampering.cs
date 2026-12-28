namespace Cuemon.AspNetCore.Authentication.Assets;

public enum Tampering
{
    None,
    FirstCharacter,
    LastCharacter,
    Truncated,
    Extended,
    UpperCase,
    NonAscii
}
