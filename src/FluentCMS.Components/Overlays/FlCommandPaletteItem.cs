namespace FluentCMS.Components;

public sealed class FlCommandPaletteItem(string id, string label)
{
    public string Id { get; } = id;
    public string Label { get; } = label;
    public FlIconDefinition? Icon { get; init; }
    public string? Note { get; init; }
    public string? Group { get; init; }
    public IReadOnlyList<string> Keys { get; init; } = [];
    public string? Href { get; init; }
    public bool Disabled { get; init; }
}
