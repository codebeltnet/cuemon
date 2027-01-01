using System;
using System.IO;
using System.Linq;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Data.Integrity;

public class DataIntegrityFactoryTest : Test
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"data-integrity-factory-{Guid.NewGuid():N}.tmp");

    public DataIntegrityFactoryTest(ITestOutputHelper output) : base(output)
    {
    }

    protected override void OnDisposeManagedResources()
    {
        if (File.Exists(_path)) { File.Delete(_path); }
        base.OnDisposeManagedResources();
    }

    [Theory]
    [InlineData(5, 0, 0)]
    [InlineData(5, 3, 3)]
    [InlineData(5, 5, 5)]
    [InlineData(5, 1024, 5)]
    [InlineData(0, 1024, 0)]
    [InlineData(1048577, int.MaxValue, 1048577)]
    public void CreateIntegrity_ShouldConvertRequestedBytes_AndReleaseFile(int length, int bytesToRead, int expected)
    {
        var content = Enumerable.Range(0, length).Select(i => (byte)(i % 251 + 1)).ToArray();
        File.WriteAllBytes(_path, content);

        var bytes = ReadBytes(new FileInfo(_path), bytesToRead);

        Assert.Equal(content.Take(expected).ToArray(), bytes);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(0)]
    public void CreateIntegrity_ShouldConvertOnlyBytesOfFile_WhenFileHasBecomeShorter(int remaining)
    {
        var content = new byte[] { 1, 2, 3, 4, 5 };
        File.WriteAllBytes(_path, content);
        var file = new FileInfo(_path);
        Assert.Equal(5, file.Length); // the length is cached from here on
        File.WriteAllBytes(_path, content.Take(remaining).ToArray());

        var bytes = ReadBytes(file, 1024);

        Assert.Equal(content.Take(remaining).ToArray(), bytes);
    }

    private byte[] ReadBytes(FileInfo file, int bytesToRead)
    {
        byte[] result = null;
        DataIntegrityFactory.CreateIntegrity(file, o =>
        {
            o.BytesToRead = bytesToRead;
            o.IntegrityConverter = (_, bytes) =>
            {
                using (new FileStream(_path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { } // throws if the file is still open
                result = bytes;
                return null;
            };
        });
        return result;
    }
}
