namespace FluentCMS.Components;

public sealed class FlSegmentedOption(string value, string label)
{
    public string Value { get; } = value;
    public string Label { get; } = label;
    public string? HiddenText { get; init; }
    public FlIconDefinition? Icon { get; init; }
    public int? Count { get; init; }
    public bool Disabled { get; init; }
}
