using System.Threading;

namespace Cuemon;
/// <summary>
/// Configuration options for <see cref="Convertible"/>.
/// </summary>
/// <seealso cref="EndianOptions"/>
public class ConvertibleOptions : EndianOptions
{
    private ConvertibleConverterDictionary _converters;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConvertibleOptions"/> class.
    /// </summary>
    /// <remarks>
    /// The following table shows the initial property values for an instance of <see cref="ConvertibleOptions"/>.
    /// <list type="table">
    ///     <listheader>
    ///         <term>Property</term>
    ///         <description>Initial Value</description>
    ///     </listheader>
    ///     <item>
    ///         <term><see cref="Converters"/></term>
    ///         <description><see cref="ConvertibleConverterDictionary"/></description>
    ///     </item>
    /// </list>
    /// </remarks>
    public ConvertibleOptions()
    {
    }

    /// <summary>
    /// Gets the converters associated with this instance.
    /// </summary>
    /// <value>The converters associated with this instance.</value>
    public ConvertibleConverterDictionary Converters
    {
        get
        {
            if (_converters == null) { Interlocked.CompareExchange(ref _converters, new ConvertibleConverterDictionary(), null); } // created on demand as custom converters are rarely configured
            return _converters;
        }
    }

    internal bool HasConverters => _converters != null && _converters.Count > 0;
}
