using System.Buffers;
using System.Diagnostics;

namespace Ycs;

public sealed partial class YDoc
{
    /// <summary>The one the options named, or a random one made when it is first read (a document that never reads it costs none).</summary>
    public string Guid => _guid ??= _opts.Guid ?? System.Guid.NewGuid().ToString("D");
    /// <summary>
    /// Whether deleted content is collected (Yjs' <c>gc</c>); a snapshot read needs a document that keeps it.
    /// </summary>
    public bool GarbageCollection => _opts.GarbageCollection;
    /// <summary>Whether, as a subdocument, it is requested to load as soon as it is added to its parent.</summary>
    public bool AutoLoad => _opts.AutoLoad;
    /// <summary>The meta the document was made with; a subdocument's meta travels with its item.</summary>
    public YValue Meta => _opts.Meta;

    internal Func<ItemView, bool> GcFilter => _opts.GarbageCollectionFilter ?? YDocOptions.DefaultGcFilter;

    /// <summary>What an applied update may cost (<see cref="YDocOptions.Limits"/>).</summary>
    public UpdateLimits Limits => _opts.Limits;
    /// <summary>
    /// Yjs' <c>collectionid</c>: the collection of the provider this document belongs to; not encoded.
    /// </summary>
    public string? CollectionId { get; internal set; }

    /// <summary>Whether the document should be synced by the provider now (Yjs' <c>shouldLoad</c>); <see cref="Load"/> sets it.</summary>
    public bool ShouldLoad { get; private set; }

    /// <summary>
    /// Creates an empty document with a random client id unless <paramref name="options"/> names one.
    /// </summary>
    public YDoc(YDocOptions? options = null)
    {
        _opts = options ?? YDocOptions.Default;
        _transactionCleanups = new List<Transaction>();

        ClientId = _opts.ClientId ?? GenerateNewClientId();
        Store = new StructStore();
        ShouldLoad = _opts.ShouldLoad;
        CollectionId = _opts.CollectionId;
    }

    /// <summary>
    /// Notify the parent document that you request to load data into this subdocument (if it is a subdocument).
    /// 'load()' might be used in the future to request any provider to load the most current data.
    /// It is safe to call 'Load()' multiple times.
    /// </summary>
    public void Load()
    {
        if (!ShouldLoad)
        {
            var parentDoc = _itemCollected ? _collectedParentDoc : _item.IsNull ? null : ((YType)_item.Parent!).Doc;
            parentDoc?.Transact(this, static (doc, tr) => tr.LoadedSubdocs.Add(doc));
        }
        ShouldLoad = true;
    }

    /// <summary>The state vector and delete set of the document as it is now (Yjs' <c>snapshot(doc)</c>).</summary>
    public Snapshot CreateSnapshot() => new Snapshot(new DeleteSet(Store), Store.GetStateVector());

    /// <summary>The distinct guids of the subdocuments in this document (Yjs' <c>getSubdocGuids()</c>).</summary>
    public IEnumerable<string> GetSubdocGuids()
    {
        return _subdocs == null ? new HashSet<string>() : new HashSet<string>(_subdocs.Select(sd => sd.Guid));
    }

    /// <summary>Whether <see cref="Destroy"/> has been called, directly or because the document, as a subdocument, was removed.</summary>
    public bool IsDestroyed { get; private set; }

    /// <summary>
    /// Destroys the subdocuments, then this document, and raises <see cref="Destroyed"/> once: a second call raises nothing.
    /// A removed subdocument raises <see cref="SubdocsChanged"/> twice, as Yjs does (the removal destroys it in a nested
    /// transaction).
    /// </summary>
    public void Destroy()
    {
        // A subdocument's Destroy runs a transaction here whose cleanup changes Subdocs.
        foreach (var sd in _subdocs?.ToArray() ?? [])
        {
            sd.Destroy();
        }

        var item = _item;
        if (_itemCollected)
        {
            _itemCollected = false;
            _item = default;
            _collectedParentDoc!.Transact(this, static (doc, tr) => tr.RemovedSubdocs.Add(doc));
        }
        else if (!item.IsNull)
        {
            _item = default;
            // A collected item is Deleted content already (Yjs sets a property nothing reads).
            if (item.Kind == SlotKind.Doc)
            {
                item.RecreateSubdoc(Guid, _opts.Limits);
            }

            var parentDoc = ((YType)item.Parent!).Doc;
            Debug.Assert(parentDoc != null);
            parentDoc.Transact((doc: this, item), static (s, tr) =>
            {
                if (!s.item.Deleted)
                {
                    tr.AddedSubdocs.Add(s.item.Subdoc);
                }

                tr.RemovedSubdocs.Add(s.doc);
            });
        }

        if (!IsDestroyed)
        {
            IsDestroyed = true;
            InvokeDestroyed();
        }
    }

