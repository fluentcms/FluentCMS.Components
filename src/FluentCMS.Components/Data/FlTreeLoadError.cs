namespace FluentCMS.Components;

// A load of a branch's children that failed: the loader threw, or returned children the tree cannot hold.
public sealed class FlTreeLoadError(FlTreeItem item, Exception exception)
{
    public FlTreeItem Item { get; } = item;
    public Exception Exception { get; } = exception;
}
