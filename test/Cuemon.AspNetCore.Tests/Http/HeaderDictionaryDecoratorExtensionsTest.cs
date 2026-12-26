using System;
using System.Collections;
using System.Collections.Generic;
using System.Net.Http;
using Codebelt.Extensions.Xunit;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;
using Xunit;

namespace Cuemon.AspNetCore.Http;
public class HeaderDictionaryDecoratorExtensionsTest : Test
{
    public HeaderDictionaryDecoratorExtensionsTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void AddRange_ShouldAddOnlyMissingHeaders_WhenPredicateIsNotSpecified()
    {
        var target = new HeaderDictionary { { "X-Existing", "1" } };
        var source = new HeaderDictionary
        {
            { "X-New", "3" }
        };

        var sut = Decorator.Enclose<IHeaderDictionary>(target).AddRange(source);

        Assert.Same(target, sut);
        Assert.Equal("1", target["X-Existing"]);
        Assert.Equal("3", target["X-New"]);
    }

    [Fact]
    public void AddOrUpdateHeader_ShouldSanitizeControlCharacters()
    {
        var sut = new HeaderDictionary();
        var decorator = Decorator.Enclose<IHeaderDictionary>(sut);

        decorator.AddOrUpdateHeader("X-Test", new StringValues("value\r\n"), useAsciiEncodingConversion: false);

        Assert.Equal("value", sut["X-Test"]);
    }

    [Fact]
    public void AddOrUpdateHeaders_ShouldIgnoreNullArguments_AndCopyResponseHeaders()
    {
        var sut = new HeaderDictionary();
        var response = new HttpResponseMessage();
        response.Headers.Add("X-Test", new[] { "one", "two" });

        HeaderDictionaryDecoratorExtensions.AddOrUpdateHeaders(null, response.Headers);
        Decorator.Enclose<IHeaderDictionary>(sut).AddOrUpdateHeaders(null);
        Decorator.Enclose<IHeaderDictionary>(sut).AddOrUpdateHeaders(response.Headers);

        Assert.Equal("one,two", sut["X-Test"]);
    }

    [Fact]
    public void AddRange_ShouldKeepExistingHeader_WhenValueIsDifferent()
    {
        var target = new HeaderDictionary { { "X-Existing", "1" } };
        var source = new HeaderDictionary { { "x-existing", "2" }, { "X-New", "3" } };

        Decorator.Enclose<IHeaderDictionary>(target).AddRange(source);

        Assert.Equal("1", target["X-Existing"]);
        Assert.Equal("3", target["X-New"]);
    }

    [Fact]
    public void AddRange_ShouldPreserveMultiValueAndEmptyHeaders_AndAddMissingMultiValueAndEmptyHeaders()
    {
        var target = new HeaderDictionary
        {
            { "X-Multi", new StringValues(new[] { "a", "b" }) },
            { "X-Empty", "" }
        };
        var source = new HeaderDictionary
        {
            { "x-multi", new StringValues(new[] { "c", "d" }) },
            { "x-empty", "override" },
            { "X-New-Multi", new StringValues(new[] { "x", "y" }) },
            { "X-New-Empty", "" }
        };

        Decorator.Enclose<IHeaderDictionary>(target).AddRange(source);

        Assert.Equal(new StringValues(new[] { "a", "b" }), target["X-Multi"]);
        Assert.Equal(new StringValues(""), target["X-Empty"]);
        Assert.Equal(new StringValues(new[] { "x", "y" }), target["X-New-Multi"]);
        Assert.Equal(new StringValues(""), target["X-New-Empty"]);
    }

    [Fact]
    public void AddRange_ShouldSkipDuplicateKeysWithinSourceSequence()
    {
        var target = new HeaderDictionary();
        var source = new DuplicateKeyHeaderDictionary(new[]
        {
            new KeyValuePair<string, StringValues>("X-Dup", "first"),
            new KeyValuePair<string, StringValues>("x-dup", "second"),
            new KeyValuePair<string, StringValues>("X-Other", "value")
        });

        Decorator.Enclose<IHeaderDictionary>(target).AddRange(source);

        Assert.Equal("first", target["X-Dup"]);
        Assert.Equal("value", target["X-Other"]);
    }

