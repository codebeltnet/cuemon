using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using Cuemon.Collections.Generic;
using Cuemon.Runtime;
using Cuemon.Runtime.Caching;
using Cuemon.Security;

namespace Cuemon.Extensions.Runtime.Caching;
/// <summary>
/// Extension methods for the <see cref="ICacheEnumerable{TKey}"/> interface.
/// </summary>
/// <remarks>
/// A value that is cached by one of the <c>Memoize</c> overloads is identified by the method that the function delegate refers to and by the arguments that it is called with. An array of <see cref="byte"/> is compared by content; any other argument is compared by <see cref="object.Equals(object)"/>. The arguments are kept in the cache for as long as the value is, and should not be altered in the meantime.
/// The target of the function delegate is not part of this identity; hence function delegates that refer to the same method share cached values, also when they are bound to different instances or have captured different variables. State that affects the value should be passed as an argument.
/// </remarks>
public static class CacheEnumerableExtensions
{
    /// <summary>
    /// Represents a cache with a scope of Memoization.
    /// </summary>
    public const string MemoizationScope = "Memoization";

    // only the prime of the 32-bit FNV family is used, not its algorithm: multiplying by it before the next hash code is added makes the order significant and keeps combinations of small integers apart
    private static readonly int FnvPrime = (int)new FowlerNollVo32().Prime;

    /// <summary>
    /// Gets the value for the specified <paramref name="key"/> from the cache, or if the <paramref name="key"/> does not exists, adds a value to the cache using the specified function delegate <paramref name="valueFactory"/>.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="key">The unique identifier for the cache entry.</param>
    /// <param name="dependency">An <see cref="IDependency"/> implementations that monitors changes in the state of the data which a cache entry depends on. If a state change is registered, the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a value for the <paramref name="key"/>.</param>
    /// <returns>The value for the specified <paramref name="key"/>. This will either be the existing value if the <paramref name="key"/> is already in the cache, or the new value returned by <paramref name="valueFactory"/> if the <paramref name="key"/> was not in the cache.</returns>
    public static TResult GetOrAdd<TKey, TResult>(this ICacheEnumerable<TKey> cache, string key, IDependency dependency, Func<TResult> valueFactory)
    {
        return GetOrAdd(cache, key, CacheEntry.NoScope, dependency, valueFactory);
    }

    /// <summary>
    /// Gets the value for the specified <paramref name="key"/> from the cache, or if the <paramref name="key"/> does not exists, adds a value to the cache using the specified function delegate <paramref name="valueFactory"/>.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="key">The unique identifier for the cache entry.</param>
    /// <param name="ns">The optional namespace that provides a scope to the cache. Default is <see cref="CacheEntry.NoScope"/>.</param>
    /// <param name="dependency">An <see cref="IDependency"/> implementations that monitors changes in the state of the data which a cache entry depends on. If a state change is registered, the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a value for the <paramref name="key"/>.</param>
    /// <returns>The value for the specified <paramref name="key"/>. This will either be the existing value if the <paramref name="key"/> is already in the cache, or the new value returned by <paramref name="valueFactory"/> if the <paramref name="key"/> was not in the cache.</returns>
    public static TResult GetOrAdd<TKey, TResult>(this ICacheEnumerable<TKey> cache, string key, string ns, IDependency dependency, Func<TResult> valueFactory)
    {
        return GetOrAdd(cache, key, ns, Arguments.Yield(dependency), valueFactory);
    }

    /// <summary>
    /// Gets the value for the specified <paramref name="key"/> from the cache, or if the <paramref name="key"/> does not exists, adds a value to the cache using the specified function delegate <paramref name="valueFactory"/>.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="key">The unique identifier for the cache entry.</param>
    /// <param name="dependencies">A sequence of <see cref="IDependency"/> implementations that monitors changes in the state of the data which a cache entry depends on. If a state change is registered, the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a value for the <paramref name="key"/>.</param>
    /// <returns>The value for the specified <paramref name="key"/>. This will either be the existing value if the <paramref name="key"/> is already in the cache, or the new value returned by <paramref name="valueFactory"/> if the <paramref name="key"/> was not in the cache.</returns>
    public static TResult GetOrAdd<TKey, TResult>(this ICacheEnumerable<TKey> cache, string key, IEnumerable<IDependency> dependencies, Func<TResult> valueFactory)
    {
        return GetOrAdd(cache, key, CacheEntry.NoScope, dependencies, valueFactory);
    }

    /// <summary>
    /// Gets the value for the specified <paramref name="key"/> from the cache, or if the <paramref name="key"/> does not exists, adds a value to the cache using the specified function delegate <paramref name="valueFactory"/>.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="key">The unique identifier for the cache entry.</param>
    /// <param name="ns">The optional namespace that provides a scope to the cache. Default is <see cref="CacheEntry.NoScope"/>.</param>
    /// <param name="dependencies">A sequence of <see cref="IDependency"/> implementations that monitors changes in the state of the data which a cache entry depends on. If a state change is registered, the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a value for the <paramref name="key"/>.</param>
    /// <returns>The value for the specified <paramref name="key"/>. This will either be the existing value if the <paramref name="key"/> is already in the cache, or the new value returned by <paramref name="valueFactory"/> if the <paramref name="key"/> was not in the cache.</returns>
    public static TResult GetOrAdd<TKey, TResult>(this ICacheEnumerable<TKey> cache, string key, string ns, IEnumerable<IDependency> dependencies, Func<TResult> valueFactory)
    {
        return GetOrAdd(cache, key, ns, new CacheInvalidation(dependencies), valueFactory);
    }

