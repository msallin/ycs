#nullable enable

using System.Collections;
using System.Runtime.CompilerServices;

namespace Ycs;

/// <summary>
/// The formatting attributes of a text operation: a few entries, immutable, searched linearly (one array; a dictionary
/// costs several times the bytes for the one to three attributes an operation has). Build one with a collection
/// expression, <c>[new("bold", true)]</c>, or take the implicit conversion of one pair, <c>("bold", true)</c>, or of a
/// <see cref="Dictionary{TKey, TValue}"/>. A key appears once; a later entry of the same key wins. Two sets are equal when they hold the same keys (ordinal) with equal values, in any order. On a
/// <see cref="Delta.Retain"/> and on <see cref="YText.Format"/>, a null value removes the attribute from the range.
/// </summary>
[CollectionBuilder(typeof(YAttributes), nameof(Create))]
[System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1710:Identifiers should have correct suffix", Justification = "The name says what it holds.")]
public sealed class YAttributes : IReadOnlyDictionary<string, YValue>, IEquatable<YAttributes>
{
    private static readonly KeyValuePair<string, YValue>[] NoEntries = [];

    private KeyValuePair<string, YValue>[] _entries;
    private int _count;

    /// <summary>No attributes.</summary>
    public static YAttributes Empty { get; } = new(0);

    internal YAttributes(int capacity)
    {
        _entries = capacity == 0 ? NoEntries : new KeyValuePair<string, YValue>[capacity];
    }

    /// <summary>The number of attributes.</summary>
    public int Count => _count;

    /// <summary>The attribute names, in insertion order.</summary>
    public IEnumerable<string> Keys
    {
        get
        {
            for (var i = 0; i < _count; i++)
            {
                yield return _entries[i].Key;
            }
        }
    }

    /// <summary>The attribute values, in the order of <see cref="Keys"/>.</summary>
    public IEnumerable<YValue> Values
    {
        get
        {
            for (var i = 0; i < _count; i++)
            {
                yield return _entries[i].Value;
            }
        }
    }

    /// <summary>The value of attribute <paramref name="key"/>.</summary>
    /// <exception cref="KeyNotFoundException">There is no such attribute.</exception>
    public YValue this[string key] => TryGetValue(key, out var value) ? value : throw new KeyNotFoundException($"The operation has no attribute '{key}'.");

    internal KeyValuePair<string, YValue> EntryAt(int index) => _entries[index];

    /// <summary>The method a collection expression calls.</summary>
    public static YAttributes Create(ReadOnlySpan<KeyValuePair<string, YValue>> entries)
    {
        if (entries.Length == 0)
        {
            return Empty;
        }

        var result = new YAttributes(entries.Length);
        foreach (var entry in entries)
        {
            result.Set(entry.Key, entry.Value);
        }

        return result;
    }

    /// <summary>The attributes of <paramref name="entries"/>; a later entry of a key wins.</summary>
    public static YAttributes From(IEnumerable<KeyValuePair<string, YValue>> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        if (entries is YAttributes same)
        {
            return same;
        }

        var result = new YAttributes(entries.TryGetNonEnumeratedCount(out var count) ? count : 4);
        foreach (var entry in entries)
        {
            result.Set(entry.Key, entry.Value);
        }

        return result;
    }

    /// <summary>A set of the one attribute <paramref name="pair"/>.</summary>
    public static implicit operator YAttributes((string Key, YValue Value) pair) => Create([new(pair.Key, pair.Value)]);

    /// <summary>A set of the entries of <paramref name="entries"/>, as <see cref="From"/>; null for null.</summary>
    [return: System.Diagnostics.CodeAnalysis.NotNullIfNotNull(nameof(entries))]
    public static implicit operator YAttributes?(Dictionary<string, YValue>? entries) => entries == null ? null : From(entries);

    /// <summary>Adds an attribute; the caller adds each key once.</summary>
    internal void Add(string key, YValue value) => _entries[_count++] = new KeyValuePair<string, YValue>(key, value);

    private void Set(string key, YValue value)
    {
        ArgumentNullException.ThrowIfNull(key);
        for (var i = 0; i < _count; i++)
        {
            if (string.Equals(_entries[i].Key, key, StringComparison.Ordinal))
            {
                _entries[i] = new KeyValuePair<string, YValue>(key, value);
                return;
            }
        }

        if (_count == _entries.Length)
        {
            // Only From over a source whose size is not known gets here.
            Array.Resize(ref _entries, Math.Max(4, _count * 2));
        }

        Add(key, value);
    }

    /// <summary>Whether an attribute of the name <paramref name="key"/> exists (ordinal).</summary>
    public bool ContainsKey(string key) => TryGetValue(key, out _);

    /// <summary>
    /// Looks up attribute <paramref name="key"/> (ordinal); <paramref name="value"/> is <c>default</c> when
    /// there is none.
    /// </summary>
    public bool TryGetValue(string key, out YValue value)
    {
        for (var i = 0; i < _count; i++)
        {
            if (string.Equals(_entries[i].Key, key, StringComparison.Ordinal))
            {
                value = _entries[i].Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    /// <summary>Enumerates the attributes in insertion order.</summary>
    public IEnumerator<KeyValuePair<string, YValue>> GetEnumerator()
    {
        for (var i = 0; i < _count; i++)
        {
            yield return _entries[i];
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Whether both sets hold the same keys (ordinal) with equal values, in any order.</summary>
    public bool Equals(YAttributes? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null || _count != other._count)
        {
            return false;
        }

        for (var i = 0; i < _count; i++)
        {
            if (!other.TryGetValue(_entries[i].Key, out var value) || !value.Equals(_entries[i].Value))
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as YAttributes);

    /// <summary>Order-independent, consistent with <see cref="Equals(YAttributes?)"/>.</summary>
    public override int GetHashCode()
    {
        // A sum of the entries' hashes modulo 2^32, so the order does not matter.
        var hash = 0;
        for (var i = 0; i < _count; i++)
        {
            hash = unchecked(hash + HashCode.Combine(string.GetHashCode(_entries[i].Key, StringComparison.Ordinal), _entries[i].Value));
        }

        return hash;
    }

    /// <summary>The attributes as a JSON object, in order: <c>{"bold":true}</c>.</summary>
    public override string ToString() => YValue.Object(_entries.AsSpan(0, _count)).ToJsonString();
}
