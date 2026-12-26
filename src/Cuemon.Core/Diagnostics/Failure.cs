using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Cuemon.Diagnostics;
/// <summary>
/// Represents a failure model with detailed information about an exception.
/// </summary>
public record Failure : IReadOnlyDictionary<string, object>
{
    private static readonly HashSet<(string Name, string PropertyTypeName)> ExcludedProperties = new HashSet<(string Name, string PropertyTypeName)>(
        typeof(AggregateException)
            .GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Select(property => (property.Name, property.PropertyType.Name)));

    private readonly Exception _exception;
    private readonly Type _exceptionType;
    private readonly IDictionary<string, object> _properties = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
    private readonly FaultSensitivityDetails _sensitivity;

    /// <summary>
    /// Initializes a new instance of the <see cref="Failure"/> class.
    /// </summary>
    /// <param name="exception">The <see cref="Exception"/> that represents the failure.</param>
    /// <param name="sensitivity">The <see cref="FaultSensitivityDetails"/> of the fault.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="exception"/> is null.</exception>
    public Failure(Exception exception, FaultSensitivityDetails sensitivity)
    {
        Validator.ThrowIfNull(exception);

        _exception = exception;
        _exceptionType = exception.GetType();
        _sensitivity = sensitivity;

        PopulateData(exception, sensitivity);

        if (exception.StackTrace != null && sensitivity.HasFlag(FaultSensitivityDetails.StackTrace))
        {
            Stack = exception.StackTrace.Split(new[] { Environment.NewLine }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim());
        }

        PopulateProperties();
    }

    private void PopulateData(Exception exception, FaultSensitivityDetails sensitivity)
    {
        if (exception.Data.Count == 0 || !sensitivity.HasFlag(FaultSensitivityDetails.Data)) { return; }
        foreach (DictionaryEntry entry in exception.Data)
        {
            var key = entry.Key?.ToString();
            if (key != null && !Data.ContainsKey(key)) { Data.Add(key, entry.Value); } // keys of an exception are case-sensitive
        }
    }

    private void PopulateProperties()
    {
        var seenProperties = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var type = _exceptionType; type != null && type != typeof(Exception); type = type.BaseType)
        {
            foreach (var property in type.GetProperties(BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public))
            {
                if (IsReadableExceptionProperty(property) && seenProperties.Add(property.Name) && TryReadPropertyValue(property, out var value))
                {
                    _properties.Add(property.Name, value);
                }
            }
        }
    }

    private static bool IsReadableExceptionProperty(PropertyInfo property)
    {
        if (ExcludedProperties.Contains((property.Name, property.PropertyType.Name))) { return false; }
        if (property.GetIndexParameters().Length > 0) { return false; }
        var getter = property.GetMethod;
        return getter != null && getter.IsPublic;
    }

    private bool TryReadPropertyValue(PropertyInfo property, out object value)
    {
        try
        {
            value = property.GetValue(_exception);
            return value != null;
        }
        catch (TargetInvocationException ex) when (Patterns.IsRecoverableException(ex.InnerException))
        {
            value = null;
            return false;
        }
    }

    /// <summary>
    /// Gets the type of the underlying exception.
    /// </summary>
    public string Type => _exceptionType?.FullName;

    /// <summary>
    /// Gets the namespace of the underlying exception.
    /// </summary>
    public string Namespace => _exceptionType?.Namespace;

    /// <summary>
    /// Gets the source of the underlying exception.
    /// </summary>
    public string Source => _exception?.Source;

    /// <summary>
    /// Gets the message of the underlying exception.
    /// </summary>
    public string Message => _exception?.Message;

    /// <summary>
    /// Gets the stack trace of the underlying exception.
    /// </summary>
    public IEnumerable<string> Stack { get; } = Enumerable.Empty<string>();

    /// <summary>
    /// Gets the data associated with the underlying exception.
    /// </summary>
    public IDictionary<string, object> Data { get; } = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets the underlying exception to this <see cref="Failure"/>.
    /// </summary>
    /// <returns>The underlying exception to this <see cref="Failure"/>.</returns>
    public Exception GetUnderlyingException() => _exception;

    /// <summary>
    /// Gets the underlying sensitivity details of this <see cref="Failure"/>.
    /// </summary>
    /// <returns>The underlying sensitivity details of this <see cref="Failure"/>.</returns>
    public FaultSensitivityDetails GetUnderlyingSensitivity() => _sensitivity;

    IEnumerator<KeyValuePair<string, object>> IEnumerable<KeyValuePair<string, object>>.GetEnumerator()
    {
        return _properties.GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return ((IEnumerable)_properties).GetEnumerator();
    }

    int IReadOnlyCollection<KeyValuePair<string, object>>.Count => _properties.Count;

    bool IReadOnlyDictionary<string, object>.ContainsKey(string key)
    {
        return _properties.ContainsKey(key);
    }

    bool IReadOnlyDictionary<string, object>.TryGetValue(string key, out object value)
    {
        return _properties.TryGetValue(key, out value);
    }

    object IReadOnlyDictionary<string, object>.this[string key] => _properties[key];

    IEnumerable<string> IReadOnlyDictionary<string, object>.Keys => _properties.Keys;

    IEnumerable<object> IReadOnlyDictionary<string, object>.Values => _properties.Values;
}