    /// <summary>
    /// Fires at the end of each transaction, before its observers are called (Yjs' <c>beforeObserverCalls</c>).
    /// </summary>
    public event EventHandler<Transaction>? BeforeObserverCalls
    {
        add => YDocEvents.Add(ref Events.BeforeObserverCalls, value);
        remove
        {
            if (_events != null)
            {
                YDocEvents.Remove(ref _events.BeforeObserverCalls, value);
            }
        }
    }
    /// <summary>Fires when a transaction starts, before it changes anything (Yjs' <c>beforeTransaction</c>).</summary>
    public event EventHandler<Transaction>? BeforeTransaction
    {
        add => YDocEvents.Add(ref Events.BeforeTransaction, value);
        remove
        {
            if (_events != null)
            {
                YDocEvents.Remove(ref _events.BeforeTransaction, value);
            }
        }
    }
    /// <summary>
    /// Fires after the observers of each transaction have run, before its cleanup (Yjs' <c>afterTransaction</c>).
    /// </summary>
    public event EventHandler<Transaction>? AfterTransaction
    {
        add => YDocEvents.Add(ref Events.AfterTransaction, value);
        remove
        {
            if (_events != null)
            {
                YDocEvents.Remove(ref _events.AfterTransaction, value);
            }
        }
    }
    /// <summary>
    /// Fires when the cleanup of each transaction has finished (Yjs' <c>afterTransactionCleanup</c>).
    /// </summary>
    public event EventHandler<Transaction>? AfterTransactionCleanup
    {
        add => YDocEvents.Add(ref Events.AfterTransactionCleanup, value);
        remove
        {
            if (_events != null)
            {
                YDocEvents.Remove(ref _events.AfterTransactionCleanup, value);
            }
        }
    }
    /// <summary>Fires when a batch of transactions starts: before the first transaction that is not nested.</summary>
    public event EventHandler? BeforeAllTransactions
    {
        add => YDocEvents.Add(ref Events.BeforeAllTransactions, value);
        remove
        {
            if (_events != null)
            {
                YDocEvents.Remove(ref _events.BeforeAllTransactions, value);
            }
        }
    }
    /// <summary>
    /// Fires when a batch of transactions has been cleaned up, with all of them in order
    /// (Yjs' <c>afterAllTransactions</c>).
    /// </summary>
    public event EventHandler<IReadOnlyList<Transaction>>? AfterAllTransactions
    {
        add => YDocEvents.Add(ref Events.AfterAllTransactions, value);
        remove
        {
            if (_events != null)
            {
                YDocEvents.Remove(ref _events.AfterAllTransactions, value);
            }
        }
    }
    /// <summary>
    /// Fires after each transaction that changed the document, with the change as an update in the
    /// original ('v1') format: Yjs' <c>doc.on('update')</c>, what every y-protocols provider sends.
    /// A handler that throws skips the later handlers, so they miss this update: whoever relied on them must
    /// resync (send the state, or a diff by state vector). Unlike Yjs, the document still finishes the cleanup and
    /// stays usable; the exception escapes from the outermost <c>Transact</c> or <c>ApplyUpdate</c> afterwards.
    /// The handler owns <see cref="UpdateEventArgs.Update"/>: it is a new array for each event, never reused.
    /// </summary>
    public event EventHandler<UpdateEventArgs>? Updated
    {
        add => YDocEvents.Add(ref Events.Updated, value);
        remove
        {
            if (_events != null)
            {
                YDocEvents.Remove(ref _events.Updated, value);
            }
        }
    }

    /// <summary>
    /// Like <see cref="Updated"/>, with the update in the v2 format (Yjs' <c>doc.on('updateV2')</c>), and the same
    /// ownership: the handler owns the array, which is not reused.
    /// </summary>
    public event EventHandler<UpdateEventArgs>? UpdatedV2
    {
        add => YDocEvents.Add(ref Events.UpdatedV2, value);
        remove
        {
            if (_events != null)
            {
                YDocEvents.Remove(ref _events.UpdatedV2, value);
            }
        }
    }
    /// <summary>
    /// Fires once when <see cref="Destroy"/> has run, directly or because the subdocument was removed.
    /// </summary>
    public event EventHandler? Destroyed
    {
        add => YDocEvents.Add(ref Events.Destroyed, value);
        remove
        {
            if (_events != null)
            {
                YDocEvents.Remove(ref _events.Destroyed, value);
            }
        }
    }

