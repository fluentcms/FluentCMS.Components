namespace FluentCMS.Components;

public sealed class FlSelectOption(string value, string label)
{
    public string Value { get; } = value;
    public string Label { get; } = label;
    public string? Group { get; init; }
    public bool Disabled { get; init; }
}
