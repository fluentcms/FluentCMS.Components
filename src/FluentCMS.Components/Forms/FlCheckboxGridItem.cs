namespace FluentCMS.Components;

public sealed class FlCheckboxGridItem(string key, string label)
{
    public string Key { get; } = key;
    public string Label { get; } = label;
    public string? Value { get; init; }
}
