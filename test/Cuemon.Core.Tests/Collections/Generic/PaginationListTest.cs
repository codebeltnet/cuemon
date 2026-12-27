using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using Codebelt.Extensions.Xunit;
using Cuemon.Extensions.Collections.Generic;
using Xunit;

namespace Cuemon.Collections.Generic;

/// <summary>
/// Tests for the <see cref="PaginationList{T}"/> snapshot contract and its distinction from <see cref="PaginationEnumerable{T}"/>.
/// </summary>
public class PaginationListTest : Test
{
    public PaginationListTest(ITestOutputHelper output) : base(output)
    {
    }

    [Fact]
    public void Ctor_ShouldSnapshotPage_WhenSourceIsClearedAfterConstruction()
    {
        var source = new List<int> { 1, 2, 3 };

        var page = new PaginationList<int>(source, () => source.Count);

        source.Clear();

        Assert.Equal(1, page.PageCount);
        Assert.Equal(3, page.TotalElementCount);
        Assert.True(page.FirstPage);
        Assert.True(page.LastPage);
        Assert.False(page.HasPreviousPage);
        Assert.False(page.HasNextPage);
        AssertConsistentSnapshot(page, 1, 2, 3);
    }

    [Fact]
    public void Ctor_ShouldSnapshotIntermediatePage_WhenSourceIsClearedAfterConstruction()
    {
        var source = new List<int> { 10, 20, 30, 40, 50 };

        var page = new PaginationList<int>(source, () => source.Count, setup =>
        {
            setup.PageSize = 2;
            setup.PageNumber = 2;
        });

        source.Clear();

        Assert.Equal(3, page.PageCount);
        Assert.Equal(5, page.TotalElementCount);
        Assert.False(page.FirstPage);
        Assert.False(page.LastPage);
        Assert.True(page.HasPreviousPage);
        Assert.True(page.HasNextPage);
        AssertConsistentSnapshot(page, 30, 40);
    }

    [Fact]
    public void Ctor_ShouldSnapshotPage_WhenSourceIsModifiedAfterConstruction()
    {
        var source = new List<int> { 1, 2, 3, 4, 5 };

        var page = new PaginationList<int>(source, () => source.Count, setup =>
        {
            setup.PageSize = 3;
            setup.PageNumber = 1;
        });

        source[0] = 99;
        source[1] = 100;
        source.RemoveAt(2);

        Assert.Equal(2, page.PageCount);
        Assert.Equal(5, page.TotalElementCount);
        AssertConsistentSnapshot(page, 1, 2, 3);
    }

    [Fact]
    public void Ctor_ShouldSnapshotPage_WhenElementsAreAddedAfterConstruction()
    {
        var partialSource = new List<int> { 10, 20 };
        var partialPage = new PaginationList<int>(partialSource, () => partialSource.Count, setup =>
        {
            setup.PageSize = 5;
            setup.PageNumber = 1;
        });

        partialSource.Add(30);
        partialSource.Add(40);
        partialSource.Add(50);

        Assert.Equal(1, partialPage.PageCount);
        Assert.Equal(2, partialPage.TotalElementCount);
        AssertConsistentSnapshot(partialPage, 10, 20);

        var emptySource = new List<int>();
        var emptyPage = new PaginationList<int>(emptySource, () => emptySource.Count, setup =>
        {
            setup.PageSize = 5;
            setup.PageNumber = 1;
        });

        emptySource.Add(1);
        emptySource.Add(2);

        Assert.Equal(0, emptyPage.PageCount);
        Assert.Equal(0, emptyPage.TotalElementCount);
        AssertConsistentSnapshot(emptyPage);
    }

    [Fact]
    public void Ctor_ShouldMaterializeExactlyOnce_WhenEnumeratedRepeatedly()
    {
        var observable = new ObservableEnumerable<int>(Enumerable.Range(1, 10));

        var page = new PaginationList<int>(observable, () => 10, setup =>
        {
            setup.PageSize = 3;
            setup.PageNumber = 2;
        });

        Assert.Equal(1, observable.GetEnumeratorCount);
        Assert.Equal(6, observable.YieldCount);

        AssertConsistentSnapshot(page, 4, 5, 6);
        AssertConsistentSnapshot(page, 4, 5, 6);

        Assert.Equal(1, observable.GetEnumeratorCount);
        Assert.Equal(6, observable.YieldCount);
    }

