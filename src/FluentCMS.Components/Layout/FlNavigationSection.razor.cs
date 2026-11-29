using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components;

public sealed partial class FlNavigationSection
{
    [Parameter] public string? Title { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [CascadingParameter] private FlNavigationContext? Navigation { get; set; }

    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase) { "class" };
    private static readonly HashSet<string> NameAttributes = new(StringComparer.OrdinalIgnoreCase) { "aria-label", "aria-labelledby" };

    private string? HostId => AdditionalAttributes?
        .FirstOrDefault(a => a.Key.Equals("id", StringComparison.OrdinalIgnoreCase)).Value?.ToString() is { Length: > 0 } id ? id : null;

    // The heading id comes from the host's id, so that it is the same on first render and when the page becomes interactive.
    private string? HeadingId => Title is not null && HostId is { } id ? id + "-heading" : null;
    private string? LabelledBy => HeadingId;
    private string? Label => Title is not null && HeadingId is null ? Title : null;

    private IEnumerable<KeyValuePair<string, object>>? HostAttributes => AdditionalAttributes?.Where(a =>
        !OwnedAttributes.Contains(a.Key) && !(Title is not null && NameAttributes.Contains(a.Key)));

    private string CssClass
    {
        get
        {
            string classes = "fl-navigation__list";
            if (AdditionalAttributes is not null)
            {
                foreach (var attribute in AdditionalAttributes)
                {
                    if (attribute.Key.Equals("class", StringComparison.OrdinalIgnoreCase) && attribute.Value?.ToString() is { Length: > 0 } extra)
                    {
                        classes += " " + extra;
                    }
                }
            }
            return classes;
        }
    }

    protected override void OnParametersSet()
    {
        if (Navigation is null)
        {
            throw new InvalidOperationException("FlNavigationSection belongs inside an FlNavigation.");
        }
        if (Title is not null && string.IsNullOrWhiteSpace(Title))
        {
            throw new InvalidOperationException("Title must contain text; omit it for a list with no heading.");
        }
    }
}