    /// <summary>
    /// Raised, inside the transaction of an <c>ApplyUpdate</c> that returns normally, when that update let waiting
    /// structs of earlier updates integrate and they failed a check (nesting, garbage collection): they are dropped
    /// (kept, every later retry would fail again), the update itself stands whole. Clients that were handed them as
    /// waiting structs may integrate them under other limits. No user content is passed.
    /// </summary>
    public event EventHandler<PendingDrop>? PendingDropped
    {
        add => YDocEvents.Add(ref Events.PendingDropped, value);
        remove
        {
            if (_events != null)
            {
                YDocEvents.Remove(ref _events.PendingDropped, value);
            }
        }
    }
    /// <summary>
    /// Fires after a transaction that added, removed or requested to load subdocuments (Yjs' <c>subdocs</c>).
    /// </summary>
    public event EventHandler<SubdocsEventArgs>? SubdocsChanged
    {
        add => YDocEvents.Add(ref Events.SubdocsChanged, value);
        remove
        {
            if (_events != null)
            {
                YDocEvents.Remove(ref _events.SubdocsChanged, value);
            }
        }
    }

    /// <summary>
    /// The client id this document writes its structs under; no two peers that edit concurrently share one.
    /// </summary>
    public long ClientId { get; internal set; }

    /// <summary>
    /// Whether received structs or deletions wait for an update this document has not received (Yjs'
    /// <c>doc.store.pendingStructs</c> and <c>pendingDs</c>). What waits is not in the document yet; it is
    /// integrated when the missing update arrives, and updates that do not depend on it are integrated
    /// meanwhile. <see cref="EncodeStateAsUpdate(ReadOnlySpan{byte}, UpdateFormat)"/> includes it, as Yjs does.
    /// </summary>
    public bool HasPending => Store.HasPending;

    /// <summary>
    /// Changes that happen inside of a transaction are bundled.
    /// This means that the observer fires _after_ the transaction is finished and that
    /// all changes that happened inside of the transaction are sent as one message to the
    /// other peers. Transactions are synchronous: <paramref name="action"/> must not <c>await</c>
    /// (an <c>async</c> lambda does not compile).
    /// </summary>
    /// <param name="action">The function that should be executed as a transaction.</param>
    /// <param name="origin">Transaction owner. Will be stored in 'transaction.origin'.</param>
    /// <param name="local">Whether the change originates from this document.</param>
    public void Transact(Action<Transaction> action, object? origin = null, bool local = true)
    {
        ArgumentNullException.ThrowIfNull(action);
        Transact(action, static (f, tr) => f(tr), origin, local);
    }

    /// <summary>Like <see cref="Transact(Action{Transaction}, object, bool)"/>, and returns what <paramref name="func"/> returns.</summary>
    public TResult Transact<TResult>(Func<Transaction, TResult> func, object? origin = null, bool local = true)
    {
        ArgumentNullException.ThrowIfNull(func);
        TResult result = default!;
        Transact(tr => { result = func(tr); }, origin, local);
        return result;
    }

    /// <summary>
    /// Like <see cref="Transact(Action{Transaction}, object, bool)"/>, with the state that
    /// <paramref name="action"/> needs passed in, so that a <c>static</c> lambda captures nothing
    /// and no closure is allocated: <c>doc.Transact((text, index), static (s, tr) => ...)</c>.
    /// The state may be a <c>ref struct</c> (a <see cref="Span{T}"/> among its fields).
    /// </summary>
    /// <param name="state">Passed to <paramref name="action"/>.</param>
    /// <param name="action">The function that should be executed as a transaction.</param>
    /// <param name="origin">Transaction owner. Will be stored in 'transaction.origin'.</param>
    /// <param name="local">Whether the change originates from this document.</param>
    public void Transact<TState>(TState state, Action<TState, Transaction> action, object? origin = null, bool local = true)
        where TState : allows ref struct
    {
        ArgumentNullException.ThrowIfNull(action);

        var transaction = _transaction;
        var initialCall = false;
        if (transaction == null)
        {
            initialCall = true;
            transaction = _transaction = RentTransaction(origin, local);
            _transactionCleanups.Add(transaction);
        }

        try
        {
            if (initialCall)
            {
                // Unlike Yjs, inside the 'try' (as the open yjs#803): a throwing handler skips 'action', and the
                // transaction is cleaned up as an empty one instead of staying the document's forever.
                if (_transactionCleanups.Count == 1)
                {
                    InvokeBeforeAllTransactions();
                }

                InvokeOnBeforeTransaction(transaction);
            }

            action(state, transaction);
        }
        finally
        {
            if (initialCall)
            {
                // A transaction that an observer starts during a cleanup is cleaned up after the one
                // being cleaned up, in the same loop; it is not nested (as in Yjs).
                var finishCleanup = _transactionCleanups.Count > 0 && _transactionCleanups[0] == transaction;
                _transaction = null;

                if (finishCleanup)
                {
                    // Observer calls may create new transactions for which we need to call the observers and do
                    // cleanup. As in Yjs, an exception of the cleanup replaces one of 'action' (or of a handler above).
                    Transaction.CleanupTransactions(this);
                }
            }
        }
    }