    /// <summary>
    /// Gets the value for the specified <paramref name="key"/> from the cache, or if the <paramref name="key"/> does not exists, adds a value to the cache using the specified function delegate <paramref name="valueFactory"/>.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="key">The unique identifier for the cache entry.</param>
    /// <param name="slidingExpiration">The sliding expiration time from when the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a value for the <paramref name="key"/>.</param>
    /// <returns>The value for the specified <paramref name="key"/>. This will either be the existing value if the <paramref name="key"/> is already in the cache, or the new value returned by <paramref name="valueFactory"/> if the <paramref name="key"/> was not in the cache.</returns>
    public static TResult GetOrAdd<TKey, TResult>(this ICacheEnumerable<TKey> cache, string key, TimeSpan slidingExpiration, Func<TResult> valueFactory)
    {
        return GetOrAdd(cache, key, CacheEntry.NoScope, slidingExpiration, valueFactory);
    }

    /// <summary>
    /// Gets the value for the specified <paramref name="key"/> from the cache, or if the <paramref name="key"/> does not exists, adds a value to the cache using the specified function delegate <paramref name="valueFactory"/>.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="key">The unique identifier for the cache entry.</param>
    /// <param name="ns">The optional namespace that provides a scope to the cache. Default is <see cref="CacheEntry.NoScope"/>.</param>
    /// <param name="slidingExpiration">The sliding expiration time from when the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a value for the <paramref name="key"/>.</param>
    /// <returns>The value for the specified <paramref name="key"/>. This will either be the existing value if the <paramref name="key"/> is already in the cache, or the new value returned by <paramref name="valueFactory"/> if the <paramref name="key"/> was not in the cache.</returns>
    public static TResult GetOrAdd<TKey, TResult>(this ICacheEnumerable<TKey> cache, string key, string ns, TimeSpan slidingExpiration, Func<TResult> valueFactory)
    {
        return GetOrAdd(cache, key, ns, new CacheInvalidation(slidingExpiration), valueFactory);
    }

    /// <summary>
    /// Gets the value for the specified <paramref name="key"/> from the cache, or if the <paramref name="key"/> does not exists, adds a value to the cache using the specified function delegate <paramref name="valueFactory"/>.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="key">The unique identifier for the cache entry.</param>
    /// <param name="absoluteExpiration">The absolute expiration date time value from when the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a value for the <paramref name="key"/>.</param>
    /// <returns>The value for the specified <paramref name="key"/>. This will either be the existing value if the <paramref name="key"/> is already in the cache, or the new value returned by <paramref name="valueFactory"/> if the <paramref name="key"/> was not in the cache.</returns>
    public static TResult GetOrAdd<TKey, TResult>(this ICacheEnumerable<TKey> cache, string key, DateTime absoluteExpiration, Func<TResult> valueFactory)
    {
        return GetOrAdd(cache, key, CacheEntry.NoScope, absoluteExpiration, valueFactory);
    }

    /// <summary>
    /// Gets the value for the specified <paramref name="key"/> from the cache, or if the <paramref name="key"/> does not exists, adds a value to the cache using the specified function delegate <paramref name="valueFactory"/>.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="key">The unique identifier for the cache entry.</param>
    /// <param name="ns">The optional namespace that provides a scope to the cache. Default is <see cref="CacheEntry.NoScope"/>.</param>
    /// <param name="absoluteExpiration">The absolute expiration date time value from when the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a value for the <paramref name="key"/>.</param>
    /// <returns>The value for the specified <paramref name="key"/>. This will either be the existing value if the <paramref name="key"/> is already in the cache, or the new value returned by <paramref name="valueFactory"/> if the <paramref name="key"/> was not in the cache.</returns>
    public static TResult GetOrAdd<TKey, TResult>(this ICacheEnumerable<TKey> cache, string key, string ns, DateTime absoluteExpiration, Func<TResult> valueFactory)
    {
        return GetOrAdd(cache, key, ns, new CacheInvalidation(absoluteExpiration), valueFactory);
    }

    /// <summary>
    /// Gets the value for the specified <paramref name="key"/> from the cache, or if the <paramref name="key"/> does not exists, adds a value to the cache using the specified function delegate <paramref name="valueFactory"/>.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="key">The unique identifier for the cache entry.</param>
    /// <param name="invalidation">The object that contains expiration details for a specific cache entry.</param>
    /// <param name="valueFactory">The function delegate used to provide a value for the <paramref name="key"/>.</param>
    /// <returns>The value for the specified <paramref name="key"/>. This will either be the existing value if the <paramref name="key"/> is already in the cache, or the new value returned by <paramref name="valueFactory"/> if the <paramref name="key"/> was not in the cache.</returns>
    public static TResult GetOrAdd<TKey, TResult>(this ICacheEnumerable<TKey> cache, string key, CacheInvalidation invalidation, Func<TResult> valueFactory)
    {
        return GetOrAdd(cache, key, CacheEntry.NoScope, invalidation, valueFactory);
    }