    [Fact]
    public void Ctor_ShouldSupportSinglePassEnumerable()
    {
        var singlePass = new SinglePassEnumerable<string>(new[] { "a", "b", "c", "d", "e" });

        var page = new PaginationList<string>(singlePass, () => 5, setup =>
        {
            setup.PageSize = 2;
            setup.PageNumber = 2;
        });

        AssertConsistentSnapshot(page, "c", "d");
        AssertConsistentSnapshot(page, "c", "d");
    }

    [Fact]
    public void Ctor_ShouldSupportDestructiveEnumerable()
    {
        var queue = new Queue<int>(new[] { 100, 200, 300, 400 });

        var page = new PaginationList<int>(DrainQueue(queue), () => 4, setup =>
        {
            setup.PageSize = 2;
            setup.PageNumber = 1;
        });

        Assert.Equal(2, queue.Count);
        AssertConsistentSnapshot(page, 100, 200);
        AssertConsistentSnapshot(page, 100, 200);
        Assert.Equal(2, queue.Count);
    }

    [Fact]
    public void Ctor_ShouldExecuteSideEffectsExactlyOnce_WhenSourceIsLazySideEffecting()
    {
        var log = new List<int>();

        var page = new PaginationList<int>(SideEffectingSequence(Enumerable.Range(1, 6), log), () => 6, setup =>
        {
            setup.PageSize = 2;
            setup.PageNumber = 2;
        });

        Assert.Equal(new[] { 1, 2, 3, 4 }, log);

        log.Clear();

        AssertConsistentSnapshot(page, 3, 4);
        AssertConsistentSnapshot(page, 3, 4);
        Assert.Empty(log);
    }

    [Fact]
    public void Ctor_ShouldPreserveEmptyAndNullSources()
    {
        var emptyPage = new PaginationList<int>(Array.Empty<int>(), () => 0);

        Assert.Equal(0, emptyPage.PageCount);
        Assert.Equal(0, emptyPage.TotalElementCount);
        Assert.True(emptyPage.FirstPage);
        Assert.False(emptyPage.LastPage);
        Assert.False(emptyPage.HasPreviousPage);
        Assert.False(emptyPage.HasNextPage);
        AssertConsistentSnapshot(emptyPage);
        Assert.Throws<ArgumentOutOfRangeException>(() => emptyPage[0]);

        var nullPage = new PaginationList<int>(null, () => 0);

        Assert.Equal(0, nullPage.PageCount);
        Assert.Equal(0, nullPage.TotalElementCount);
        Assert.True(nullPage.FirstPage);
        Assert.False(nullPage.LastPage);
        Assert.False(nullPage.HasPreviousPage);
        Assert.False(nullPage.HasNextPage);
        AssertConsistentSnapshot(nullPage);
        Assert.Throws<ArgumentOutOfRangeException>(() => nullPage[0]);
    }

    [Fact]
    public void Ctor_ShouldPreserveSingleElementPage()
    {
        var source = new List<int> { 42 };

        var page = new PaginationList<int>(source, () => source.Count);

        source.Clear();

        Assert.Equal(1, page.PageCount);
        Assert.Equal(1, page.TotalElementCount);
        Assert.True(page.FirstPage);
        Assert.True(page.LastPage);
        Assert.False(page.HasPreviousPage);
        Assert.False(page.HasNextPage);
        AssertConsistentSnapshot(page, 42);
        Assert.Throws<ArgumentOutOfRangeException>(() => page[-1]);
        Assert.Throws<ArgumentOutOfRangeException>(() => page[1]);
    }

