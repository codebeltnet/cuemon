using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using Cuemon.Extensions.IO;
using Cuemon.Extensions.Xml.Assets;
using Codebelt.Extensions.Xunit;
using Cuemon.Extensions.Runtime.Serialization;
using Cuemon.Xml.Serialization.Formatters;
using Xunit;

namespace Cuemon.Extensions.Xml;
public class XmlReaderExtensionsTest : Test
{
    public XmlReaderExtensionsTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void ToStream_ShouldConvertXmlReaderToStream()
    {
        var sut1 = new XmlFormatter(o => o.Settings.Writer.Indent = true).Serialize(new HierarchyExample());
        var sut2 = XmlReader.Create(sut1);
        var sut3 = sut2.ToStream();

        TestOutput.WriteLine(sut3.ToEncodedString(o => o.LeaveOpen = true));

        Assert.Equal(sut1.Length, sut3.Length);
        Assert.Equal(sut1.ToEncodedString(), sut3.ToEncodedString());
    }

    [Fact]
    public void Chunk_ShouldSplitOneXmlReaderIntoThreeSmaller()
    {
        var sut1 = new XmlFormatter(o => o.Settings.Writer.Indent = true).Serialize(new HierarchyExample());
        var sut2 = XmlReader.Create(sut1);
        var sut3 = sut2.Chunk(1, o => o.Indent = true);

        sut3.First().MoveToFirstElement();
        sut3.Skip(1).First().MoveToFirstElement();
        sut3.Last().MoveToFirstElement();

        TestOutput.WriteLine(sut1.ToEncodedString(o => o.LeaveOpen = true));

        Assert.Equal(@"<?xml version=""1.0"" encoding=""utf-8""?>
<HierarchyExample Id=""00000000-0000-0000-0000-000000000000"">
	<Animals>
		<Item>
			<Dog Output=""Vooooof"" />
		</Item>
		<Item>
			<Cat Output=""Mioauw"" />
		</Item>
		<Item>
			<Pig Output=""Oink"" />
		</Item>
	</Animals>
	<Owner Age=""42"">
		<Name>Gimlichael</Name>
		<Address>
			<City>Gilleleje</City>
			<PostalCode>3250</PostalCode>
		</Address>
	</Owner>
	<Cuemon Name=""Cuemon for .NET"" Tags=""* 42 Infinity"">
		<Version>
			<HasAlphanumericVersion>false</HasAlphanumericVersion>
			<Value>6.0.0</Value>
		</Version>
	</Cuemon>
</HierarchyExample>", sut1.ToEncodedString(), ignoreLineEndingDifferences: true);
        Assert.Equal(3, sut3.Count());
        Assert.Equal(@"<HierarchyExample>
  <Animals>
    <Item>
      <Dog Output=""Vooooof"" />
    </Item>
    <Item>
      <Cat Output=""Mioauw"" />
    </Item>
    <Item>
      <Pig Output=""Oink"" />
    </Item>
  </Animals>
</HierarchyExample>", sut3.First().ReadOuterXml(), ignoreLineEndingDifferences: true);
        Assert.Equal(@"<HierarchyExample>
  <Owner Age=""42"">
    <Name>Gimlichael</Name>
    <Address>
      <City>Gilleleje</City>
      <PostalCode>3250</PostalCode>
    </Address>
  </Owner>
</HierarchyExample>", sut3.Skip(1).First().ReadOuterXml(), ignoreLineEndingDifferences: true);
        Assert.Equal(@"<HierarchyExample>
  <Cuemon Name=""Cuemon for .NET"" Tags=""* 42 Infinity"">
    <Version>
      <HasAlphanumericVersion>false</HasAlphanumericVersion>
      <Value>6.0.0</Value>
    </Version>
  </Cuemon>
</HierarchyExample>", sut3.Last().ReadOuterXml(), ignoreLineEndingDifferences: true);
    }

    [Fact]
    public void ToHierarchy_ShouldConvertReaderToHierarchy()
    {
        var sut1 = new HierarchySerializer(new HierarchyExample());
        var sut2 = new XmlFormatter(o => o.Settings.Writer.Indent = true).Serialize(new HierarchyExample());
        var sut3 = XmlReader.Create(sut2);
        var sut4 = sut3.ToHierarchy();
        var sut5 = sut4.GetChildren(); // namespace

        TestOutput.WriteLine(sut1.ToString());
        TestOutput.WriteLine(sut2.ToEncodedString());

        Assert.NotNull(sut3);
        Assert.True(sut4.HasChildren);
        Assert.Equal(sut1.Nodes.GetChildren().Count(), sut4.GetChildren().Count());
        Assert.Equal("HierarchyExample", sut4.Instance.Name);
        Assert.Collection(sut5, h =>
        {
            Assert.Equal("Id", h.Instance.Name);
            Assert.Equal(Guid.Empty, h.Instance.Value);
            Assert.False(h.HasChildren);
        }, h =>
        {
            Assert.Equal("Animals", h.Instance.Name);
            Assert.Equal(null, h.Instance.Value);
            Assert.True(h.HasChildren);
            Assert.Collection(h.GetChildren(), i =>
            {
                Assert.Equal("Item", i.Instance.Name);
                Assert.Equal(null, i.Instance.Value);
                Assert.Collection(i.GetChildren(), a =>
                {
                    Assert.Equal("Dog", a.Instance.Name);
                    Assert.Equal(null, a.Instance.Value);
                    Assert.True(a.HasChildren);
                    Assert.Collection(a.GetChildren(), d =>
                    {
                        Assert.Equal("Output", d.Instance.Name);
                        Assert.Equal("Vooooof", d.Instance.Value);
                        Assert.False(d.HasChildren);
                    });
                }, a =>
                {
                    Assert.Equal("Cat", a.Instance.Name);
                    Assert.Equal(null, a.Instance.Value);
                    Assert.True(a.HasChildren);
                    Assert.Collection(a.GetChildren(), d =>
                    {
                        Assert.Equal("Output", d.Instance.Name);
                        Assert.Equal("Mioauw", d.Instance.Value);
                        Assert.False(d.HasChildren);
                    });
                }, a =>
                {
                    Assert.Equal("Pig", a.Instance.Name);
                    Assert.Equal(null, a.Instance.Value);
                    Assert.True(a.HasChildren);
                    Assert.Collection(a.GetChildren(), d =>
                    {
                        Assert.Equal("Output", d.Instance.Name);
                        Assert.Equal("Oink", d.Instance.Value);
                        Assert.False(d.HasChildren);
                    });
                });
            }, i =>
            {
                Assert.Equal("Item", i.Instance.Name);
                Assert.Equal(null, i.Instance.Value);
            }, i =>
            {
                Assert.Equal("Item", i.Instance.Name);
                Assert.Equal(null, i.Instance.Value);
            });
        }, h =>
        {
            Assert.Equal("Owner", h.Instance.Name);
            Assert.Equal(null, h.Instance.Value);
            Assert.True(h.HasChildren);
            Assert.Collection(h.GetChildren(), o =>
            {
                Assert.Equal("Age", o.Instance.Name);
                Assert.Equal((byte)42, o.Instance.Value);
                Assert.False(o.HasChildren);
            }, o =>
            {
                Assert.Equal("Name", o.Instance.Name);
                Assert.Equal("Gimlichael", o.Instance.Value);
                Assert.False(o.HasChildren);
            }, o =>
            {
                Assert.Equal("Address", o.Instance.Name);
                Assert.Equal(null, o.Instance.Value);
                Assert.True(o.HasChildren);
                Assert.Collection(o.GetChildren(), a =>
                {
                    Assert.Equal("City", a.Instance.Name);
                    Assert.Equal("Gilleleje", a.Instance.Value);
                    Assert.False(a.HasChildren);
                }, a =>
                {
                    Assert.Equal("PostalCode", a.Instance.Name);
                    Assert.Equal(3250, a.Instance.Value);
                    Assert.False(a.HasChildren);
                });
            });
        }, h =>
        {
            Assert.Equal("Cuemon", h.Instance.Name);
            Assert.Equal(null, h.Instance.Value);
            Assert.True(h.HasChildren);
            Assert.Collection(h.GetChildren(), c =>
            {
                Assert.Equal("Name", c.Instance.Name);
                Assert.Equal("Cuemon for .NET", c.Instance.Value);
                Assert.False(c.HasChildren);
            }, c =>
            {
                Assert.Equal("Tags", c.Instance.Name);
                Assert.Equal("* 42 Infinity", c.Instance.Value);
                Assert.False(c.HasChildren);
            }, c =>
            {
                Assert.Equal("Version", c.Instance.Name);
                Assert.Equal(null, c.Instance.Value);
                Assert.True(c.HasChildren);
                Assert.Collection(c.GetChildren(), v =>
                {
                    Assert.Equal("HasAlphanumericVersion", v.Instance.Name);
                    Assert.Equal(false, v.Instance.Value);
                }, v =>
                {
                    Assert.Equal("Value", v.Instance.Name);
                    Assert.Equal("6.0.0", v.Instance.Value);
                });
            });
        });
    }

    [Theory]
    [InlineData("<?xml version=\"1.0\" encoding=\"utf-16\"?><r>bl\u00E5b\u00E6r</r>", "<?xml version=\"1.0\" encoding=\"utf-8\"?><r>bl\u00E5b\u00E6r</r>")]
    [InlineData("<?xml version=\"1.0\" encoding=\"utf-16\" standalone=\"yes\"?><r>bl\u00E5b\u00E6r</r>", "<?xml version=\"1.0\" encoding=\"utf-8\" standalone=\"yes\"?><r>bl\u00E5b\u00E6r</r>")]
    public void ToStream_ShouldDeclareEncodingOfStream_WhenReaderHasAnotherEncoding(string xml, string expected)
    {
        using (var reader = XmlReader.Create(new StringReader(xml)))
        using (var stream = reader.ToStream())
        using (var copy = new MemoryStream())
        {
            stream.CopyTo(copy);
            var document = new XmlDocument();
            document.Load(new MemoryStream(copy.ToArray()));

            Assert.Equal(expected, new StreamReader(new MemoryStream(copy.ToArray())).ReadToEnd());
            Assert.Equal("bl\u00E5b\u00E6r", document.DocumentElement.InnerText);
        }
    }

    [Theory]
    [InlineData("utf-8", "<?xml version=\"1.0\" encoding=\"utf-8\"?>")]
    [InlineData("utf-16", "<?xml version=\"1.0\" encoding=\"utf-8\"?>")]
    [InlineData("utf-16BE", "<?xml version=\"1.0\" encoding=\"utf-8\"?>")]
    [InlineData("iso-8859-1", "<?xml version=\"1.0\" encoding=\"utf-8\"?>")]
    [InlineData("iso-8859-1", "<?xml version=\"1.0\"?>")]
    [InlineData("iso-8859-1", "")]
    public void ToStream_ShouldDeclareEncodingOfWriterSettings(string encodingName, string declaration)
    {
        var encoding = Encoding.GetEncoding(encodingName);
        var expected = $"<?xml version=\"1.0\" encoding=\"{encodingName}\"?><r>bl\u00E5b\u00E6r</r>";
        using (var reader = XmlReader.Create(new StringReader(declaration + "<r>bl\u00E5b\u00E6r</r>")))
        {
            var bytes = ToBytes(reader, o => o.Encoding = encoding);
            var document = new XmlDocument();
            document.Load(new MemoryStream(bytes));

            Assert.Equal(encoding.GetPreamble().Concat(encoding.GetBytes(expected)), bytes);
            Assert.Equal("bl\u00E5b\u00E6r", document.DocumentElement.InnerText);
        }
    }

    [Theory]
    [InlineData("", "")]
    [InlineData(" standalone=\"yes\"", " standalone=\"yes\"")]
    [InlineData(" standalone=\"no\"", " standalone=\"no\"")]
    public void ToStream_ShouldKeepStandaloneAsSpecified(string standalone, string expected)
    {
        var xml = $"<?xml version=\"1.0\" encoding=\"utf-16\"{standalone}?><r />";
        var document = new XmlDocument();
        document.LoadXml(xml);
        using (var textReader = XmlReader.Create(new StringReader(xml)))
        using (var nodeReader = new XmlNodeReader(document)) // reports an unspecified standalone as an empty string
        {
            Assert.Equal($"<?xml version=\"1.0\" encoding=\"utf-8\"{expected}?><r />", ToText(textReader));
            Assert.Equal($"<?xml version=\"1.0\" encoding=\"utf-8\"{expected}?><r />", ToText(nodeReader));
        }
    }

    [Theory]
    [InlineData(ConformanceLevel.Auto, "<a /><b />")]
    [InlineData(ConformanceLevel.Auto, "text<a />")]
    [InlineData(ConformanceLevel.Fragment, "<a /><b />")]
    [InlineData(ConformanceLevel.Fragment, "text<a />")]
    public void ToStream_ShouldCopyFragmentWithDeclaration(ConformanceLevel conformanceLevel, string fragment)
    {
        const string declaration = "<?xml version=\"1.0\" encoding=\"utf-16\"?>";
        var settings = new XmlReaderSettings { ConformanceLevel = ConformanceLevel.Fragment };
        using (var reader = XmlReader.Create(new StringReader(declaration + fragment), settings))
        using (var omittingReader = XmlReader.Create(new StringReader(declaration + fragment), settings))
        {
            Assert.Equal("<?xml version=\"1.0\" encoding=\"utf-8\"?>" + fragment, ToText(reader, o => o.ConformanceLevel = conformanceLevel));
            Assert.Equal(fragment, ToText(omittingReader, o =>
            {
                o.ConformanceLevel = conformanceLevel;
                o.OmitXmlDeclaration = true;
            }));
        }
    }

    [Fact]
    public void ToStream_ShouldOmitDeclaration_WhenOmitXmlDeclarationIsTrue()
    {
        using (var reader = XmlReader.Create(new StringReader("<?xml version=\"1.0\" encoding=\"utf-16\" standalone=\"yes\"?><r />")))
        {
            Assert.Equal("<r />", ToText(reader, o => o.OmitXmlDeclaration = true));
        }
    }

    [Theory]
    [InlineData(false, ReadState.Closed)]
    [InlineData(true, ReadState.EndOfFile)]
    public void ToStream_ShouldHonorLeaveOpen_AndReturnStreamFromBeginning(bool leaveOpen, ReadState expected)
    {
        using (var reader = XmlReader.Create(new StringReader("<?xml version=\"1.0\" encoding=\"utf-16\"?><r />")))
        using (var stream = reader.ToStream(o => o.LeaveOpen = leaveOpen))
        {
            Assert.Equal(expected, reader.ReadState);
            Assert.Equal(0, stream.Position);
        }
    }

    private static byte[] ToBytes(XmlReader reader, Action<XmlWriterSettings> setup = null)
    {
        using (var stream = reader.ToStream(o => o.WriterSettings = setup))
        using (var copy = new MemoryStream())
        {
            stream.CopyTo(copy);
            return copy.ToArray();
        }
    }

    private static string ToText(XmlReader reader, Action<XmlWriterSettings> setup = null)
    {
        return new StreamReader(new MemoryStream(ToBytes(reader, setup))).ReadToEnd();
    }
}
