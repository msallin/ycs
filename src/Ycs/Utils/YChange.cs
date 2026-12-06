#nullable enable

namespace Ycs;

/// <summary>What happened to the text a <see cref="YChange"/> describes.</summary>
public enum YChangeKind
{
    /// <summary>The text was added since the previous snapshot.</summary>
    Added,
    /// <summary>The text was removed since the snapshot.</summary>
    Removed,
}

/// <summary>
/// The <c>ychange</c> attribute of <see cref="YText.ToDelta(Snapshot, Snapshot?, Func{YChangeKind, ItemId, YChange}?)"/>: whether, and by
/// whom, the text was added or removed.
/// </summary>
/// <param name="Kind">Whether the text was added since the previous snapshot or removed since the snapshot.</param>
/// <param name="User">The client id of the change; null when <c>computeYChange</c> does not set it (as the default does not).</param>
public readonly record struct YChange(YChangeKind Kind, long? User);
