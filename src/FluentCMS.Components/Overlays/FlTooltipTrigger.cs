namespace FluentCMS.Components;

// What the control of a tooltip carries. The control splats Attributes, or writes the id itself where it merges it
// with references of its own.
public sealed class FlTooltipTrigger
{
    internal FlTooltipTrigger(string tooltipId, bool described)
    {
        TooltipId = tooltipId;
        Described = described;
        var attributes = new Dictionary<string, object>(StringComparer.Ordinal) { ["interestfor"] = tooltipId };
        if (described)
        {
            attributes["aria-describedby"] = tooltipId;
        }
        Attributes = attributes;
    }

    internal bool Described { get; }

    public string TooltipId { get; }

    public IReadOnlyDictionary<string, object> Attributes { get; }
}