    /// <summary>Transactions are synchronous: an <c>async</c> lambda is a compile error (CS0619), not a transaction that ends at its first <c>await</c>.</summary>
    [Obsolete("Transactions are synchronous.", error: true)]
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public void Transact(Func<Transaction, Task> action, object? origin = null, bool local = true) =>
        throw new NotSupportedException("Transactions are synchronous.");

    /// <summary>The guard above for an <c>async</c> lambda that returns a value.</summary>
    [Obsolete("Transactions are synchronous.", error: true)]
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public Task<TResult> Transact<TResult>(Func<Transaction, Task<TResult>> func, object? origin = null, bool local = true) =>
        throw new NotSupportedException("Transactions are synchronous.");

    /// <summary>The <see cref="Transact{TState}(TState, Action{TState, Transaction}, object, bool)"/> form of the guard above.</summary>
    [Obsolete("Transactions are synchronous.", error: true)]
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public void Transact<TState>(TState state, Func<TState, Transaction, Task> action, object? origin = null, bool local = true)
        where TState : allows ref struct =>
        throw new NotSupportedException("Transactions are synchronous.");

    /// <summary>
    /// The root array <paramref name="name"/>, created when it does not exist (Yjs' <c>getArray</c>).
    /// </summary>
    /// <exception cref="InvalidOperationException">The root <paramref name="name"/> is of another type.</exception>
    public YArray GetArray(string name = "")
    {
        return Get<YArray>(name);
    }

    /// <summary>
    /// The root map <paramref name="name"/>, created when it does not exist (Yjs' <c>getMap</c>).
    /// </summary>
    /// <exception cref="InvalidOperationException">The root <paramref name="name"/> is of another type.</exception>
    public YMap GetMap(string name = "")
    {
        return Get<YMap>(name);
    }

    /// <summary>
    /// The root text <paramref name="name"/>, created when it does not exist (Yjs' <c>getText</c>).
    /// </summary>
    /// <exception cref="InvalidOperationException">The root <paramref name="name"/> is of another type.</exception>
    public YText GetText(string name = "")
    {
        return Get<YText>(name);
    }

    internal T Get<T>(string name)
        where T : YType
    {
        var share = _share ??= new Dictionary<string, YType>();
        if (!share.TryGetValue(name, out var type))
        {
            type = CreateRoot<T>();
            type.Integrate(this, default);
            share[name] = type;
        }

        // Remote type is realized when this method is called.
        // As Yjs' constructor check: a subclass (YXmlElement for YXmlFragment) is another type.
        if (typeof(T) != typeof(YType) && type.GetType() != typeof(T))
        {
            if (type is YTypePlaceholder)
            {
                var t = CreateRoot<T>();
                t._map = type._map;

                foreach (var kvp in type._map)
                {
                    var n = type.MapItem(kvp.Value);
                    for (; !n.IsNull; n = n.Left.AsItem)
                    {
                        n.Parent = t;
                    }
                }

                t._startHeld = type._startHeld;
                for (var n = type._start; !n.IsNull; n = n.Right.AsItem)
                {
                    n.Parent = t;
                }

                t.Length = type.Length;

                share[name] = t;
                t.Integrate(this, default);
                return t;
            }
            else
            {
                throw new InvalidOperationException(
                    $"The root '{name}' is a {type.GetType().Name}; it cannot be read as a {typeof(T).Name}. Use {GetterOf(type.GetType())}(\"{name}\").");
            }
        }

        return (T)type;
    }

    private static string GetterOf(Type type) =>
        type == typeof(YArray) ? nameof(GetArray) :
        type == typeof(YMap) ? nameof(GetMap) :
        type == typeof(YText) ? nameof(GetText) :
        type == typeof(YXmlFragment) ? nameof(GetXmlFragment) :
        nameof(GetXmlText);

    // No reflection: the root types are a closed set. YType asks for the placeholder of a type the document learned
    // of from an update before anyone defined it.
    private static T CreateRoot<T>()
        where T : YType
    {
        YType created =
            typeof(T) == typeof(YArray) ? new YArray() :
            typeof(T) == typeof(YMap) ? new YMap() :
            typeof(T) == typeof(YText) ? new YText() :
            typeof(T) == typeof(YXmlFragment) ? new YXmlFragment() :
            typeof(T) == typeof(YXmlText) ? new YXmlText() :
            typeof(T) == typeof(YType) ? new YTypePlaceholder() :
            throw new InvalidOperationException($"{typeof(T).Name} is not a type a document can define by name");
        return (T)created;
    }
}
