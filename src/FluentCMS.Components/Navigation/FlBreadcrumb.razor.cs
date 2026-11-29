using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components;

public sealed partial class FlBreadcrumb
{
    [Parameter, EditorRequired] public IReadOnlyList<FlBreadcrumbItem> Items { get; set; } = [];
    [Parameter] public int? MaxItems { get; set; }
    [Parameter] public string? Label { get; set; }
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [Inject] private IServiceProvider Services { get; set; } = default!;

    private static readonly HashSet<string> OwnedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "class", "aria-label", "aria-labelledby", "data-fl-breadcrumb",
    };

    // The root, the parent and the current page always stay, so a trail is never cut to less than three levels.
    private const int MinimumMaxItems = 3;

    private bool Collapsible => MaxItems is int max && Items.Count > max;

    private int LeftOut => Collapsible ? Items.Count - MaxItems!.Value : 0;

    private bool IsLeftOut(int index) => Collapsible && index >= 1 && index <= LeftOut;

    private string Name => string.IsNullOrWhiteSpace(Label) ? Services.GetText(FlText.Breadcrumb) : Label;

    private string MoreName => LeftOut == 1 ? Services.GetText(FlText.ShowOneMoreLevel) : Services.GetText(FlText.ShowMoreLevels, LeftOut);

    private IEnumerable<KeyValuePair<string, object>>? HostAttributes =>
        AdditionalAttributes?.Where(attribute => !OwnedAttributes.Contains(attribute.Key));

    private string CssClass
    {
        get
        {
            string classes = "fl-breadcrumb";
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
        if (Items is not { Count: > 0 })
        {
            throw new InvalidOperationException("Items needs at least one level: the current page.");
        }
        if (MaxItems is < MinimumMaxItems)
        {
            throw new InvalidOperationException($"MaxItems must be at least {MinimumMaxItems}: the root, the parent and the current page always stay.");
        }

        for (int i = 0; i < Items.Count; i++)
        {
            FlBreadcrumbItem item = Items[i];
            if (string.IsNullOrWhiteSpace(item.Text))
            {
                throw new InvalidOperationException($"The level at position {i + 1} of Items needs text; it names the link, or the current page.");
            }

            bool current = i == Items.Count - 1;
            if (current && item.Icon is not null)
            {
                throw new InvalidOperationException($"The current page \"{item.Text}\" needs visible text, so it cannot have an Icon.");
            }
            if (!current && string.IsNullOrWhiteSpace(item.Href))
            {
                throw new InvalidOperationException($"The level \"{item.Text}\" needs an Href: only the current page is not a link, and no level may be left unreachable.");
            }
        }
    }
}