    /// <summary>
    /// Gets the value for the specified <paramref name="key"/> from the cache, or if the <paramref name="key"/> does not exists, adds a value to the cache using the specified function delegate <paramref name="valueFactory"/>.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="key">The unique identifier for the cache entry.</param>
    /// <param name="ns">The optional namespace that provides a scope to the cache. Default is <see cref="CacheEntry.NoScope"/>.</param>
    /// <param name="invalidation">The object that contains expiration details for a specific cache entry.</param>
    /// <param name="valueFactory">The function delegate used to provide a value for the <paramref name="key"/>.</param>
    /// <returns>The value for the specified <paramref name="key"/>. This will either be the existing value if the <paramref name="key"/> is already in the cache, or the new value returned by <paramref name="valueFactory"/> if the <paramref name="key"/> was not in the cache.</returns>
    public static TResult GetOrAdd<TKey, TResult>(this ICacheEnumerable<TKey> cache, string key, string ns, CacheInvalidation invalidation, Func<TResult> valueFactory)
    {
        Validator.ThrowIfNull(cache);
        Validator.ThrowIfNull(key);
        Validator.ThrowIfNull(invalidation);
        Validator.ThrowIfNull(valueFactory);

        if (!cache.TryGet(key, ns, out var value))
        {
            value = valueFactory();
            cache.Add(new CacheEntry(key, value, ns), invalidation);
        }
        return (TResult)value;
    }

    /// <summary>
    /// Memoizes the specified <paramref name="valueFactory"/> in the cache for fast access.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="dependency">An <see cref="IDependency"/> implementations that monitors changes in the state of the data which a cache entry depends on. If a state change is registered, the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a memoized value.</param>
    /// <returns>A memoized function delegate that is otherwise equivalent to <paramref name="valueFactory"/>.</returns>
    public static Func<TResult> Memoize<TKey, TResult>(this ICacheEnumerable<TKey> cache, IDependency dependency, Func<TResult> valueFactory)
    {
        return Memoize(cache, Arguments.Yield(dependency), valueFactory);
    }

    /// <summary>
    /// Memoizes the specified <paramref name="valueFactory"/> in the cache for fast access.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="dependencies">A sequence of <see cref="IDependency"/> implementations that monitors changes in the state of the data which a cache entry depends on. If a state change is registered, the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a memoized value.</param>
    /// <returns>A memoized function delegate that is otherwise equivalent to <paramref name="valueFactory"/>.</returns>
    public static Func<TResult> Memoize<TKey, TResult>(this ICacheEnumerable<TKey> cache, IEnumerable<IDependency> dependencies, Func<TResult> valueFactory)
    {
        return Memoize(cache, new CacheInvalidation(dependencies), valueFactory);
    }

    /// <summary>
    /// Memoizes the specified <paramref name="valueFactory"/> in the cache for fast access.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="slidingExpiration">The sliding expiration time from when the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a memoized value.</param>
    /// <returns>A memoized function delegate that is otherwise equivalent to <paramref name="valueFactory"/>.</returns>
    public static Func<TResult> Memoize<TKey, TResult>(this ICacheEnumerable<TKey> cache, TimeSpan slidingExpiration, Func<TResult> valueFactory)
    {
        return Memoize(cache, new CacheInvalidation(slidingExpiration), valueFactory);
    }

    /// <summary>
    /// Memoizes the specified <paramref name="valueFactory"/> in the cache for fast access.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="absoluteExpiration">The absolute expiration date time value from when the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a memoized value.</param>
    /// <returns>A memoized function delegate that is otherwise equivalent to <paramref name="valueFactory"/>.</returns>
    public static Func<TResult> Memoize<TKey, TResult>(this ICacheEnumerable<TKey> cache, DateTime absoluteExpiration, Func<TResult> valueFactory)
    {
        return Memoize(cache, new CacheInvalidation(absoluteExpiration), valueFactory);
    }

    /// <summary>
    /// Memoizes the specified <paramref name="valueFactory"/> in the cache for fast access.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="invalidation">The object that contains expiration details for a specific cache entry.</param>
    /// <param name="valueFactory">The function delegate used to provide a memoized value.</param>
    /// <returns>A memoized function delegate that is otherwise equivalent to <paramref name="valueFactory"/>.</returns>
    public static Func<TResult> Memoize<TKey, TResult>(this ICacheEnumerable<TKey> cache, CacheInvalidation invalidation, Func<TResult> valueFactory)
    {
        return delegate
        {
            var factory = new FuncFactory<MutableTuple, TResult>(_ => valueFactory(), new MutableTuple(), valueFactory);
            return Memoize(cache, invalidation, factory, valueFactory);
        };
    }

    /// <summary>
    /// Memoizes the specified <paramref name="valueFactory"/> in the cache for fast access.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="T">The type of the parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="dependency">An <see cref="IDependency"/> implementations that monitors changes in the state of the data which a cache entry depends on. If a state change is registered, the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a memoized value.</param>
    /// <returns>A memoized function delegate that is otherwise equivalent to <paramref name="valueFactory"/>.</returns>
    public static Func<T, TResult> Memoize<TKey, T, TResult>(this ICacheEnumerable<TKey> cache, IDependency dependency, Func<T, TResult> valueFactory)
    {
        return Memoize(cache, Arguments.Yield(dependency), valueFactory);
    }

