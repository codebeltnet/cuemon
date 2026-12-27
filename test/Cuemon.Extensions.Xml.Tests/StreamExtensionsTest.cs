using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using Cuemon.Extensions.IO;
using Cuemon.Extensions.Reflection;
using Codebelt.Extensions.Xunit;
using Cuemon.Reflection;
using Cuemon.Xml;
using Xunit;

namespace Cuemon.Extensions.Xml;
public class StreamExtensionsTest : Test
{
    private static readonly Encoding Iso88591 = Encoding.GetEncoding("ISO-8859-1");

    public StreamExtensionsTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void CopyXmlStream_ShouldChangeEncoding()
    {
        var utf8Xml = XmlStreamFactory.CreateStream(writer =>
        {
            writer.WriteProcessingInstruction("xml", "version=\"1.0\" encoding=\"utf-8\"");
            writer.WriteStartElement("xml");
            writer.WriteAttributeString("name", "tæææææst");
            writer.WriteEndElement();
        });
        var utf8XmlBytesLength = utf8Xml.Length;

        Assert.True(utf8Xml.TryDetectUnicodeEncoding(out var unicodeEncoding));
        Assert.True(utf8Xml.TryDetectXmlEncoding(out var xmlEncoding));

        Assert.Equal(xmlEncoding, unicodeEncoding);
        Assert.Equal(Encoding.UTF8, xmlEncoding);

        TestOutput.WriteLine(utf8Xml.ToEncodedString(o => o.LeaveOpen = true));

        var utf16Xml = utf8Xml.CopyXmlStream(o => o.Encoding = Encoding.Unicode);
        var utf16XmlBytesLength = utf16Xml.Length;

        Assert.True(utf16XmlBytesLength > utf8XmlBytesLength, "utf16XmlBytesLength > utf8XmlBytesLength");
        Assert.True(utf16Xml.TryDetectUnicodeEncoding(out unicodeEncoding));
        Assert.True(utf16Xml.TryDetectXmlEncoding(out xmlEncoding));

        Assert.Equal(xmlEncoding, unicodeEncoding);
        Assert.Equal(Encoding.Unicode, xmlEncoding);

        TestOutput.WriteLine(utf16Xml.ToEncodedString(o => o.Encoding = Encoding.Unicode));

        var utf32Xml = utf8Xml.CopyXmlStream(o => o.Encoding = Encoding.UTF32);
        var utf32XmlBytesLength = utf32Xml.Length;

        Assert.True(utf32XmlBytesLength > utf16XmlBytesLength, "utf32XmlBytesLength > utf16XmlBytesLength");
        Assert.True(utf32Xml.TryDetectUnicodeEncoding(out unicodeEncoding));
        Assert.True(utf32Xml.TryDetectXmlEncoding(out xmlEncoding));

        Assert.Equal(xmlEncoding, unicodeEncoding);
        Assert.Equal(Encoding.UTF32, xmlEncoding);

        TestOutput.WriteLine(utf32Xml.ToEncodedString(o => o.Encoding = Encoding.UTF32));

        var iso88591Xml = utf8Xml.CopyXmlStream(o => o.Encoding = Iso88591);
        var iso88591XmlBytesLength = iso88591Xml.Length;

        Assert.True(utf16XmlBytesLength > iso88591XmlBytesLength); // BOM
        Assert.False(iso88591Xml.TryDetectUnicodeEncoding(out unicodeEncoding));
        Assert.True(iso88591Xml.TryDetectXmlEncoding(out xmlEncoding));

        Assert.Null(unicodeEncoding);
        Assert.Equal(Iso88591, xmlEncoding);

        TestOutput.WriteLine(iso88591Xml.ToEncodedString(o => o.Encoding = Iso88591));
    }

