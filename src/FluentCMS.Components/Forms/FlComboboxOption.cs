namespace FluentCMS.Components;

public sealed class FlComboboxOption(string value, string label)
{
    public string Value { get; } = value;
    public string Label { get; } = label;
    public string? Note { get; init; }
    public string? Group { get; init; }
    public bool Disabled { get; init; }
}
