namespace FluentCMS.Components;

// One item of a FlTree. The id is its identity: it must be unique in the whole tree, loaded children included, and
// stay the same for as long as the item means the same thing.
public sealed class FlTreeItem(string id, string text)
{
    public string Id { get; } = id;
    public string Text { get; } = text;
    public FlIconDefinition? Icon { get; init; }
    public FlIconDefinition? IconOpen { get; init; }
    public int? Count { get; init; }
    public string? Href { get; init; }
    public bool Disabled { get; init; }
    // A branch whose children are not listed here: null Children load when it opens, an empty list is a branch with nothing in it.
    public bool Branch { get; init; }
    public IReadOnlyList<FlTreeItem>? Children { get; init; }
}
