using System;
using System.IO;
using System.Text;
using System.Xml;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Xml;
public class StreamDecoratorExtensionsTest : Test
{
    public StreamDecoratorExtensionsTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void ToXmlReader_ShouldReturnXmlReader_WhenValidXmlStream()
    {
        var xml = "<root><child>hello</child></root>";
        using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(xml)))
        {
            var reader = Decorator.Enclose(ms).ToXmlReader();
            Assert.NotNull(reader);
            reader.MoveToContent();
            Assert.Equal("root", reader.LocalName);
            TestOutput.WriteLine(reader.LocalName);
        }
    }

    [Fact]
    public void ToXmlReader_WithExplicitEncoding_ShouldReturnXmlReader()
    {
        var xml = "<root><child>hello</child></root>";
        using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(xml)))
        {
            var reader = Decorator.Enclose(ms).ToXmlReader(Encoding.UTF8);
            Assert.NotNull(reader);
            reader.MoveToContent();
            Assert.Equal("root", reader.LocalName);
        }
    }

    [Fact]
    public void ToXmlReader_Null_ShouldThrowArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => StreamDecoratorExtensions.ToXmlReader(null));
    }

    [Fact]
    public void TryDetectXmlEncoding_ShouldReturnTrueWithUtf8_WhenXmlDeclarationPresent()
    {
        var xml = "<?xml version=\"1.0\" encoding=\"utf-8\"?><root/>";
        using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(xml)))
        {
            var result = Decorator.Enclose(ms).TryDetectXmlEncoding(out var encoding);
            Assert.True(result);
            Assert.NotNull(encoding);
            TestOutput.WriteLine(encoding.EncodingName);
        }
    }

    [Fact]
    public void TryDetectXmlEncoding_ShouldRejectDtd()
    {
        var xml = "<!DOCTYPE root [<!ENTITY external \"expanded\">]><root>&external;</root>";
        using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(xml)))
        {
            Assert.Throws<XmlException>(() => Decorator.Enclose(ms).TryDetectXmlEncoding(out _));
        }
    }

    [Fact]
    public void TryDetectXmlEncoding_ShouldReturnFalse_WhenNoEncodingInfo()
    {
        var xml = "<root/>";
        using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(xml)))
        {
            var result = Decorator.Enclose(ms).TryDetectXmlEncoding(out var encoding);
            Assert.False(result);
            Assert.NotNull(encoding);
        }
    }

    [Fact]
    public void TryDetectXmlEncoding_Null_ShouldThrowArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => StreamDecoratorExtensions.TryDetectXmlEncoding(null, out _));
    }

    [Theory]
    [InlineData("<?xml version=\"1.0\" encoding=\"iso-8859-1\"?><root/>", true, "iso-8859-1", 0)]
    [InlineData("<?xml version=\"1.0\" encoding=\"iso-8859-1\"?><root/>", true, "iso-8859-1", 3)]
    [InlineData("<?xml version=\"1.0\"?><root/>", false, "utf-8", 3)]
    [InlineData("<root/>", false, "utf-8", 0)]
    [InlineData("<root/>", false, "utf-8", 3)]
    public void TryDetectXmlEncoding_ShouldRestorePosition_WhenStreamCanSeek(string xml, bool expectedResult, string expectedEncoding, int startingPosition)
    {
        using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(xml)))
        {
            ms.Position = startingPosition;

            for (var i = 0; i < 2; i++) // a second detection must observe the same stream
            {
                Assert.Equal(expectedResult, Decorator.Enclose(ms).TryDetectXmlEncoding(out var encoding));
                Assert.Equal(expectedEncoding, encoding.WebName);
                Assert.Equal(startingPosition, ms.Position);
            }
        }
    }

    [Fact]
    public void TryDetectXmlEncoding_ShouldRestorePosition_WhenByteOrderMarkIsPresent()
    {
        using (var ms = new MemoryStream())
        {
            var preamble = Encoding.Unicode.GetPreamble();
            var xml = Encoding.Unicode.GetBytes("<root/>");
            ms.Write(preamble, 0, preamble.Length);
            ms.Write(xml, 0, xml.Length);
            ms.Position = 3;

            Assert.True(Decorator.Enclose(ms).TryDetectXmlEncoding(out var encoding));
            Assert.Equal(Encoding.Unicode.WebName, encoding.WebName);
            Assert.Equal(3, ms.Position);
        }
    }

    [Theory]
    [InlineData("<?xml version=\"1.0\" encoding=\"utf-8\"?><root>")]
    [InlineData("<?xml version=\"1.0\" encoding=\"no-such-encoding\"?><root/>")]
    [InlineData("<!DOCTYPE root [<!ENTITY external \"expanded\">]><root>&external;</root>")]
    [InlineData("not xml")]
    public void TryDetectXmlEncoding_ShouldRestorePositionAndLeaveStreamOpen_WhenXmlIsInvalid(string xml)
    {
        using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(xml)))
        {
            ms.Position = 3;

            Assert.Throws<XmlException>(() => Decorator.Enclose(ms).TryDetectXmlEncoding(out _));

            Assert.True(ms.CanRead);
            Assert.Equal(3, ms.Position);
        }
    }

    [Theory]
    [InlineData("<?xml version=\"1.0\" encoding=\"iso-8859-1\"?><root/>", true, "iso-8859-1")]
    [InlineData("<root/>", false, "utf-8")]
    public void TryDetectXmlEncoding_ShouldConsumeStreamAndLeaveItOpen_WhenStreamCannotSeek(string xml, bool expectedResult, string expectedEncoding)
    {
        using (var stream = new NonSeekableStream(Encoding.UTF8.GetBytes(xml)))
        {
            Assert.Equal(expectedResult, Decorator.Enclose<Stream>(stream).TryDetectXmlEncoding(out var encoding));

            Assert.Equal(expectedEncoding, encoding.WebName);
            Assert.True(stream.CanRead);
            Assert.Equal(-1, stream.ReadByte());
        }
    }

    [Fact]
    public void TryDetectXmlEncoding_ShouldThrowXmlExceptionAndLeaveStreamOpen_WhenXmlIsInvalidAndStreamCannotSeek()
    {
        using (var stream = new NonSeekableStream(Encoding.UTF8.GetBytes("<root>")))
        {
            Assert.Throws<XmlException>(() => Decorator.Enclose<Stream>(stream).TryDetectXmlEncoding(out _));
            Assert.True(stream.CanRead);
        }
    }

    [Fact]
    public void ToXmlReader_ShouldReadStreamThatCannotSeek_WhenEncodingIsSpecified()
    {
        using (var stream = new NonSeekableStream(Encoding.UTF8.GetBytes("<root/>")))
        using (var reader = Decorator.Enclose<Stream>(stream).ToXmlReader(Encoding.UTF8))
        {
            Assert.Equal(XmlNodeType.Element, reader.MoveToContent());
            Assert.Equal("root", reader.LocalName);
        }
    }

    private sealed class NonSeekableStream : MemoryStream
    {
        public NonSeekableStream(byte[] buffer) : base(buffer)
        {
        }

        public override bool CanSeek => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override long Seek(long offset, SeekOrigin loc)
        {
            throw new NotSupportedException();
        }
    }
}