    [Fact]
    public void Ctor_ShouldPreserveFirstIntermediateAndPartiallyPopulatedFinalPages()
    {
        var source = new List<int> { 10, 20, 30, 40, 50, 60, 70 };

        var first = new PaginationList<int>(source, () => source.Count, setup =>
        {
            setup.PageSize = 3;
            setup.PageNumber = 1;
        });
        var middle = new PaginationList<int>(source, () => source.Count, setup =>
        {
            setup.PageSize = 3;
            setup.PageNumber = 2;
        });
        var final = new PaginationList<int>(source, () => source.Count, setup =>
        {
            setup.PageSize = 3;
            setup.PageNumber = 3;
        });

        source.Clear();

        Assert.Equal(3, first.PageCount);
        Assert.Equal(7, first.TotalElementCount);
        Assert.True(first.FirstPage);
        Assert.False(first.LastPage);
        Assert.False(first.HasPreviousPage);
        Assert.True(first.HasNextPage);
        AssertConsistentSnapshot(first, 10, 20, 30);

        Assert.Equal(3, middle.PageCount);
        Assert.Equal(7, middle.TotalElementCount);
        Assert.False(middle.FirstPage);
        Assert.False(middle.LastPage);
        Assert.True(middle.HasPreviousPage);
        Assert.True(middle.HasNextPage);
        AssertConsistentSnapshot(middle, 40, 50, 60);

        Assert.Equal(3, final.PageCount);
        Assert.Equal(7, final.TotalElementCount);
        Assert.False(final.FirstPage);
        Assert.True(final.LastPage);
        Assert.True(final.HasPreviousPage);
        Assert.False(final.HasNextPage);
        AssertConsistentSnapshot(final, 70);
    }

    [Fact]
    public void Ctor_ShouldReturnEmptySnapshot_WhenRequestedPageIsBeyondFinalPage()
    {
        var source = new List<int> { 1, 2, 3, 4, 5 };

        var page = new PaginationList<int>(source, () => source.Count, setup =>
        {
            setup.PageSize = 3;
            setup.PageNumber = 5;
        });

        source.AddRange(Enumerable.Range(6, 20));

        Assert.Equal(2, page.PageCount);
        Assert.Equal(5, page.TotalElementCount);
        Assert.False(page.FirstPage);
        Assert.False(page.LastPage);
        Assert.False(page.HasPreviousPage);
        Assert.False(page.HasNextPage);
        AssertConsistentSnapshot(page);
        Assert.Throws<ArgumentOutOfRangeException>(() => page[0]);
    }

    [Fact]
    public void Ctor_ShouldPreserveOrderDuplicateValuesAndNullElements()
    {
        var source = new List<string> { "beta", null, "alpha", "beta", null, "alpha" };

        var page = new PaginationList<string>(source, () => source.Count, setup =>
        {
            setup.PageSize = 6;
            setup.PageNumber = 1;
        });

        source.Clear();

        AssertConsistentSnapshot(page, "beta", null, "alpha", "beta", null, "alpha");
    }

    [Fact]
    public void Ctor_ShouldPreserveElementReferenceIdentityWithoutDeepCloning()
    {
        var first = new StringBuilder("one");
        var second = new StringBuilder("two");
        var source = new List<StringBuilder> { first, second };

        var page = new PaginationList<StringBuilder>(source, () => source.Count);

        source.Clear();
        first.Append("-mutated");

        Assert.Equal(2, page.Count);
        Assert.Same(first, page[0]);
        Assert.Same(second, page[1]);
        Assert.Equal("one-mutated", page[0].ToString());

        var enumerated = EnumerateAsPaginationList(page);
        Assert.Equal(2, enumerated.Count);
        Assert.Same(first, enumerated[0]);
        Assert.Same(second, enumerated[1]);
    }

    [Fact]
    public void Ctor_ShouldPreserveValidationAndTotalElementCounterSemantics()
    {
        var observable = new ObservableEnumerable<int>(new[] { 1, 2, 3 });

        var nullCounterException = Assert.Throws<ArgumentNullException>(() => new PaginationList<int>(observable, null));
        Assert.Equal("totalElementCounter", nullCounterException.ParamName);
        Assert.Equal(0, observable.GetEnumeratorCount);

        var counterInvocations = 0;
        var page = new PaginationList<int>(observable, () =>
        {
            counterInvocations++;
            return 3;
        });

        Assert.Equal(1, counterInvocations);
        Assert.Equal(1, page.PageCount);
        Assert.Equal(3, page.TotalElementCount);
        Assert.True(page.FirstPage);
        Assert.True(page.LastPage);
        Assert.False(page.HasPreviousPage);
        Assert.False(page.HasNextPage);
        AssertConsistentSnapshot(page, 1, 2, 3);
        Assert.Equal(1, counterInvocations);

        var failingCounterSource = new ObservableEnumerable<int>(new[] { 1, 2, 3 });
        Assert.Throws<InvalidOperationException>(() => new PaginationList<int>(failingCounterSource, () => throw new InvalidOperationException("counter failed")));
        Assert.Equal(0, failingCounterSource.GetEnumeratorCount);

        var failingSetupCounterInvocations = 0;
        var failingSetupSource = new ObservableEnumerable<int>(new[] { 1, 2, 3 });
        Assert.Throws<InvalidOperationException>(() => new PaginationList<int>(
            failingSetupSource,
            () =>
            {
                failingSetupCounterInvocations++;
                return 3;
            },
            _ => throw new InvalidOperationException("setup failed")));
        Assert.Equal(0, failingSetupCounterInvocations);
        Assert.Equal(0, failingSetupSource.GetEnumeratorCount);
    }