    /// <summary>
    /// Memoizes the specified <paramref name="valueFactory"/> in the cache for fast access.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="T">The type of the parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="dependencies">A sequence of <see cref="IDependency"/> implementations that monitors changes in the state of the data which a cache entry depends on. If a state change is registered, the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a memoized value.</param>
    /// <returns>A memoized function delegate that is otherwise equivalent to <paramref name="valueFactory"/>.</returns>
    public static Func<T, TResult> Memoize<TKey, T, TResult>(this ICacheEnumerable<TKey> cache, IEnumerable<IDependency> dependencies, Func<T, TResult> valueFactory)
    {
        return Memoize(cache, new CacheInvalidation(dependencies), valueFactory);
    }

    /// <summary>
    /// Memoizes the specified <paramref name="valueFactory"/> in the cache for fast access.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="T">The type of the parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="slidingExpiration">The sliding expiration time from when the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a memoized value.</param>
    /// <returns>A memoized function delegate that is otherwise equivalent to <paramref name="valueFactory"/>.</returns>
    public static Func<T, TResult> Memoize<TKey, T, TResult>(this ICacheEnumerable<TKey> cache, TimeSpan slidingExpiration, Func<T, TResult> valueFactory)
    {
        return Memoize(cache, new CacheInvalidation(slidingExpiration), valueFactory);
    }

    /// <summary>
    /// Memoizes the specified <paramref name="valueFactory"/> in the cache for fast access.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="T">The type of the parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="absoluteExpiration">The absolute expiration date time value from when the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a memoized value.</param>
    /// <returns>A memoized function delegate that is otherwise equivalent to <paramref name="valueFactory"/>.</returns>
    public static Func<T, TResult> Memoize<TKey, T, TResult>(this ICacheEnumerable<TKey> cache, DateTime absoluteExpiration, Func<T, TResult> valueFactory)
    {
        return Memoize(cache, new CacheInvalidation(absoluteExpiration), valueFactory);
    }

    /// <summary>
    /// Memoizes the specified <paramref name="valueFactory"/> in the cache for fast access.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="T">The type of the parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="invalidation">The object that contains expiration details for a specific cache entry.</param>
    /// <param name="valueFactory">The function delegate used to provide a memoized value.</param>
    /// <returns>A memoized function delegate that is otherwise equivalent to <paramref name="valueFactory"/>.</returns>
    public static Func<T, TResult> Memoize<TKey, T, TResult>(this ICacheEnumerable<TKey> cache, CacheInvalidation invalidation, Func<T, TResult> valueFactory)
    {
        return delegate (T arg)
        {
            var factory = new FuncFactory<MutableTuple<T>, TResult>(tuple => valueFactory(tuple.Arg1), new MutableTuple<T>(arg), valueFactory);
            return Memoize(cache, invalidation, factory, valueFactory, arg);
        };
    }

    /// <summary>
    /// Memoizes the specified <paramref name="valueFactory"/> in the cache for fast access.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="T1">The type of the first parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T2">The type of the second parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="dependency">An <see cref="IDependency"/> implementations that monitors changes in the state of the data which a cache entry depends on. If a state change is registered, the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a memoized value.</param>
    /// <returns>A memoized function delegate that is otherwise equivalent to <paramref name="valueFactory"/>.</returns>
    public static Func<T1, T2, TResult> Memoize<TKey, T1, T2, TResult>(this ICacheEnumerable<TKey> cache, IDependency dependency, Func<T1, T2, TResult> valueFactory)
    {
        return Memoize(cache, Arguments.Yield(dependency), valueFactory);
    }

    /// <summary>
    /// Memoizes the specified <paramref name="valueFactory"/> in the cache for fast access.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="T1">The type of the first parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T2">The type of the second parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="dependencies">A sequence of <see cref="IDependency"/> implementations that monitors changes in the state of the data which a cache entry depends on. If a state change is registered, the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a memoized value.</param>
    /// <returns>A memoized function delegate that is otherwise equivalent to <paramref name="valueFactory"/>.</returns>
    public static Func<T1, T2, TResult> Memoize<TKey, T1, T2, TResult>(this ICacheEnumerable<TKey> cache, IEnumerable<IDependency> dependencies, Func<T1, T2, TResult> valueFactory)
    {
        return Memoize(cache, new CacheInvalidation(dependencies), valueFactory);
    }

    /// <summary>
    /// Memoizes the specified <paramref name="valueFactory"/> in the cache for fast access.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="T1">The type of the first parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T2">The type of the second parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="slidingExpiration">The sliding expiration time from when the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a memoized value.</param>
    /// <returns>A memoized function delegate that is otherwise equivalent to <paramref name="valueFactory"/>.</returns>
    public static Func<T1, T2, TResult> Memoize<TKey, T1, T2, TResult>(this ICacheEnumerable<TKey> cache, TimeSpan slidingExpiration, Func<T1, T2, TResult> valueFactory)
    {
        return Memoize(cache, new CacheInvalidation(slidingExpiration), valueFactory);
    }

