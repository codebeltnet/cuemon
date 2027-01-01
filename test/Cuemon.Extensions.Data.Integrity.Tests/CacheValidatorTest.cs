using System;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using Cuemon.Extensions;
using Cuemon.Extensions.Data.Integrity;
using Cuemon.Security;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Data.Integrity;

public class CacheValidatorTest : Test
{
    public CacheValidatorTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void GetMostSignificant_ShouldReturnDefault_WhenSequenceIsEmpty()
    {
        var result = CacheValidator.GetMostSignificant();

        Assert.NotNull(result);
        Assert.Equal(CacheValidator.Default.ToString(), result.ToString());
    }

    [Fact]
    public void Constructor_ShouldInitializeCreatedOnly_WhenEntityInfoHasNoModifiedDate()
    {
        var created = 0d.FromUnixEpochTime();
        var entity = new EntityInfo(created);

        Assert.Equal(created, entity.Created);
        Assert.Null(entity.Modified);
    }

    [Fact]
    public void GetMostSignificant_ShouldReturnMostSignificant_WhenMultipleCacheValidatorsProvided()
    {
        var first = 0d.FromUnixEpochTime().GetCacheValidator();
        var second = 1d.FromUnixEpochTime().GetCacheValidator();

        var result = CacheValidator.GetMostSignificant(first, second);

        Assert.Same(second, result);
    }

    [Fact]
    public void AssemblyReference_ShouldSetAndGetAssembly()
    {
        var original = CacheValidator.AssemblyReference;
        var expected = typeof(CacheValidatorTest).Assembly;

        try
        {
            CacheValidator.AssemblyReference = expected;

            Assert.Same(expected, CacheValidator.AssemblyReference);
        }
        finally
        {
            CacheValidator.AssemblyReference = original;
        }
    }

    [Fact]
    public void AssemblyReference_ShouldThrowArgumentNullException_WhenSetToNull()
    {
        Assert.Throws<ArgumentNullException>(() => CacheValidator.AssemblyReference = null);
    }

    [Fact]
    public void ReferencePoint_ShouldReturnNonDefaultCacheValidator()
    {
        var original = CacheValidator.AssemblyReference;
        var assembly = typeof(CacheValidatorTest).Assembly;

        try
        {
            CacheValidator.AssemblyReference = assembly;
            var result = CacheValidator.ReferencePoint;

            Assert.NotNull(result);
            Assert.NotEqual(CacheValidator.Default.ToString(), result.ToString());
            TestOutput.WriteLine(result.ToString());
        }
        finally
        {
            CacheValidator.AssemblyReference = original;
        }
    }

    [Fact]
    public void Default_ShouldReturnNewInstanceEachTime()
    {
        var first = CacheValidator.Default;
        var second = CacheValidator.Default;

        Assert.NotSame(first, second);
        Assert.Equal(first.ToString(), second.ToString());
    }

    [Fact]
    public void Clone_ShouldReturnEqualButDistinctInstance()
    {
        var sut = CacheValidator.Default;

        var clone = sut.Clone();

        Assert.NotSame(sut, clone);
        Assert.Equal(sut.ToString(), clone.ToString());
    }

    [Fact]
    public void GetMostSignificant_Instance_ShouldReturnMaxTickDateTime()
    {
        var created = 0d.FromUnixEpochTime();
        var modified = created.AddDays(7);
        var sut = created.GetCacheValidator(modified);

        var result = sut.GetMostSignificant();

        Assert.Equal(modified, result);
    }

    [Fact]
    public void CombineWith_ShouldModifyChecksum()
    {
        var sut = 0d.FromUnixEpochTime().GetCacheValidator();
        var original = sut.ToString();

        var result = sut.CombineWith(Convertible.GetBytes(1234567890));

        Assert.Same(sut, result);
        Assert.NotEqual(original, sut.ToString());
        TestOutput.WriteLine(sut.ToString());
    }

    [Fact]
    public void Constructor_ShouldCombineChecksum_WhenMethodIsCombined()
    {
        var created = 0d.FromUnixEpochTime();
        var modified = created.AddDays(7);
        var entity = new EntityInfo(created, modified, Convertible.GetBytes(1234567890));
        var unaltered = new CacheValidator(entity, () => HashFactory.CreateFnv128());

        var sut = new CacheValidator(entity, () => HashFactory.CreateFnv128(), EntityDataIntegrityMethod.Combined);

        Assert.Equal(EntityDataIntegrityMethod.Combined, sut.Method);
        Assert.NotEqual(unaltered.ToString(), sut.ToString());
    }

    [Fact]
    public void Constructor_ShouldThrowInvalidEnumArgumentException_WhenMethodIsInvalid()
    {
        var entity = new EntityInfo(0d.FromUnixEpochTime(), 0d.FromUnixEpochTime().AddDays(7), Convertible.GetBytes(1234567890));

        Assert.Throws<InvalidEnumArgumentException>(() => new CacheValidator(entity, () => HashFactory.CreateFnv128(), (EntityDataIntegrityMethod)int.MaxValue));
    }

