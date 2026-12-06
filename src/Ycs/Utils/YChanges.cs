namespace Ycs;

/// <summary>
/// What an event changed (Yjs' <c>event.changes</c>): the added and deleted items, the list delta and the keys.
/// </summary>
public sealed class YChanges
{
    internal YChanges(
        IReadOnlySet<ItemView> added,
        IReadOnlySet<ItemView> deleted,
        IReadOnlyList<Delta> delta,
        IReadOnlyDictionary<string, KeyChange> keys)
    {
        Added = added;
        Deleted = deleted;
        Delta = delta;
        Keys = keys;
    }

    /// <summary>The items the transaction created in the target (Yjs' <c>changes.added</c>).</summary>
    public IReadOnlySet<ItemView> Added { get; }

    /// <summary>The items the transaction deleted from the target (Yjs' <c>changes.deleted</c>).</summary>
    public IReadOnlySet<ItemView> Deleted { get; }

    /// <summary>
    /// The changes of the target's list or text content in order, as retain, insert and delete operations (Yjs'
    /// <c>changes.delta</c>).
    /// </summary>
    public IReadOnlyList<Delta> Delta { get; }

    /// <summary>The changes of the target's map keys, by key (Yjs' <c>changes.keys</c>).</summary>
    public IReadOnlyDictionary<string, KeyChange> Keys { get; }
}