    /// <summary>
    /// Memoizes the specified <paramref name="valueFactory"/> in the cache for fast access.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="T1">The type of the first parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T2">The type of the second parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="absoluteExpiration">The absolute expiration date time value from when the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a memoized value.</param>
    /// <returns>A memoized function delegate that is otherwise equivalent to <paramref name="valueFactory"/>.</returns>
    public static Func<T1, T2, TResult> Memoize<TKey, T1, T2, TResult>(this ICacheEnumerable<TKey> cache, DateTime absoluteExpiration, Func<T1, T2, TResult> valueFactory)
    {
        return Memoize(cache, new CacheInvalidation(absoluteExpiration), valueFactory);
    }

    /// <summary>
    /// Memoizes the specified <paramref name="valueFactory"/> in the cache for fast access.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="T1">The type of the first parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T2">The type of the second parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="invalidation">The object that contains expiration details for a specific cache entry.</param>
    /// <param name="valueFactory">The function delegate used to provide a memoized value.</param>
    /// <returns>A memoized function delegate that is otherwise equivalent to <paramref name="valueFactory"/>.</returns>
    public static Func<T1, T2, TResult> Memoize<TKey, T1, T2, TResult>(this ICacheEnumerable<TKey> cache, CacheInvalidation invalidation, Func<T1, T2, TResult> valueFactory)
    {
        return delegate (T1 arg1, T2 arg2)
        {
            var factory = new FuncFactory<MutableTuple<T1, T2>, TResult>(tuple => valueFactory(tuple.Arg1, tuple.Arg2), new MutableTuple<T1, T2>(arg1, arg2), valueFactory);
            return Memoize(cache, invalidation, factory, valueFactory, arg1, arg2);
        };
    }

    /// <summary>
    /// Memoizes the specified <paramref name="valueFactory"/> in the cache for fast access.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="T1">The type of the first parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T2">The type of the second parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T3">The type of the third parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="dependency">An <see cref="IDependency"/> implementations that monitors changes in the state of the data which a cache entry depends on. If a state change is registered, the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a memoized value.</param>
    /// <returns>A memoized function delegate that is otherwise equivalent to <paramref name="valueFactory"/>.</returns>
    public static Func<T1, T2, T3, TResult> Memoize<TKey, T1, T2, T3, TResult>(this ICacheEnumerable<TKey> cache, IDependency dependency, Func<T1, T2, T3, TResult> valueFactory)
    {
        return Memoize(cache, Arguments.Yield(dependency), valueFactory);
    }

    /// <summary>
    /// Memoizes the specified <paramref name="valueFactory"/> in the cache for fast access.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="T1">The type of the first parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T2">The type of the second parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T3">The type of the third parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="dependencies">A sequence of <see cref="IDependency"/> implementations that monitors changes in the state of the data which a cache entry depends on. If a state change is registered, the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a memoized value.</param>
    /// <returns>A memoized function delegate that is otherwise equivalent to <paramref name="valueFactory"/>.</returns>
    public static Func<T1, T2, T3, TResult> Memoize<TKey, T1, T2, T3, TResult>(this ICacheEnumerable<TKey> cache, IEnumerable<IDependency> dependencies, Func<T1, T2, T3, TResult> valueFactory)
    {
        return Memoize(cache, new CacheInvalidation(dependencies), valueFactory);
    }

    /// <summary>
    /// Memoizes the specified <paramref name="valueFactory"/> in the cache for fast access.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="T1">The type of the first parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T2">The type of the second parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T3">The type of the third parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="slidingExpiration">The sliding expiration time from when the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a memoized value.</param>
    /// <returns>A memoized function delegate that is otherwise equivalent to <paramref name="valueFactory"/>.</returns>
    public static Func<T1, T2, T3, TResult> Memoize<TKey, T1, T2, T3, TResult>(this ICacheEnumerable<TKey> cache, TimeSpan slidingExpiration, Func<T1, T2, T3, TResult> valueFactory)
    {
        return Memoize(cache, new CacheInvalidation(slidingExpiration), valueFactory);
    }

    /// <summary>
    /// Memoizes the specified <paramref name="valueFactory"/> in the cache for fast access.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="T1">The type of the first parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T2">The type of the second parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T3">The type of the third parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="absoluteExpiration">The absolute expiration date time value from when the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a memoized value.</param>
    /// <returns>A memoized function delegate that is otherwise equivalent to <paramref name="valueFactory"/>.</returns>
    public static Func<T1, T2, T3, TResult> Memoize<TKey, T1, T2, T3, TResult>(this ICacheEnumerable<TKey> cache, DateTime absoluteExpiration, Func<T1, T2, T3, TResult> valueFactory)
    {
        return Memoize(cache, new CacheInvalidation(absoluteExpiration), valueFactory);
    }

    /// <summary>
    /// Memoizes the specified <paramref name="valueFactory"/> in the cache for fast access.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="T1">The type of the first parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T2">The type of the second parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T3">The type of the third parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="invalidation">The object that contains expiration details for a specific cache entry.</param>
    /// <param name="valueFactory">The function delegate used to provide a memoized value.</param>
    /// <returns>A memoized function delegate that is otherwise equivalent to <paramref name="valueFactory"/>.</returns>
    public static Func<T1, T2, T3, TResult> Memoize<TKey, T1, T2, T3, TResult>(this ICacheEnumerable<TKey> cache, CacheInvalidation invalidation, Func<T1, T2, T3, TResult> valueFactory)
    {
        return delegate (T1 arg1, T2 arg2, T3 arg3)
        {
            var factory = new FuncFactory<MutableTuple<T1, T2, T3>, TResult>(tuple => valueFactory(tuple.Arg1, tuple.Arg2, tuple.Arg3), new MutableTuple<T1, T2, T3>(arg1, arg2, arg3), valueFactory);
            return Memoize(cache, invalidation, factory, valueFactory, arg1, arg2, arg3);
        };
    }

