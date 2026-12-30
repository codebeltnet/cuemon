using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.AspNetCore.Authentication.Digest;
public class DigestAuthorizationHeaderTest : Test
{
    public DigestAuthorizationHeaderTest(ITestOutputHelper output) : base(output)
    {
    }

    [Theory]
    [InlineData(", ")]
    [InlineData(",")] // as sent by clients that rely on SSPI, e.g., the version of curl that is part of Windows
    [InlineData(" , ")]
    [InlineData(",\t")]
    public void Create_ShouldParseEveryField_RegardlessOfOptionalWhitespace(string separator) // https://www.rfc-editor.org/rfc/rfc9110#section-5.6.1
    {
        var sut = DigestAuthorizationHeader.Create("Digest " + string.Join(separator, "username=\"DOMAIN\\\\Agent\"", "realm=\"a, b=c\"", "nonce=\"YQ==\"", "uri=\"/a?b=1,2&c=3\"", "qop=auth", "nc=00000001", "cnonce=\"d\"", "response=\"e\"", "opaque=\"f\"", "algorithm=SHA-256") + " ");

        Assert.Equal("DOMAIN\\Agent", sut.UserName);
        Assert.Equal("a, b=c", sut.Realm);
        Assert.Equal("YQ==", sut.Nonce);
        Assert.Equal("/a?b=1,2&c=3", sut.Uri);
        Assert.Equal("auth", sut.Qop);
        Assert.Equal("00000001", sut.NC);
        Assert.Equal("d", sut.CNonce);
        Assert.Equal("e", sut.Response);
        Assert.Equal("f", sut.Opaque);
        Assert.Equal("SHA-256", sut.Algorithm);
    }
}
