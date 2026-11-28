namespace FluentCMS.Components;

public sealed class FlRadioOption(string value, string label)
{
    public string Value { get; } = value;
    public string Label { get; } = label;
    public string? Description { get; init; }
    public bool Disabled { get; init; }
}