    [Fact]
    public void AddRange_ShouldHonorCustomPredicate()
    {
        var target = new HeaderDictionary { { "X-Existing", "1" } };
        var source = new HeaderDictionary { { "X-Allowed", "2" }, { "X-Ignored", "3" } };

        Decorator.Enclose<IHeaderDictionary>(target).AddRange(source, (kvp, _) => kvp.Key == "X-Allowed");

        Assert.Equal("1", target["X-Existing"]);
        Assert.Equal("2", target["X-Allowed"]);
        Assert.False(target.ContainsKey("X-Ignored"));
    }

    [Fact]
    public void AddRange_ShouldThrow_WhenAddingNewHeaderToReadOnlyDictionary_AndNoOpWhenAllHeadersExist()
    {
        var target = new HeaderDictionary { { "X-Existing", "1" } };
        target.IsReadOnly = true;

        Decorator.Enclose<IHeaderDictionary>(target).AddRange(new HeaderDictionary { { "x-existing", "2" } });
        Assert.Equal("1", target["X-Existing"]);

        Assert.Throws<InvalidOperationException>(() =>
            Decorator.Enclose<IHeaderDictionary>(target).AddRange(new HeaderDictionary { { "X-New", "3" } }));
    }

    [Fact]
    public void AddResponseHeaders_ShouldKeepExistingHeader_WhenValueIsDifferent()
    {
        var sut = new NotFoundException();
        sut.Headers["X-Existing"] = "1";

        Decorator.Enclose(sut).AddResponseHeaders(new HeaderDictionary { { "x-existing", "2" }, { "X-New", "3" } });

        Assert.Equal("1", sut.Headers["X-Existing"]);
        Assert.Equal("3", sut.Headers["X-New"]);
    }

    [Fact]
    public void AddResponseHeaders_ShouldPreserveMultiValueAndEmptyHeaders_AndSkipDuplicateSourceKeys()
    {
        var sut = new NotFoundException();
        sut.Headers["X-Multi"] = new StringValues(new[] { "a", "b" });
        sut.Headers["X-Empty"] = "";

        var source = new DuplicateKeyHeaderDictionary(new[]
        {
            new KeyValuePair<string, StringValues>("x-multi", new StringValues(new[] { "c" })),
            new KeyValuePair<string, StringValues>("x-empty", "override"),
            new KeyValuePair<string, StringValues>("X-Dup", "first"),
            new KeyValuePair<string, StringValues>("x-dup", "second")
        });

        Decorator.Enclose(sut).AddResponseHeaders(source);

        Assert.Equal(new StringValues(new[] { "a", "b" }), sut.Headers["X-Multi"]);
        Assert.Equal(new StringValues(""), sut.Headers["X-Empty"]);
        Assert.Equal("first", sut.Headers["X-Dup"]);
    }

    private sealed class DuplicateKeyHeaderDictionary : IHeaderDictionary
    {
        private readonly IList<KeyValuePair<string, StringValues>> _entries;

        public DuplicateKeyHeaderDictionary(IList<KeyValuePair<string, StringValues>> entries)
        {
            _entries = entries;
        }

        public StringValues this[string key]
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public long? ContentLength { get; set; }

        public ICollection<string> Keys => throw new NotSupportedException();

        public ICollection<StringValues> Values => throw new NotSupportedException();

        public int Count => _entries.Count;

        public bool IsReadOnly => true;

        public void Add(string key, StringValues value) => throw new NotSupportedException();

        public void Add(KeyValuePair<string, StringValues> item) => throw new NotSupportedException();

        public void Clear() => throw new NotSupportedException();

        public bool Contains(KeyValuePair<string, StringValues> item) => _entries.Contains(item);

        public bool ContainsKey(string key) => throw new NotSupportedException();

        public void CopyTo(KeyValuePair<string, StringValues>[] array, int arrayIndex) => _entries.CopyTo(array, arrayIndex);

        public IEnumerator<KeyValuePair<string, StringValues>> GetEnumerator() => _entries.GetEnumerator();

        public bool Remove(string key) => throw new NotSupportedException();

        public bool Remove(KeyValuePair<string, StringValues> item) => throw new NotSupportedException();

        public bool TryGetValue(string key, out StringValues value) => throw new NotSupportedException();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
