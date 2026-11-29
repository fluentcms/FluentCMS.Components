namespace FluentCMS.Components;

public sealed class FlBreadcrumbItem(string text, string? href = null)
{
    public string Text { get; } = text;
    public string? Href { get; } = href;
    public FlIconDefinition? Icon { get; init; }
}