    [Fact]
    public void RemoveXmlNamespaceDeclarations_ShouldLoadAndClearAnyNamespaceDeclarations()
    {
        using (var file = typeof(StreamExtensionsTest).GetEmbeddedResources("Namespace.xml", ManifestResourceMatch.ContainsName).Values.Single())
        {
            var original = file.ToEncodedString(o => o.LeaveOpen = true);
            var sanitized = file.RemoveXmlNamespaceDeclarations().ToEncodedString();

            TestOutput.WriteLine(original);
            TestOutput.WriteLine("");
            TestOutput.WriteLine(sanitized);

            Assert.Contains("xmlns:h=\"http://www.w3.org/HTML/1998/html4\"", original);
            Assert.Contains("xmlns:xdc=\"http://www.xml.com/books\"", original);
            Assert.Contains("h:body", original);
            Assert.Contains("xdc:bookreview", original);
            Assert.True(original.Length > sanitized.Length, "original.Length > sanitized.Length");
            Assert.DoesNotContain("xmlns:h=\"http://www.w3.org/HTML/1998/html4\"", sanitized);
            Assert.DoesNotContain("xmlns:xdc=\"http://www.xml.com/books\"", sanitized);
            Assert.DoesNotContain("h:body", sanitized);
            Assert.DoesNotContain("xdc:bookreview", sanitized);
        }
    }

    [Fact]
    public void RemoveXmlNamespaceDeclarations_ShouldKeepTextInItsPosition()
    {
        using (var stream = new MemoryStream(Encoding.UTF8.GetBytes("<r xmlns=\"urn:a\">Dear <b>Jane</b>, welcome <i/>back.</r>")))
        {
            var sanitized = stream.RemoveXmlNamespaceDeclarations(o => o.OmitXmlDeclaration = true).ToEncodedString();

            Assert.Equal("<r>Dear <b>Jane</b>, welcome <i />back.</r>", sanitized);
        }
    }

