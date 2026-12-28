using System.Collections.Generic;
using Cuemon.Extensions;
using Cuemon.Extensions.Data.Integrity;
using Cuemon.Security;
using Codebelt.Extensions.Xunit;
using Xunit;

namespace Cuemon.Data.Integrity;

public class ChecksumBuilderTest : Test
{
    public ChecksumBuilderTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void Equals_ShouldReturnTrue_WhenSameChecksum()
    {
        var first = 0d.FromUnixEpochTime().GetCacheValidator();
        _ = first.Checksum;
        var second = first.Clone();

        Assert.True(first.Equals(second));
    }

    [Fact]
    public void Equals_ShouldReturnFalse_WhenDifferentChecksum()
    {
        var timestamp = 0d.FromUnixEpochTime();
        var first = timestamp.GetCacheValidator(timestamp, new byte[] { 1 });
        var second = timestamp.GetCacheValidator(timestamp, new byte[] { 2 });

        Assert.NotEqual(first.Checksum.GetBytes(), second.Checksum.GetBytes());
        Assert.False(first.Equals(second));
    }

    [Fact]
    public void Equals_ShouldReturnFalse_WhenIdenticalChecksumsAreComputedIndependently()
    {
        var first = 0d.FromUnixEpochTime().GetCacheValidator(); // a timestamp is not part of the checksum unless the method says so
        var second = 1d.FromUnixEpochTime().GetCacheValidator();

        Assert.Equal(first.Checksum.GetBytes(), second.Checksum.GetBytes());
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.False(first.Equals(second));
    }

    [Fact]
    public void GetHashCode_ShouldReturnConsistentValue()
    {
        var sut = 0d.FromUnixEpochTime().GetCacheValidator();

        var first = sut.GetHashCode();
        var second = sut.GetHashCode();

        Assert.Equal(first, second);
    }

    [Fact]
    public void ToString_ShouldReturnHexString()
    {
        var sut = 0d.FromUnixEpochTime().GetCacheValidator();
        var result = sut.ToString();

        Assert.False(string.IsNullOrWhiteSpace(result));
        Assert.Matches("^[0-9a-f]+$", result);
        TestOutput.WriteLine(result);
    }

    [Fact]
    public void Equals_ShouldReturnFalse_WhenObjectIsNotChecksumBuilder()
    {
        var sut = 0d.FromUnixEpochTime().GetCacheValidator();

        Assert.False(sut.Equals(new object()));
    }

    [Fact]
    public void Equals_ShouldReturnFalse_WhenDifferentChecksumsHaveTheSameHashCode()
    {
        var first = new ChecksumBuilder(new byte[] { 1 }, () => new CollidingHash());
        var second = new ChecksumBuilder(new byte[] { 2 }, () => new CollidingHash());

        Assert.Equal(first.Checksum.GetHashCode(), second.Checksum.GetHashCode());
        Assert.NotEqual(first.Checksum.GetBytes(), second.Checksum.GetBytes());

        Assert.False(first.Equals(second));
        Assert.False(second.Equals(first));
        Assert.False(first.Equals((object)second));
        Assert.False(EqualityComparer<ChecksumBuilder>.Default.Equals(first, second));
    }

    [Fact]
    public void Equals_ShouldFindTheExactInstance_WhenListContainsCollidingHashCodes()
    {
        var first = new ChecksumBuilder(new byte[] { 1 }, () => new CollidingHash());
        var second = new ChecksumBuilder(new byte[] { 2 }, () => new CollidingHash());

        Assert.Equal(1, new List<ChecksumBuilder> { first, second }.IndexOf(second));
    }

    [Fact]
    public void Equals_ShouldReturnFalse_WhenCacheValidatorIsCombinedWithAdditionalChecksum()
    {
        var first = new CacheValidator(new EntityInfo(0d.FromUnixEpochTime()), () => new CollidingHash());
        _ = first.Checksum;
        var second = first.Clone();

        Assert.True(first.Equals(second));

        second.CombineWith(new byte[] { 1 });

        Assert.NotEqual(first.Checksum.GetBytes(), second.Checksum.GetBytes());
        Assert.False(first.Equals(second));
        Assert.False(second.Equals(first));
    }

    [Fact]
    public void Equals_ShouldReturnFalse_WhenComparedToNull()
    {
        var sut = new ChecksumBuilder(() => HashFactory.CreateFnv128());

        Assert.False(sut.Equals((ChecksumBuilder)null));
        Assert.False(sut.Equals((object)null));
    }

    [Fact]
    public void Equals_ShouldBeReflexiveSymmetricAndTransitive_WhenChecksumIsShared()
    {
        var first = 0d.FromUnixEpochTime().GetCacheValidator();
        _ = first.Checksum;
        var second = first.Clone();
        var third = second.Clone();

        Assert.True(first.Equals(first));
        Assert.True(first.Equals(second));
        Assert.True(second.Equals(first));
        Assert.True(second.Equals(third));
        Assert.True(first.Equals(third));
        Assert.True(first.Equals((object)third));
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.Equal(first.GetHashCode(), third.GetHashCode());
        Assert.Single(new HashSet<ChecksumBuilder> { first, second, third });
    }

    [Fact]
    public void Equals_ShouldReturnFalse_WhenClonedBeforeChecksumIsComputed()
    {
        var first = 0d.FromUnixEpochTime().GetCacheValidator();
        var second = first.Clone(); // the checksum is computed on demand, hence each instance computes its own

        Assert.False(first.Equals(second));
        Assert.False(first.Equals(second)); // the outcome is the same once both checksums are computed
        Assert.Equal(first.Checksum.GetBytes(), second.Checksum.GetBytes());
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
    }

    [Fact]
    public void Equals_ShouldReturnFalse_WhenClonesAreCombinedWithIdenticalChecksums()
    {
        var first = 0d.FromUnixEpochTime().GetCacheValidator();
        _ = first.Checksum;
        var second = first.Clone();

        Assert.True(first.Equals(second));

        first.CombineWith(new byte[] { 1 });
        second.CombineWith(new byte[] { 1 });

        Assert.Equal(first.Checksum.GetBytes(), second.Checksum.GetBytes());
        Assert.False(first.Equals(second));
    }

    [Fact]
    public void GetHashCode_ShouldChange_WhenCombinedWithAdditionalChecksum()
    {
        var sut = new ChecksumBuilder(() => HashFactory.CreateFnv128());
        var set = new HashSet<ChecksumBuilder> { sut };
        var before = sut.GetHashCode();

        Assert.Contains(sut, set);

        sut.CombineWith(new byte[] { 1 });

        Assert.NotEqual(before, sut.GetHashCode());
        Assert.False(set.Contains(sut)); // a builder must not be altered while it serves as a key
    }

    private sealed class CollidingHash : Hash
    {
        public override HashResult ComputeHash(byte[] input)
        {
            return new CollidingHashResult(input);
        }

        protected override void EndianInitializer(EndianOptions options)
        {
        }
    }

    private sealed class CollidingHashResult : HashResult
    {
        public CollidingHashResult(byte[] input) : base(input)
        {
        }

        public override int GetHashCode()
        {
            return 42;
        }
    }
}
