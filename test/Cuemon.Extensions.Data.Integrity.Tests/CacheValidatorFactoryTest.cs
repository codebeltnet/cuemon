using System;
using System.IO;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Data.Integrity;

public class CacheValidatorFactoryTest : Test
{
    private static readonly DateTime Day1 = new DateTime(2024, 1, 2, 3, 4, 5, DateTimeKind.Utc);
    private static readonly DateTime Day2 = Day1.AddDays(1);

    private readonly string _path = Path.Combine(Path.GetTempPath(), $"cache-validator-factory-{Guid.NewGuid():N}.tmp");

    public CacheValidatorFactoryTest(ITestOutputHelper output) : base(output)
    {
    }

    protected override void OnDisposeManagedResources()
    {
        if (File.Exists(_path)) { File.Delete(_path); }
        base.OnDisposeManagedResources();
    }

    [Theory]
    [InlineData(EntityDataIntegrityMethod.Unaltered, 0, EntityDataIntegrityValidation.Weak)]
    [InlineData(EntityDataIntegrityMethod.Timestamp, 0, EntityDataIntegrityValidation.Weak)]
    [InlineData(EntityDataIntegrityMethod.Combined, 0, EntityDataIntegrityValidation.Weak)]
    [InlineData(EntityDataIntegrityMethod.Unaltered, 1024, EntityDataIntegrityValidation.Strong)]
    [InlineData(EntityDataIntegrityMethod.Timestamp, 1024, EntityDataIntegrityValidation.Weak)]
    [InlineData(EntityDataIntegrityMethod.Combined, 1024, EntityDataIntegrityValidation.Strong)]
    public void CreateValidator_ShouldHonorMethodAndStateItsStrength_WhenFileIsGiven(EntityDataIntegrityMethod method, int bytesToRead, EntityDataIntegrityValidation expected)
    {
        var sut = CreateFileValidator("alpha", Day1, method, bytesToRead);

        Assert.Equal(method, sut.Method);
        Assert.Equal(expected, sut.Validation);
    }

    [Theory]
    [InlineData(EntityDataIntegrityMethod.Unaltered, true)]
    [InlineData(EntityDataIntegrityMethod.Timestamp, false)] // hence never a strong validator
    [InlineData(EntityDataIntegrityMethod.Combined, true)]
    public void CreateValidator_ShouldRevealChangedContent_UnlessMethodIsTimestamp(EntityDataIntegrityMethod method, bool expected)
    {
        var before = CreateFileValidator("alpha", Day1, method, 1024);
        var after = CreateFileValidator("bravo", Day1, method, 1024);

        Assert.Equal(before.Created, after.Created);
        Assert.Equal(before.Modified, after.Modified);
        Assert.Equal(expected, before.ToString() != after.ToString());
    }

    [Theory]
    [InlineData(EntityDataIntegrityMethod.Unaltered, false)]
    [InlineData(EntityDataIntegrityMethod.Timestamp, true)]
    [InlineData(EntityDataIntegrityMethod.Combined, true)]
    public void CreateValidator_ShouldRevealChangedTimestamp_UnlessMethodIsUnaltered(EntityDataIntegrityMethod method, bool expected)
    {
        var before = CreateFileValidator("alpha", Day1, method, 1024);
        var after = CreateFileValidator("alpha", Day2, method, 1024);

        Assert.Equal(expected, before.ToString() != after.ToString());
    }

    [Theory]
    [InlineData("alpha", 3, "e6f09f190519e170")]
    [InlineData("bravo", 3, "00793319136f285c")]
    [InlineData("alpha", 1024, "013311a3635ed954")]
    [InlineData("bravo", 1024, "9251c23ac1318a04")]
    public void CreateValidator_ShouldKeepReleasedChecksum_WhenMethodIsDefault(string content, int bytesToRead, string expected)
    {
        WriteFile(content, Day1);

        var sut = CacheValidatorFactory.CreateValidator(new FileInfo(_path), setup: o => o.BytesToRead = bytesToRead);

        Assert.Equal(EntityDataIntegrityMethod.Unaltered, sut.Method);
        Assert.Equal(EntityDataIntegrityValidation.Strong, sut.Validation);
        Assert.Equal(expected, sut.ToString()); // as of Cuemon.Data.Integrity 11.0.1
    }

    [Theory]
    [InlineData(EntityDataIntegrityMethod.Unaltered)]
    [InlineData(EntityDataIntegrityMethod.Combined)]
    public void CreateValidator_ShouldBeWeak_WhenFileIsEmpty(EntityDataIntegrityMethod method)
    {
        var sut = CreateFileValidator("", Day1, method, 1024);

        Assert.Equal(method, sut.Method);
        Assert.Equal(EntityDataIntegrityValidation.Weak, sut.Validation);
    }

    [Fact]
    public void CreateValidator_ShouldRepresentAssembly_WhenLoadedFromMemory()
    {
        var assembly = Assembly.Load(File.ReadAllBytes(typeof(CacheValidator).Assembly.Location));

        Assert.Equal(string.Empty, assembly.Location);
        AssertRepresentsAssemblyWithoutFile(assembly);
    }

    [Fact]
    public void CreateValidator_ShouldRepresentAssembly_WhenDynamic()
    {
        AssertRepresentsAssemblyWithoutFile(AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("Dynamic"), AssemblyBuilderAccess.Run));
    }

    private static void AssertRepresentsAssemblyWithoutFile(Assembly assembly)
    {
        var expected = new CacheValidator(new EntityInfo(DateTime.MinValue, DateTime.MaxValue, Convertible.GetBytes(Generate.HashCode64(assembly.FullName))), () => Security.HashFactory.CreateFnv64());

        var sut = CacheValidatorFactory.CreateValidator(assembly);

        Assert.Equal(expected.ToString(), sut.ToString());
        Assert.Equal(EntityDataIntegrityValidation.Weak, sut.Validation);
    }

    private CacheValidator CreateFileValidator(string content, DateTime modified, EntityDataIntegrityMethod method, int bytesToRead)
    {
        WriteFile(content, modified);
        return CacheValidatorFactory.CreateValidator(new FileInfo(_path), setup: o =>
        {
            o.BytesToRead = bytesToRead;
            o.Method = method;
        });
    }

    private void WriteFile(string content, DateTime modified)
    {
        File.WriteAllText(_path, content, new UTF8Encoding(false));
        File.SetLastWriteTimeUtc(_path, modified);
    }
}