    /// <summary>
    /// Memoizes the specified <paramref name="valueFactory"/> in the cache for fast access.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="T1">The type of the first parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T2">The type of the second parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T3">The type of the third parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T4">The type of the fourth parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="dependency">An <see cref="IDependency"/> implementations that monitors changes in the state of the data which a cache entry depends on. If a state change is registered, the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a memoized value.</param>
    /// <returns>A memoized function delegate that is otherwise equivalent to <paramref name="valueFactory"/>.</returns>
    public static Func<T1, T2, T3, T4, TResult> Memoize<TKey, T1, T2, T3, T4, TResult>(this ICacheEnumerable<TKey> cache, IDependency dependency, Func<T1, T2, T3, T4, TResult> valueFactory)
    {
        return Memoize(cache, Arguments.Yield(dependency), valueFactory);
    }

    /// <summary>
    /// Memoizes the specified <paramref name="valueFactory"/> in the cache for fast access.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="T1">The type of the first parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T2">The type of the second parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T3">The type of the third parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T4">The type of the fourth parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="dependencies">A sequence of <see cref="IDependency"/> implementations that monitors changes in the state of the data which a cache entry depends on. If a state change is registered, the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a memoized value.</param>
    /// <returns>A memoized function delegate that is otherwise equivalent to <paramref name="valueFactory"/>.</returns>
    public static Func<T1, T2, T3, T4, TResult> Memoize<TKey, T1, T2, T3, T4, TResult>(this ICacheEnumerable<TKey> cache, IEnumerable<IDependency> dependencies, Func<T1, T2, T3, T4, TResult> valueFactory)
    {
        return Memoize(cache, new CacheInvalidation(dependencies), valueFactory);
    }

    /// <summary>
    /// Memoizes the specified <paramref name="valueFactory"/> in the cache for fast access.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="T1">The type of the first parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T2">The type of the second parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T3">The type of the third parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T4">The type of the fourth parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="slidingExpiration">The sliding expiration time from when the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a memoized value.</param>
    /// <returns>A memoized function delegate that is otherwise equivalent to <paramref name="valueFactory"/>.</returns>
    public static Func<T1, T2, T3, T4, TResult> Memoize<TKey, T1, T2, T3, T4, TResult>(this ICacheEnumerable<TKey> cache, TimeSpan slidingExpiration, Func<T1, T2, T3, T4, TResult> valueFactory)
    {
        return Memoize(cache, new CacheInvalidation(slidingExpiration), valueFactory);
    }

    /// <summary>
    /// Memoizes the specified <paramref name="valueFactory"/> in the cache for fast access.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="T1">The type of the first parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T2">The type of the second parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T3">The type of the third parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T4">The type of the fourth parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="absoluteExpiration">The absolute expiration date time value from when the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a memoized value.</param>
    /// <returns>A memoized function delegate that is otherwise equivalent to <paramref name="valueFactory"/>.</returns>
    public static Func<T1, T2, T3, T4, TResult> Memoize<TKey, T1, T2, T3, T4, TResult>(this ICacheEnumerable<TKey> cache, DateTime absoluteExpiration, Func<T1, T2, T3, T4, TResult> valueFactory)
    {
        return Memoize(cache, new CacheInvalidation(absoluteExpiration), valueFactory);
    }

    /// <summary>
    /// Memoizes the specified <paramref name="valueFactory"/> in the cache for fast access.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="T1">The type of the first parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T2">The type of the second parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T3">The type of the third parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T4">The type of the fourth parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="invalidation">The object that contains expiration details for a specific cache entry.</param>
    /// <param name="valueFactory">The function delegate used to provide a memoized value.</param>
    /// <returns>A memoized function delegate that is otherwise equivalent to <paramref name="valueFactory"/>.</returns>
    public static Func<T1, T2, T3, T4, TResult> Memoize<TKey, T1, T2, T3, T4, TResult>(this ICacheEnumerable<TKey> cache, CacheInvalidation invalidation, Func<T1, T2, T3, T4, TResult> valueFactory)
    {
        return delegate (T1 arg1, T2 arg2, T3 arg3, T4 arg4)
        {
            var factory = new FuncFactory<MutableTuple<T1, T2, T3, T4>, TResult>(tuple => valueFactory(tuple.Arg1, tuple.Arg2, tuple.Arg3, tuple.Arg4), new MutableTuple<T1, T2, T3, T4>(arg1, arg2, arg3, arg4), valueFactory);
            return Memoize(cache, invalidation, factory, valueFactory, arg1, arg2, arg3, arg4);
        };
    }

