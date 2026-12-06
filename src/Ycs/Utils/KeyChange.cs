namespace Ycs;

/// <summary>What a transaction did to a map key (Yjs' <c>{ action, oldValue }</c> of <c>event.keys</c>).</summary>
public enum KeyChangeAction
{
    /// <summary>The key had no value and has one now.</summary>
    Add,
    /// <summary>The key held a value and holds another one now.</summary>
    Update,
    /// <summary>The key held a value and holds none now.</summary>
    Delete
}

/// <summary>
/// The change of one map key by one transaction. <paramref name="OldValue"/> is the value the key held before
/// (<see cref="YValue.Null"/> for an <see cref="KeyChangeAction.Add"/>, and for a value that is itself null).
/// </summary>
public readonly record struct KeyChange(KeyChangeAction Action, YValue OldValue);
