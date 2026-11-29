# Ycs

Ycs is a .NET implementation of [Yjs](https://github.com/yjs/yjs), the CRDT for shared editing. A Ycs document and a Yjs
document exchange the same bytes, so a .NET server, desktop app or Blazor WebAssembly page can edit the same text, map or
XML tree as Yjs clients in browsers, and every copy converges. Pure C#: no native library and no reflection, so it runs
under Native AOT and in WebAssembly.

- **Shared types:** `YText`, `YMap`, `YArray`, `YXmlFragment`, `YXmlElement`, `YXmlText`, `YXmlHook`, subdocuments.
- **Yjs compatibility:** update formats v1 and v2 and the y-protocols sync protocol, byte for byte.
- **Also:** undo and redo, snapshots, relative positions, merging and diffing updates without a document.
- **Untrusted input:** a malformed update throws `YUpdateException` and leaves the document unchanged; `UpdateLimits`
  bounds what one update may cost.

```csharp
using Ycs;

var alice = new YDoc();
var bob = new YDoc();
alice.Updated += (_, e) => { if (e.Origin != bob) bob.ApplyUpdate(e.Update.Span, alice); };
bob.Updated += (_, e) => { if (e.Origin != alice) alice.ApplyUpdate(e.Update.Span, bob); };

alice.GetText("content").Insert(0, "Hello");
bob.GetText("content").Insert(5, ", world");
Console.WriteLine(alice.GetText("content")); // Hello, world
```

Documentation: [getting started](https://github.com/msallin/ycs/blob/main/docs/getting-started.md), [networking](https://github.com/msallin/ycs/blob/main/docs/networking.md),
[compatibility](https://github.com/msallin/ycs/blob/main/docs/compatibility.md), [untrusted input](https://github.com/msallin/ycs/blob/main/docs/untrusted-input.md), [API](https://github.com/msallin/ycs/blob/main/docs/api.md).