    /// <summary>
    /// Memoizes the specified <paramref name="valueFactory"/> in the cache for fast access.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="T1">The type of the first parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T2">The type of the second parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T3">The type of the third parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T4">The type of the fourth parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T5">The type of the fifth parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="dependency">An <see cref="IDependency"/> implementations that monitors changes in the state of the data which a cache entry depends on. If a state change is registered, the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a memoized value.</param>
    /// <returns>A memoized function delegate that is otherwise equivalent to <paramref name="valueFactory"/>.</returns>
    public static Func<T1, T2, T3, T4, T5, TResult> Memoize<TKey, T1, T2, T3, T4, T5, TResult>(this ICacheEnumerable<TKey> cache, IDependency dependency, Func<T1, T2, T3, T4, T5, TResult> valueFactory)
    {
        return Memoize(cache, Arguments.Yield(dependency), valueFactory);
    }

    /// <summary>
    /// Memoizes the specified <paramref name="valueFactory"/> in the cache for fast access.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="T1">The type of the first parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T2">The type of the second parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T3">The type of the third parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T4">The type of the fourth parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T5">The type of the fifth parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="dependencies">A sequence of <see cref="IDependency"/> implementations that monitors changes in the state of the data which a cache entry depends on. If a state change is registered, the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a memoized value.</param>
    /// <returns>A memoized function delegate that is otherwise equivalent to <paramref name="valueFactory"/>.</returns>
    public static Func<T1, T2, T3, T4, T5, TResult> Memoize<TKey, T1, T2, T3, T4, T5, TResult>(this ICacheEnumerable<TKey> cache, IEnumerable<IDependency> dependencies, Func<T1, T2, T3, T4, T5, TResult> valueFactory)
    {
        return Memoize(cache, new CacheInvalidation(dependencies), valueFactory);
    }

    /// <summary>
    /// Memoizes the specified <paramref name="valueFactory"/> in the cache for fast access.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="T1">The type of the first parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T2">The type of the second parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T3">The type of the third parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T4">The type of the fourth parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T5">The type of the fifth parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="slidingExpiration">The sliding expiration time from when the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a memoized value.</param>
    /// <returns>A memoized function delegate that is otherwise equivalent to <paramref name="valueFactory"/>.</returns>
    public static Func<T1, T2, T3, T4, T5, TResult> Memoize<TKey, T1, T2, T3, T4, T5, TResult>(this ICacheEnumerable<TKey> cache, TimeSpan slidingExpiration, Func<T1, T2, T3, T4, T5, TResult> valueFactory)
    {
        return Memoize(cache, new CacheInvalidation(slidingExpiration), valueFactory);
    }

    /// <summary>
    /// Memoizes the specified <paramref name="valueFactory"/> in the cache for fast access.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="T1">The type of the first parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T2">The type of the second parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T3">The type of the third parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T4">The type of the fourth parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T5">The type of the fifth parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="absoluteExpiration">The absolute expiration date time value from when the cached entry becomes invalid and is removed from the cache.</param>
    /// <param name="valueFactory">The function delegate used to provide a memoized value.</param>
    /// <returns>A memoized function delegate that is otherwise equivalent to <paramref name="valueFactory"/>.</returns>
    public static Func<T1, T2, T3, T4, T5, TResult> Memoize<TKey, T1, T2, T3, T4, T5, TResult>(this ICacheEnumerable<TKey> cache, DateTime absoluteExpiration, Func<T1, T2, T3, T4, T5, TResult> valueFactory)
    {
        return Memoize(cache, new CacheInvalidation(absoluteExpiration), valueFactory);
    }

    /// <summary>
    /// Memoizes the specified <paramref name="valueFactory"/> in the cache for fast access.
    /// </summary>
    /// <typeparam name="TKey">The type of the key in the cache.</typeparam>
    /// <typeparam name="T1">The type of the first parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T2">The type of the second parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T3">The type of the third parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T4">The type of the fourth parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="T5">The type of the fifth parameter of the delegate <paramref name="valueFactory" />.</typeparam>
    /// <typeparam name="TResult">The type of the value in the cache.</typeparam>
    /// <param name="cache">The <see cref="ICacheEnumerable{TKey}"/> to extend.</param>
    /// <param name="invalidation">The object that contains expiration details for a specific cache entry.</param>
    /// <param name="valueFactory">The function delegate used to provide a memoized value.</param>
    /// <returns>A memoized function delegate that is otherwise equivalent to <paramref name="valueFactory"/>.</returns>
    public static Func<T1, T2, T3, T4, T5, TResult> Memoize<TKey, T1, T2, T3, T4, T5, TResult>(this ICacheEnumerable<TKey> cache, CacheInvalidation invalidation, Func<T1, T2, T3, T4, T5, TResult> valueFactory)
    {
        return delegate (T1 arg1, T2 arg2, T3 arg3, T4 arg4, T5 arg5)
        {
            var factory = new FuncFactory<MutableTuple<T1, T2, T3, T4, T5>, TResult>(tuple => valueFactory(tuple.Arg1, tuple.Arg2, tuple.Arg3, tuple.Arg4, tuple.Arg5), new MutableTuple<T1, T2, T3, T4, T5>(arg1, arg2, arg3, arg4, arg5), valueFactory);
            return Memoize(cache, invalidation, factory, valueFactory, arg1, arg2, arg3, arg4, arg5);
        };
    }

#if NET10_0_OR_GREATER
    private readonly static System.Threading.Lock PadLock = new();
#else
    private readonly static object PadLock = new();
#endif

