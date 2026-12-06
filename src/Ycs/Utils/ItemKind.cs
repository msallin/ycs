namespace Ycs;

/// <summary>
/// What a struct is, as Yjs' filters test with <c>instanceof</c>: an item by its content, a GC struct, a Skip. The
/// values are the reference numbers of the update format, so that a mapping needs no table.
/// </summary>
public enum ItemKind
{
    /// <summary>A garbage-collected struct: only its id range remains.</summary>
    GC = 0,
    /// <summary>An item whose content was deleted; it keeps its length.</summary>
    Deleted = 1,
    /// <summary>An item holding JSON-encoded values.</summary>
    Json = 2,
    /// <summary>An item holding one byte array.</summary>
    Binary = 3,
    /// <summary>An item holding text.</summary>
    String = 4,
    /// <summary>An item holding one embedded value of a text.</summary>
    Embed = 5,
    /// <summary>An item holding a formatting attribute change of a text.</summary>
    Format = 6,
    /// <summary>An item holding a nested shared type.</summary>
    Type = 7,
    /// <summary>An item holding values in the <c>Any</c> encoding.</summary>
    Any = 8,
    /// <summary>An item holding a subdocument.</summary>
    Doc = 9,
    /// <summary>A placeholder for a clock range that is not known yet.</summary>
    Skip = 10,
}
