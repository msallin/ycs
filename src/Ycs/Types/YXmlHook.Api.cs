namespace Ycs;

public sealed partial class YXmlHook
{
    /// <summary>Creates a hook named <paramref name="hookName"/> that is not in a document yet.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="hookName"/> is null.</exception>
    public YXmlHook(string hookName)
    {
        ArgumentNullException.ThrowIfNull(hookName);
        HookName = hookName;
    }

    /// <summary>
    /// The name that tells an application which custom node this hook stands for (Yjs' <c>hookName</c>).
    /// </summary>
    public string HookName { get; }

    /// <summary>A copy that is not in a document: the same name and entries.</summary>
    public new YXmlHook Clone() => (YXmlHook)InternalClone();
}