    [Fact]
    public void PageSource_ShouldExposeReadOnlyMaterializedSnapshot_InDerivedPaginationList()
    {
        var source = new List<int> { 7, 8, 9 };
        var page = new InspectablePaginationList<int>(source, () => source.Count);

        source.Clear();

        var exposed = page.ExposedPageSource;
        Assert.Null(exposed as List<int>);
        Assert.Null(exposed as int[]);

        if (exposed is IList<int> listView)
        {
            Assert.True(listView.IsReadOnly);
            Assert.Throws<NotSupportedException>(() => listView.Add(10));
            Assert.Throws<NotSupportedException>(() => listView.Clear());
            Assert.Throws<NotSupportedException>(() => listView[0] = 99);
        }

        var items = new List<int>();
        foreach (var item in exposed)
        {
            items.Add(item);
        }

        Assert.Equal(new[] { 7, 8, 9 }, items);
        AssertConsistentSnapshot(page, 7, 8, 9);
    }

    [Fact]
    public void ToPaginationList_ShouldReturnConsistentMaterializedSnapshot()
    {
        var source = new List<int> { 1, 2, 3, 4, 5 };

        var page = source.ToPaginationList(() => source.Count, setup =>
        {
            setup.PageSize = 2;
            setup.PageNumber = 2;
        });

        source.Clear();

        Assert.Equal(3, page.PageCount);
        Assert.Equal(5, page.TotalElementCount);
        AssertConsistentSnapshot(page, 3, 4);
    }

    [Fact]
    public void PaginationEnumerable_ShouldRemainDeferredAndNotSnapshot()
    {
        var backing = new List<int> { 1, 2, 3 };
        var observable = new ObservableEnumerable<int>(backing);
        var counterInvocations = 0;

        var page = new PaginationEnumerable<int>(observable, () =>
        {
            counterInvocations++;
            return backing.Count;
        });

        Assert.Equal(1, counterInvocations);
        Assert.Equal(0, observable.GetEnumeratorCount);
        Assert.Equal(0, observable.YieldCount);

        Assert.Equal(new[] { 1, 2, 3 }, EnumerateAsPaginationEnumerable(page));
        Assert.Equal(1, observable.GetEnumeratorCount);

        backing[1] = 20;
        backing.Add(4);

        Assert.Equal(new[] { 1, 20, 3, 4 }, EnumerateAsPaginationEnumerable(page));
        Assert.Equal(2, observable.GetEnumeratorCount);

        backing.Clear();

        Assert.Empty(EnumerateAsPaginationEnumerable(page));
        Assert.Equal(3, observable.GetEnumeratorCount);
        Assert.Equal(1, counterInvocations);

        var extensionBacking = new List<int> { 10, 20 };
        var extensionPage = extensionBacking.ToPagination(() => extensionBacking.Count);
        extensionBacking.Clear();
        Assert.Empty(EnumerateAsPaginationEnumerable(extensionPage));
    }

