using Microsoft.AspNetCore.Components;

namespace FluentCMS.Components;

public sealed partial class FlBadge
{
    [Parameter] public FlBadgeTone Tone { get; set; } = FlBadgeTone.Neutral;
    [Parameter] public bool Dot { get; set; }
    [Parameter] public FlIconDefinition? Icon { get; set; }
    [Parameter] public bool Square { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
    [Parameter(CaptureUnmatchedValues = true)] public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    private IEnumerable<KeyValuePair<string, object>>? HostAttributes =>
        AdditionalAttributes?.Where(attribute => !attribute.Key.Equals("class", StringComparison.OrdinalIgnoreCase));

    private string CssClass
    {
        get
        {
            string classes = Tone switch
            {
                FlBadgeTone.Accent => "fl-badge fl-badge--accent",
                FlBadgeTone.Success => "fl-badge fl-badge--success",
                FlBadgeTone.Warning => "fl-badge fl-badge--warning",
                FlBadgeTone.Danger => "fl-badge fl-badge--danger",
                FlBadgeTone.Info => "fl-badge fl-badge--info",
                FlBadgeTone.Pending => "fl-badge fl-badge--pending",
                _ => "fl-badge",
            };
            if (Dot)
            {
                classes += " fl-badge--dot";
            }
            if (Square)
            {
                classes += " fl-badge--square";
            }
            return classes + HostClass(AdditionalAttributes);
        }
    }

    internal static string HostClass(IReadOnlyDictionary<string, object>? attributes)
    {
        string extra = "";
        if (attributes is not null)
        {
            foreach (var attribute in attributes)
            {
                if (attribute.Key.Equals("class", StringComparison.OrdinalIgnoreCase) && attribute.Value?.ToString() is { Length: > 0 } value)
                {
                    extra += " " + value;
                }
            }
        }
        return extra;
    }

    protected override void OnParametersSet()
    {
        if (ChildContent is null)
        {
            throw new InvalidOperationException("Supply ChildContent: a badge says its state in text.");
        }
        if (Dot && Icon is not null)
        {
            throw new InvalidOperationException("Dot and Icon are alternatives; the icon takes the place of the dot.");
        }
    }
}
