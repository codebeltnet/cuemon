using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Cuemon.Threading;

namespace Cuemon.Security.Cryptography;
/// <summary>
/// Represents the base class from which all implementations of cryptographic hashing algorithm should derive.
/// Implements the <see cref="Hash{ConvertibleOptions}" />
/// </summary>
/// <typeparam name="TAlgorithm">The type of the <see cref="HashAlgorithm"/> to implement.</typeparam>
/// <seealso cref="ConvertibleOptions" />
public abstract class UnkeyedCryptoHash<TAlgorithm> : Hash<ConvertibleOptions> where TAlgorithm : HashAlgorithm
{
    private readonly bool _isBuiltIn;
#if NET10_0_OR_GREATER
    private readonly HashAlgorithmName _algorithmName;
#endif

    /// <summary>
    /// Initializes a new instance of the <see cref="UnkeyedCryptoHash{TAlgorithm}"/> class.
    /// </summary>
    /// <param name="initializer">The function delegate that will initialize an instance of <see cref="HashAlgorithm"/> derived class.</param>
    /// <param name="setup">The <see cref="ConvertibleOptions"/> which need to be configured.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="initializer"/> cannot be null.
    /// </exception>
    protected UnkeyedCryptoHash(Func<TAlgorithm> initializer, Action<ConvertibleOptions> setup) : base(setup)
    {
        Validator.ThrowIfNull(initializer);
        Initializer = initializer;
    }

    // reserved for the sealed classes of this assembly; a class derived elsewhere may override ComputeHash(byte[]), which the overloads accepting a stream must honour
    private protected UnkeyedCryptoHash(HashAlgorithmName algorithmName, Func<TAlgorithm> initializer, Action<ConvertibleOptions> setup) : this(initializer, setup)
    {
        _isBuiltIn = true;
#if NET10_0_OR_GREATER
        _algorithmName = algorithmName; // default when the algorithm is not provided by the platform
#endif
    }

    /// <summary>
    /// Gets the function delegate responsible for initializing an instance of a <see cref="HashAlgorithm"/> derived class.
    /// </summary>
    /// <value>The function delegate responsible for initializing an instance of a <see cref="HashAlgorithm"/> derived class.</value>
    protected Func<TAlgorithm> Initializer { get; }

    /// <summary>
    /// Computes the hash value for the specified <see cref="byte"/> array.
    /// </summary>
    /// <param name="input">The <see cref="byte"/> array to compute the hash code for.</param>
    /// <returns>A <see cref="HashResult" /> containing the computed hash code of the specified <paramref name="input" />.</returns>
    public override HashResult ComputeHash(byte[] input)
    {
        Validator.ThrowIfNull(input);
        return new HashResult(ComputeHashCore(input, input.Length));
    }

    /// <summary>
    /// Computes the hash value for the specified <see cref="Stream"/>.
    /// </summary>
    /// <param name="input">The <see cref="Stream"/> to compute the hash code for.</param>
    /// <returns>A <see cref="HashResult"/> containing the computed hash code of the specified <paramref name="input"/>.</returns>
    /// <remarks>
    /// When <paramref name="input"/> supports seeking, the hash code covers the entire stream regardless of its position, which is restored afterwards; otherwise the hash code covers what remains to be read. The <paramref name="input"/> is left open.<br/>
    /// The algorithms provided by this assembly read <paramref name="input"/> one buffer at a time, hence memory consumption does not depend on its length. For any other derived class, the content of <paramref name="input"/> is loaded into memory and passed to <see cref="ComputeHash(byte[])"/>.
    /// </remarks>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="input"/> cannot be null.
    /// </exception>
    public override HashResult ComputeHash(Stream input)
    {
        if (!_isBuiltIn) { return base.ComputeHash(input); }
        Validator.ThrowIfNull(input);
        using (var reader = new StreamBlockReader(input))
        {
            byte[] hash;
            reader.Read();
            if (reader.IsLastBlock)
            {
                hash = ComputeHashCore(reader.Block, reader.Count);
            }
            else
            {
                using (var algorithm = Initializer())
                {
                    do
                    {
                        algorithm.TransformBlock(reader.Block, 0, reader.Count, null, 0);
                        reader.Read();
                    } while (!reader.IsLastBlock);
                    algorithm.TransformBlock(reader.Block, 0, reader.Count, null, 0);
                    algorithm.TransformFinalBlock(reader.Block, 0, 0); // copies its input, hence called with none
                    hash = algorithm.Hash;
                }
            }
            reader.RestorePosition();
            return new HashResult(hash);
        }
    }

    /// <summary>
    /// Asynchronously computes the hash value for the specified <see cref="Stream"/>.
    /// </summary>
    /// <param name="input">The <see cref="Stream"/> to compute the hash code for.</param>
    /// <param name="setup">The <see cref="AsyncOptions"/> which may be configured.</param>
    /// <returns>A task that represents the asynchronous operation. The task result contains a <see cref="HashResult"/> with the computed hash code of the specified <paramref name="input"/>.</returns>
    /// <remarks>
    /// When <paramref name="input"/> supports seeking, the hash code covers the entire stream regardless of its position, which is restored afterwards; otherwise the hash code covers what remains to be read. The <paramref name="input"/> is left open.<br/>
    /// The algorithms provided by this assembly read <paramref name="input"/> one buffer at a time, hence memory consumption does not depend on its length. For any other derived class, the content of <paramref name="input"/> is loaded into memory and passed to <see cref="ComputeHash(byte[])"/>.
    /// </remarks>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="input"/> cannot be null.
    /// </exception>
    public override Task<HashResult> ComputeHashAsync(Stream input, Action<AsyncOptions> setup = null)
    {
        if (!_isBuiltIn) { return base.ComputeHashAsync(input, setup); }
        Validator.ThrowIfNull(input);
        return ComputeHashAsyncCore(input, Patterns.Configure(setup).CancellationToken);
    }

    private async Task<HashResult> ComputeHashAsyncCore(Stream input, CancellationToken cancellationToken)
    {
        using (var reader = new StreamBlockReader(input))
        {
            byte[] hash;
            await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
            if (reader.IsLastBlock)
            {
                hash = ComputeHashCore(reader.Block, reader.Count);
            }
            else
            {
                using (var algorithm = Initializer())
                {
                    do
                    {
                        algorithm.TransformBlock(reader.Block, 0, reader.Count, null, 0);
                        await reader.ReadAsync(cancellationToken).ConfigureAwait(false);
                    } while (!reader.IsLastBlock);
                    algorithm.TransformBlock(reader.Block, 0, reader.Count, null, 0);
                    algorithm.TransformFinalBlock(reader.Block, 0, 0); // copies its input, hence called with none
                    hash = algorithm.Hash;
                }
            }
            reader.RestorePosition();
            return new HashResult(hash);
        }
    }

    private byte[] ComputeHashCore(byte[] input, int count)
    {
#if NET10_0_OR_GREATER
        if (_algorithmName.Name != null) { return ComputeHashCore(_algorithmName, input.AsSpan(0, count)); }
#endif
        using (var algorithm = Initializer())
        {
            return algorithm.ComputeHash(input, 0, count);
        }
    }

#if NET10_0_OR_GREATER
    private protected virtual byte[] ComputeHashCore(HashAlgorithmName algorithmName, ReadOnlySpan<byte> input)
    {
        return CryptographicOperations.HashData(algorithmName, input);
    }
#endif
}
