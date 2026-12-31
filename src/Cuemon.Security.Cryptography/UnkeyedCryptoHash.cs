using System;
using System.IO;
using System.Security.Cryptography;

namespace Cuemon.Security.Cryptography;
/// <summary>
/// Represents the base class from which all implementations of cryptographic hashing algorithm should derive.
/// Implements the <see cref="Hash{ConvertibleOptions}" />
/// </summary>
/// <typeparam name="TAlgorithm">The type of the <see cref="HashAlgorithm"/> to implement.</typeparam>
/// <seealso cref="ConvertibleOptions" />
public abstract class UnkeyedCryptoHash<TAlgorithm> : Hash<ConvertibleOptions> where TAlgorithm : HashAlgorithm
{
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
        using var h = Initializer();
        return new HashResult(h.ComputeHash(input));
    }

    /// <summary>
    /// Computes the hash value for the specified <see cref="Stream"/>.
    /// </summary>
    /// <param name="input">The <see cref="Stream"/> to compute the hash code for.</param>
    /// <returns>A <see cref="HashResult"/> containing the computed hash code of the specified <paramref name="input"/>.</returns>
    /// <remarks>
    /// When <paramref name="input"/> supports seeking, the hash code covers the entire stream regardless of its position, which is restored afterwards, also when an exception is thrown; otherwise the hash code covers what remains to be read. The <paramref name="input"/> is left open.<br/>
    /// The algorithms provided by this assembly read <paramref name="input"/> one buffer at a time, hence memory consumption does not depend on its length. For any other derived class, the content of <paramref name="input"/> is loaded into memory and passed to <see cref="ComputeHash(byte[])"/>.
    /// </remarks>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="input"/> cannot be null.
    /// </exception>
    public override HashResult ComputeHash(Stream input)
    {
        if (GetType().Assembly != typeof(UnkeyedCryptoHash<>).Assembly) { return base.ComputeHash(input); } // a class derived elsewhere may override ComputeHash(byte[]), which must be honoured; the classes of this assembly are sealed and do not
        Validator.ThrowIfNull(input);
        using (var reader = new StreamBlockReader(input))
        {
            byte[] hash;
            try
            {
                hash = ComputeHash(reader);
            }
            catch
            {
                reader.TryRestorePosition();
                throw;
            }
            reader.RestorePosition();
            return new HashResult(hash);
        }
    }

    private byte[] ComputeHash(StreamBlockReader reader)
    {
        reader.Read();
        using (var algorithm = Initializer())
        {
            while (!reader.IsLastBlock)
            {
                algorithm.TransformBlock(reader.Block, 0, reader.Count, null, 0);
                reader.Read();
            }
            algorithm.TransformBlock(reader.Block, 0, reader.Count, null, 0);
            algorithm.TransformFinalBlock(reader.Block, 0, 0); // copies its input, hence called with none
            return algorithm.Hash;
        }
    }
}