    [Theory]
    [InlineData("<root xmlns=\"urn:a\">before<child/>after</root>", "<root>before<child />after</root>")]
    [InlineData("<a:r xmlns:a=\"urn:a\">1<a:x>2<b:y xmlns:b=\"urn:b\">3</b:y>4</a:x>5<a:x/>6</a:r>", "<r>1<x>2<y>3</y>4</x>5<x />6</r>")]
    [InlineData("<r xmlns=\"urn:a\">a<![CDATA[<b>&]]>c<i/><![CDATA[d]]></r>", "<r>a&lt;b&gt;&amp;c<i />d</r>")]
    [InlineData("<r xmlns=\"urn:a\" k=\"v\" xml:space=\"preserve\"> <i/> <i/> </r>", "<r k=\"v\" xml:space=\"preserve\"> <i /> <i /> </r>")]
    [InlineData("<r xmlns=\"urn:a\"><i k=\"v\"/><i></i>a</r>", "<r><i k=\"v\" /><i />a</r>")]
    public void RemoveXmlNamespaceDeclarations_ShouldKeepContentInDocumentOrder(string xml, string expected)
    {
        using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml)))
        {
            Assert.Equal(expected, stream.RemoveXmlNamespaceDeclarations(o => o.OmitXmlDeclaration = true).ToEncodedString());
        }
    }

    [Theory]
    [InlineData("<r xmlns=\"urn:a\">a<!-- comment -->b</r>")]
    [InlineData("<r xmlns=\"urn:a\">a<?target data?>b</r>")]
    public void RemoveXmlNamespaceDeclarations_ShouldKeepAllText_WhenTextIsSplitByAnotherNode(string xml)
    {
        using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml)))
        {
            var document = new XmlDocument();
            document.Load(stream.RemoveXmlNamespaceDeclarations());

            Assert.Equal("ab", document.DocumentElement.InnerText);
        }
    }

    [Theory]
    [InlineData("<r xmlns=\"urn:a\" xml:space=\"preserve\"><i/>tail</r>", "<r xml:space=\"preserve\"><i />tail</r>", "tail")]
    [InlineData("<r xmlns=\"urn:a\" xml:space=\"default\"><i/>tail</r>", "<r xml:space=\"default\"><i />tail</r>", "tail")]
    [InlineData("<r xmlns=\"urn:a\"><i/>tail</r>", "<r><i />tail</r>", "tail")]
    [InlineData("<r xmlns=\"urn:a\"><i/><j/><k/>tail</r>", "<r><i /><j /><k />tail</r>", "tail")]
    [InlineData("<r xmlns=\"urn:a\">head<i/>tail</r>", "<r>head<i />tail</r>", "headtail")]
    [InlineData("<r xmlns=\"urn:a\"><i/><![CDATA[tail]]></r>", "<r><i />tail</r>", "tail")]
    [InlineData("<r xmlns=\"urn:a\"><i><j/><k/></i>tail</r>", "<r><i><j /><k /></i>tail</r>", "tail")]
    [InlineData("<r xmlns=\"urn:a\"><p><i/>1</p>2<p><i/>3</p></r>", "<r><p><i />1</p>2<p><i />3</p></r>", "123")]
    [InlineData("<r xmlns=\"urn:a\" xml:space=\"preserve\"><p><i/>1</p>2</r>", "<r xml:space=\"preserve\"><p><i />1</p>2</r>", "12")]
    [InlineData("<r xmlns=\"urn:a\" xml:space=\"preserve\"> <i/> </r>", "<r xml:space=\"preserve\"> <i /> </r>", "  ")]
    public void RemoveXmlNamespaceDeclarations_ShouldNotAddWhitespaceToMixedContent(string xml, string expected, string expectedText)
    {
        foreach (var encoding in new[] { Encoding.UTF8, Iso88591 }) // XmlWriter has a dedicated implementation for UTF-8
        {
            foreach (var indent in new[] { true, false })
            {
                var actual = RemoveXmlNamespaceDeclarations(xml, encoding, o => o.Indent = indent);
                var document = new XmlDocument { PreserveWhitespace = true };
                document.LoadXml(actual);

                Assert.Equal(expected, actual);
                Assert.Equal(expectedText, document.DocumentElement.InnerText);
            }
        }
    }

    [Theory]
    [InlineData("<r xmlns=\"urn:a\"><i><j/></i><k/></r>", "<r>\n\t<i>\n\t\t<j />\n\t</i>\n\t<k />\n</r>")]
    [InlineData("<r xmlns=\"urn:a\"><p><i/>tail</p><q><i/></q></r>", "<r>\n\t<p><i />tail</p>\n\t<q>\n\t\t<i />\n\t</q>\n</r>")]
    public void RemoveXmlNamespaceDeclarations_ShouldIndentElementOnlyContent(string xml, string expected)
    {
        foreach (var encoding in new[] { Encoding.UTF8, Iso88591 })
        {
            Assert.Equal(expected, RemoveXmlNamespaceDeclarations(xml, encoding, o =>
            {
                o.Indent = true;
                o.IndentChars = "\t";
                o.NewLineChars = "\n";
            }));
        }
    }

    [Fact]
    public void RemoveXmlNamespaceDeclarations_ShouldNotAddWhitespaceToMixedContent_WhenXmlSpaceIsInherited()
    {
        var document = new XmlDocument { PreserveWhitespace = true };
        document.LoadXml(RemoveXmlNamespaceDeclarations("<r xmlns=\"urn:a\" xml:space=\"preserve\"><p><i/>tail</p></r>", Encoding.UTF8, o => o.Indent = true));

        Assert.Equal("<i />tail", document.SelectSingleNode("/r/p").InnerXml);
    }

    private static string RemoveXmlNamespaceDeclarations(string xml, Encoding encoding, Action<XmlWriterSettings> setup)
    {
        using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml)))
        using (var reader = new StreamReader(stream.RemoveXmlNamespaceDeclarations(o =>
        {
            o.OmitXmlDeclaration = true;
            o.Encoding = encoding;
            setup(o);
        }), encoding))
        {
            return reader.ReadToEnd();
        }
    }
}