    [Fact]
    public void Ctor_ShouldNotRetainOriginalSourceAfterMaterialization()
    {
        var created = CreatePageWithCollectibleSource();

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.False(created.SourceRef.IsAlive);
        AssertConsistentSnapshot(created.Page, 3, 4);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (PaginationList<int> Page, WeakReference SourceRef) CreatePageWithCollectibleSource()
    {
        var source = new List<int> { 1, 2, 3, 4 };
        var page = new PaginationList<int>(source, () => source.Count, setup =>
        {
            setup.PageSize = 2;
            setup.PageNumber = 2;
        });
        return (page, new WeakReference(source));
    }

    private static void AssertConsistentSnapshot<T>(PaginationList<T> page, params T[] expected)
    {
        Assert.Equal(expected.Length, page.Count);
        Assert.Equal(expected.Length, ((IReadOnlyCollection<T>)page).Count);
        Assert.Equal(expected.Length, ((IReadOnlyList<T>)page).Count);

        IReadOnlyList<T> readOnlyList = page;
        for (var i = 0; i < expected.Length; i++)
        {
            Assert.Equal(expected[i], page[i]);
            Assert.Equal(expected[i], readOnlyList[i]);
        }

        Assert.Equal(expected, EnumerateAsPaginationList(page));
        Assert.Equal(expected, EnumerateAsPaginationEnumerable(page));
        Assert.Equal(expected, EnumerateAsReadOnlyList(page));
        Assert.Equal(expected, EnumerateAsReadOnlyCollection(page));
        Assert.Equal(expected, EnumerateAsGenericEnumerable(page));

        var expectedObjects = new object[expected.Length];
        for (var i = 0; i < expected.Length; i++)
        {
            expectedObjects[i] = expected[i];
        }
        Assert.Equal(expectedObjects, EnumerateAsNonGenericEnumerable(page));
    }

    private static List<T> EnumerateAsPaginationList<T>(PaginationList<T> page)
    {
        var items = new List<T>();
        foreach (var item in page)
        {
            items.Add(item);
        }
        return items;
    }

    private static List<T> EnumerateAsPaginationEnumerable<T>(PaginationEnumerable<T> page)
    {
        var items = new List<T>();
        foreach (var item in page)
        {
            items.Add(item);
        }
        return items;
    }

    private static List<T> EnumerateAsReadOnlyList<T>(IReadOnlyList<T> page)
    {
        var items = new List<T>();
        foreach (var item in page)
        {
            items.Add(item);
        }
        return items;
    }

    private static List<T> EnumerateAsReadOnlyCollection<T>(IReadOnlyCollection<T> page)
    {
        var items = new List<T>();
        foreach (var item in page)
        {
            items.Add(item);
        }
        return items;
    }

    private static List<T> EnumerateAsGenericEnumerable<T>(IEnumerable<T> page)
    {
        var items = new List<T>();
        foreach (var item in page)
        {
            items.Add(item);
        }
        return items;
    }

    private static List<object> EnumerateAsNonGenericEnumerable(IEnumerable page)
    {
        var items = new List<object>();
        foreach (var item in page)
        {
            items.Add(item);
        }
        return items;
    }

    private static IEnumerable<int> DrainQueue(Queue<int> queue)
    {
        while (queue.Count > 0)
        {
            yield return queue.Dequeue();
        }
    }

    private static IEnumerable<int> SideEffectingSequence(IEnumerable<int> source, List<int> log)
    {
        foreach (var item in source)
        {
            log.Add(item);
            yield return item;
        }
    }

    private sealed class ObservableEnumerable<T> : IEnumerable<T>
    {
        private readonly IEnumerable<T> _inner;

        public ObservableEnumerable(IEnumerable<T> inner)
        {
            _inner = inner;
        }

        public int GetEnumeratorCount { get; private set; }

        public int YieldCount { get; private set; }

        public IEnumerator<T> GetEnumerator()
        {
            GetEnumeratorCount++;
            foreach (var item in _inner)
            {
                YieldCount++;
                yield return item;
            }
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }

    private sealed class SinglePassEnumerable<T> : IEnumerable<T>
    {
        private readonly IEnumerable<T> _inner;
        private bool _enumerated;

        public SinglePassEnumerable(IEnumerable<T> inner)
        {
            _inner = inner;
        }

        public IEnumerator<T> GetEnumerator()
        {
            if (_enumerated)
            {
                throw new InvalidOperationException("Sequence can only be enumerated once.");
            }
            _enumerated = true;
            return _inner.GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }

    private sealed class InspectablePaginationList<T> : PaginationList<T>
    {
        public InspectablePaginationList(IEnumerable<T> source, Func<int> totalElementCounter, Action<PaginationOptions> setup = null)
            : base(source, totalElementCounter, setup)
        {
        }

        public IEnumerable<T> ExposedPageSource => PageSource;
    }
}