    private const int LastPositionBucketCount = 256; // must be a power of two; only then can the mask below select every bucket
    private const int LastPositionBucketMask = LastPositionBucketCount - 1; // selects a valid bucket for any hash code, also a negative one

    /// <summary>
    /// The last position that has been in use, per cache and bucket of hash codes. Allocated the first time that hash codes collide in a cache.
    /// </summary>
    /// <remarks>
    /// A last position only tells how far to look; it never identifies an entry. Hash codes that are unrelated can therefore share a bucket: it is never lowered, so it is at least the last position in use for each of them, and a value that is higher than needed adds lookups but cannot hide or mix up entries.
    /// Written inside the lock only, but also read outside of it.
    /// </remarks>
    private static readonly ConditionalWeakTable<object, int[]> LastPositions = new();

    private static TResult Memoize<TKey, TTuple, TResult>(ICacheEnumerable<TKey> cache, CacheInvalidation invalidation, FuncFactory<TTuple, TResult> factory, Delegate valueFactory, params object[] arguments) where TTuple : MutableTuple
    {
        var method = valueFactory?.GetMethodInfo();
        var hashCode = ComputeMemoizationHashCode(method, arguments);
        if (TryGetMemoizedValue(cache, hashCode, method, arguments, out var value, out _)) { return (TResult)value; }
        lock (PadLock)
        {
            if (!TryGetMemoizedValue(cache, hashCode, method, arguments, out value, out _))
            {
                var snapshot = arguments.Select(argument => argument is byte[] bytes ? bytes.Clone() : argument).ToArray(); // a byte array is compared by content; hence later changes to it must not affect the cache
                value = factory.ExecuteMethod();
                if (!TryGetMemoizedValue(cache, hashCode, method, snapshot, out _, out var position) && position >= 0) // a recursive function delegate could have taken a position that was vacant before the call
                {
                    if (position > GetLastPosition(cache, hashCode)) { Volatile.Write(ref LastPositions.GetValue(cache, _ => new int[LastPositionBucketCount])[hashCode & LastPositionBucketMask], position); }
                    cache.Add(new MemoizedCacheEntry(CreateMemoizationKey(hashCode, position), value, method, snapshot), invalidation);
                }
            }
            return (TResult)value;
        }
    }

    /// <summary>
    /// A hash code only tells where to look; the entry found is used when both method and arguments are equal, otherwise the next position is tried.
    /// </summary>
    /// <remarks>When this method returns <c>false</c>, <paramref name="position"/> is the first that is vacant, or <c>-1</c> when the cache returned an entry that cannot be verified; the value must not be cached in the latter case.</remarks>
    private static bool TryGetMemoizedValue<TKey>(ICacheEnumerable<TKey> cache, int hashCode, MethodInfo method, object[] arguments, out object value, out int position)
    {
        value = null;
        position = -1;
        for (var i = 0; position < 0 || i <= GetLastPosition(cache, hashCode); i++) // entries expire and are removed independently; hence a vacant position can be followed by others in use
        {
            var key = CreateMemoizationKey(hashCode, i);
            if (!cache.TryGetCacheEntry(key, MemoizationScope, out var cacheEntry))
            {
                if (position < 0) { position = i; }
                continue;
            }
            if (cacheEntry is not MemoizedCacheEntry memoized || memoized.Key != key)
            {
                position = -1;
                return false;
            }
            if (memoized.IsResultOf(method, arguments))
            {
                value = memoized.Value;
                return true;
            }
        }
        return false;
    }

    private static int GetLastPosition(object cache, int hashCode)
    {
        return LastPositions.TryGetValue(cache, out var positions) ? Volatile.Read(ref positions[hashCode & LastPositionBucketMask]) : 0;
    }

    private static string CreateMemoizationKey(int hashCode, int position)
    {
        return position == 0 ? hashCode.ToString(CultureInfo.InvariantCulture) : string.Format(CultureInfo.InvariantCulture, "{0}:{1}", hashCode, position);
    }

    private static int ComputeMemoizationHashCode(MethodInfo method, object[] arguments)
    {
        unchecked
        {
            var result = method?.GetHashCode() ?? 0;
            foreach (var argument in arguments)
            {
                result = (result * FnvPrime) ^ (argument is byte[] bytes ? Generate.HashCode32(bytes.Cast<IConvertible>()) : argument?.GetHashCode() ?? 0);
            }
            return result;
        }
    }

    private sealed class MemoizedCacheEntry : CacheEntry
    {
        private readonly MethodInfo _method;
        private readonly object[] _arguments;

        internal MemoizedCacheEntry(string key, object value, MethodInfo method, object[] arguments) : base(key, value, MemoizationScope)
        {
            _method = method;
            _arguments = arguments;
        }

        internal bool IsResultOf(MethodInfo method, object[] arguments)
        {
            if (!Equals(_method, method) || _arguments.Length != arguments.Length) { return false; }
            for (var i = 0; i < arguments.Length; i++)
            {
                var isEqual = _arguments[i] is byte[] x && arguments[i] is byte[] y
                    ? x.GetType() == y.GetType() && x.SequenceEqual(y) // the runtime also considers sbyte[] and arrays of byte-sized enums to be byte[]
                    : Equals(_arguments[i], arguments[i]);
                if (!isEqual) { return false; }
            }
            return true;
        }
    }
}
