using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components;

public sealed partial class FlEmptyState
{
    [Parameter, EditorRequired] public string Title { get; set; } = "";
    [Parameter] public string? Text { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
    [Parameter] public RenderFragment? Actions { get; set; }
    [Parameter] public FlIconDefinition? Icon { get; set; }
    [Parameter] public FlSize Size { get; set; } = FlSize.Medium;
    [Parameter] public int? HeadingLevel { get; set; }
    [Parameter] public bool Announce { get; set; }
    [Parameter] public bool Busy { get; set; }
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase) { "class", "role" };

    private IEnumerable<KeyValuePair<string, object>>? HostAttributes =>
        AdditionalAttributes?.Where(a => !OwnedAttributes.Contains(a.Key));

    private string? HostId => AdditionalAttributes?
        .FirstOrDefault(a => a.Key.Equals("id", StringComparison.OrdinalIgnoreCase)).Value?.ToString() is { } id && !string.IsNullOrWhiteSpace(id) ? id : null;

    private FlSize IconSize => Size == FlSize.Small ? FlSize.Medium : FlSize.Large;

    private string CssClass => (Size == FlSize.Small ? "fl-empty-state fl-empty-state--s" : "fl-empty-state") + FlBadge.HostClass(AdditionalAttributes);

    protected override void OnParametersSet()
    {
        if (string.IsNullOrWhiteSpace(Title))
        {
            throw new InvalidOperationException("Title must say what is missing.");
        }
        if (Size == FlSize.Large)
        {
            throw new InvalidOperationException("An empty state is Medium, for a page, or Small, inside a table, a card or a panel.");
        }
        if (HeadingLevel is < 1 or > 6)
        {
            throw new InvalidOperationException("HeadingLevel must be from 1 to 6; omit it where the place has a heading already or is a table cell.");
        }
    }
}