    [Theory]
    [InlineData(EntityDataIntegrityMethod.Unaltered, 1, 2, "d228cb690f1a8caf78912b704e4a1344")]
    [InlineData(EntityDataIntegrityMethod.Unaltered, 1, 1, "d228cb690f1a8caf78912b704e4a1344")]
    [InlineData(EntityDataIntegrityMethod.Unaltered, 1, 0, "d228cb690f1a8caf78912b704e4a1344")]
    [InlineData(EntityDataIntegrityMethod.Timestamp, 1, 2, "8c3ba70f266b39256ed13b733938e544")]
    [InlineData(EntityDataIntegrityMethod.Timestamp, 1, 1, "d9b5c5bf626b39245f76a4e64e3acae5")]
    [InlineData(EntityDataIntegrityMethod.Timestamp, 2, 2, "295e6b2928ad58b960eaa3d7558faea9")]
    [InlineData(EntityDataIntegrityMethod.Timestamp, 1, 0, "009275faa96b3bc831c71f8a7c63175a")]
    [InlineData(EntityDataIntegrityMethod.Combined, 1, 2, "fa005fdef9d66405dbb1d0bb1e767539")]
    [InlineData(EntityDataIntegrityMethod.Combined, 1, 1, "d8745e595614d5294084b468c600d2d4")]
    [InlineData(EntityDataIntegrityMethod.Combined, 2, 2, "690fa43eabe79bfb3aad1d796f1bb348")]
    [InlineData(EntityDataIntegrityMethod.Combined, 1, 0, "3ff1864eb4d299b7579b63c57e6bb437")]
    public void Constructor_ShouldProduceExpectedChecksum_ForMethod(EntityDataIntegrityMethod method, int createdDay, int modifiedDay, string expected)
    {
        // the expected values are FNV-1a (128-bit) of the ticks of both timestamps, followed by FNV-1a (64-bit) of the content when combined; they were calculated independently of this library
        Assert.Equal(expected, CreateValidator(createdDay, modifiedDay, new byte[] { 1 }, method).ToString());
    }

    [Theory]
    [InlineData(EntityDataIntegrityMethod.Timestamp)]
    [InlineData(EntityDataIntegrityMethod.Combined)]
    public void Constructor_ShouldDistinguishTimestamps_WhenMethodUsesTimestamps(EntityDataIntegrityMethod method)
    {
        var timestamps = new[] { (1, 1), (2, 2), (1, 2), (2, 1), (1, 0), (2, 0) }; // equal, swapped and missing timestamps

        var checksums = timestamps.Select(t => CreateValidator(t.Item1, t.Item2, new byte[] { 1 }, method).ToString()).ToList();

        Assert.Equal(timestamps.Length, checksums.Distinct().Count());
    }

    [Theory]
    [InlineData(2)]
    [InlineData(1)]
    [InlineData(0)]
    public void Constructor_ShouldDistinguishContent_WhenMethodIsCombinedAndTimestampsAreUnchanged(int modifiedDay)
    {
        var contents = new[] { null, new byte[] { 1 }, new byte[] { 2 }, new byte[] { 1, 2 }, new byte[] { 2, 1 } };

        var checksums = contents.Select(content => CreateValidator(1, modifiedDay, content, EntityDataIntegrityMethod.Combined).ToString()).ToList();

        Assert.Equal(contents.Length, checksums.Distinct().Count());
    }

    [Theory]
    [InlineData(EntityDataIntegrityValidation.Unspecified, null)]
    [InlineData(EntityDataIntegrityValidation.Weak, null)]
    [InlineData(EntityDataIntegrityValidation.Strong, null)]
    [InlineData(EntityDataIntegrityValidation.Unspecified, new byte[0])]
    [InlineData(EntityDataIntegrityValidation.Weak, new byte[0])]
    [InlineData(EntityDataIntegrityValidation.Strong, new byte[0])]
    public void CombineWith_ShouldKeepChecksumAndValidation_WhenAdditionalChecksumIsNullOrEmpty(EntityDataIntegrityValidation validation, byte[] additionalChecksum)
    {
        var sut = CreateValidator(1, 2, new byte[] { 1 }, EntityDataIntegrityMethod.Unaltered, validation);

        Assert.Same(sut, sut.CombineWith(additionalChecksum));
        Assert.Equal("d228cb690f1a8caf78912b704e4a1344", sut.ToString());
        Assert.Equal(validation, sut.Validation);
    }

    [Theory]
    [InlineData(EntityDataIntegrityValidation.Unspecified)]
    [InlineData(EntityDataIntegrityValidation.Weak)]
    [InlineData(EntityDataIntegrityValidation.Strong)]
    public void CombineWith_ShouldChangeChecksumAndKeepValidation_WhenAdditionalChecksumHasContent(EntityDataIntegrityValidation validation)
    {
        var sut = CreateValidator(1, 2, new byte[] { 1 }, EntityDataIntegrityMethod.Unaltered, validation);

        sut.CombineWith(new byte[] { 2 });

        Assert.Equal("08809458dbab1be95aa073305525b722", sut.ToString());
        Assert.Equal(validation, sut.Validation);
    }

    private static CacheValidator CreateValidator(int createdDay, int modifiedDay, byte[] content, EntityDataIntegrityMethod method, EntityDataIntegrityValidation validation = EntityDataIntegrityValidation.Weak)
    {
        var origin = new DateTime(2024, 1, 1, 3, 4, 5, DateTimeKind.Utc);
        var modified = modifiedDay == 0 ? (DateTime?)null : origin.AddDays(modifiedDay);
        return new CacheValidator(new EntityInfo(origin.AddDays(createdDay), modified, content, validation), () => HashFactory.CreateFnv128(), method);
    }
}
